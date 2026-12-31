using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;

namespace PMGM.Api.Modules.Museum;

/// <summary>
/// Fotografías y documentos escaneados del Museo. Imágenes PNG/JPEG (hasta 5 MiB) y PDF (hasta 25 MiB): se valida el tipo
/// declarado y la firma real, se analiza con el antimalware y se guarda en el almacén documental. La lectura sigue la regla del
/// contenido (publicado y grado suficiente) o es de quien administra el Museo; nunca es pública.
/// </summary>
public static class MuseumFileEndpoints
{
    public static IEndpointRouteBuilder MapMuseumFileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapArea(endpoints.MapGroup(PublicationArea.MuseumRoute).WithTags("Museo").RequireAuthorization());
        MapArea(endpoints.MapGroup(PublicationArea.OrderNewsRoute).WithTags("Novedades de Comunicaciones").RequireAuthorization());
        return endpoints;
    }

    private static void MapArea(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/archivos", ListAsync);
        group.MapPost("/{id:guid}/archivos", UploadAsync);
        group.MapGet("/archivos/{fileId:guid}", DownloadAsync);
        group.MapPut("/archivos/{fileId:guid}", UpdateAsync);
        group.MapDelete("/archivos/{fileId:guid}", DeleteAsync);
    }

    /// <summary>Archivos cuyo contenido pertenece al área de la ruta: quien administra el Museo no toca los de Novedades, ni al revés.</summary>
    private static IQueryable<MuseumFile> AreaFiles(HttpContext http, PmgmDbContext db)
    {
        var entries = PublicationArea.Of(http).Entries(db);
        return db.MuseumFiles.Where(x => entries.Any(e => e.Id == x.EntryId));
    }

    private static object Item(MuseumFile x) => new { x.Id, x.EntryId, x.Kind, x.Title, x.Story, x.Credit, x.ContentType, x.SizeBytes, x.SortOrder };

    private static async Task<bool> CanSeeEntryAsync(
        MuseumEntry entry, HttpContext http, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, PmgmDbContext db, CancellationToken ct)
    {
        var rights = await PublicationArea.Of(http).RightsAsync(http, access, resolver, db, ct);
        return rights.SeesDraft(entry) || (entry.Status == MuseumCodes.Status.Published && entry.MinimumDegree <= rights.Degree);
    }

    /// <summary>Subir, corregir o quitar archivos: quien administra o un colaborador con «subir contenido», este último solo en borradores.</summary>
    private static async Task<bool> CanChangeFilesAsync(
        Guid entryId, HttpContext http, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, PmgmDbContext db, CancellationToken ct)
    {
        var area = PublicationArea.Of(http);
        var rights = await area.RightsAsync(http, access, resolver, db, ct);
        if (rights.Manage) return true;
        var entry = rights.Can("write") ? await area.Entries(db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == entryId, ct) : null;
        return entry is not null && rights.CanChange(entry, "write");
    }

    private static async Task<IResult> ListAsync(
        Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var entry = await PublicationArea.Of(http).Entries(db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null || !await CanSeeEntryAsync(entry, http, access, resolver, db, ct)) return Results.NotFound(new { message = "El contenido no existe." });
        http.Response.Headers.CacheControl = "private, no-store";
        var rows = await db.MuseumFiles.AsNoTracking().Where(x => x.EntryId == id).OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAtUtc).ToListAsync(ct);
        return Results.Ok(new { items = rows.Select(Item) });
    }

    private static async Task<IResult> DownloadAsync(
        Guid fileId, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver resolver, IDocumentObjectStore store, CancellationToken ct)
    {
        var file = await db.MuseumFiles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == fileId, ct);
        var entry = file is null ? null : await PublicationArea.Of(http).Entries(db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == file.EntryId, ct);
        if (file is null || entry is null || !await CanSeeEntryAsync(entry, http, access, resolver, db, ct)) return Results.NotFound();
        if (!await store.ExistsAsync(file.ObjectKey, ct)) return Results.NotFound();
        var content = await store.OpenReadAsync(file.ObjectKey, ct);
        http.Response.Headers.CacheControl = "private, no-store";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.Stream(content, file.ContentType, enableRangeProcessing: false);
    }

    private static async Task<IResult> UploadAsync(
        Guid id, string? titulo, string? historia, string? credito, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, IDocumentObjectStore store, IDocumentMalwareScanner scanner, CancellationToken ct)
    {
        if (!await CanChangeFilesAsync(id, http, access, resolver, db, ct)) return Results.Forbid();
        var entry = await PublicationArea.Of(http).Entries(db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null) return Results.NotFound(new { message = "El contenido no existe." });
        var meta = new MuseumFileRequest(titulo, historia, credito, null);
        var error = MuseumFileRules.Validate(meta);
        if (error is not null) return Results.BadRequest(new { message = error });
        if (await db.MuseumFiles.CountAsync(x => x.EntryId == id, ct) >= MuseumFileRules.MaxFilesPerEntry)
            return Results.BadRequest(new { message = $"Un contenido admite hasta {MuseumFileRules.MaxFilesPerEntry} archivos." });

        var contentType = DocumentContentTypePolicy.Normalize(http.Request.ContentType);
        var kind = MuseumFileRules.KindOf(contentType);
        if (contentType is null || kind is null)
            return Results.Json(new { message = "Suba una imagen PNG o JPG, o un documento PDF." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        var length = http.Request.ContentLength;
        if (length is null) return Results.Json(new { message = "La carga requiere Content-Length." }, statusCode: StatusCodes.Status411LengthRequired);
        if (length <= 0) return Results.BadRequest(new { message = "El archivo está vacío." });
        var max = MuseumFileRules.MaxBytes(kind);
        if (length > max)
            return Results.Json(new { message = kind == "image" ? "La imagen excede 5 MB." : "El documento excede 25 MB." }, statusCode: StatusCodes.Status413PayloadTooLarge);

        var buffer = new MemoryStream((int)length.Value);
        await http.Request.Body.CopyToAsync(buffer, ct);
        if (buffer.Length != length || buffer.Length > max)
            return Results.BadRequest(new { message = "El tamaño recibido no coincide con el tamaño declarado." });

        buffer.Position = 0;
        if (!await DocumentContentTypePolicy.MatchesContentAsync(buffer, contentType, ct))
        {
            db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.archivo.firma_rechazada", nameof(MuseumEntry), id.ToString(), null, AuditResults.Rejected, new { ExpectedContentType = contentType }));
            await db.SaveChangesAsync(ct);
            return Results.Json(new { message = "El contenido del archivo no coincide con su tipo." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        DocumentMalwareScanResult scan;
        try
        {
            buffer.Position = 0;
            scan = await scanner.ScanAsync(buffer, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Results.Json(new { message = "No fue posible analizar el archivo. Intente nuevamente más tarde." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (!scan.IsClean)
        {
            db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.archivo.antimalware_rechazado", nameof(MuseumEntry), id.ToString(), null, AuditResults.Rejected, new { }));
            await db.SaveChangesAsync(ct);
            return Results.Json(new { message = "El archivo fue rechazado por el análisis de seguridad." }, statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        buffer.Position = 0;
        var integrity = await DocumentContentIntegrity.ComputeAsync(buffer, ct);
        var key = $"museum/{id:N}/{Guid.NewGuid():N}";
        buffer.Position = 0;
        await store.StoreAsync(key, buffer, contentType, ct);

        var next = (await db.MuseumFiles.Where(x => x.EntryId == id).MaxAsync(x => (int?)x.SortOrder, ct) ?? -1) + 1;
        var file = new MuseumFile
        {
            EntryId = id, Kind = kind, Title = titulo!.Trim(), Story = Clean(historia), Credit = Clean(credito), ObjectKey = key,
            ContentType = contentType, SizeBytes = buffer.Length, Sha256 = integrity.Sha256, SortOrder = next, CreatedBySubject = http.User.FindFirstValue("sub")
        };
        db.MuseumFiles.Add(file);
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.archivo.subido", nameof(MuseumEntry), id.ToString(), null, AuditResults.Success,
            new { file.Kind, file.ContentType, file.SizeBytes }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(Item(file));
    }

    private static async Task<IResult> UpdateAsync(
        Guid fileId, MuseumFileRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, CancellationToken ct)
    {
        var file = await AreaFiles(http, db).SingleOrDefaultAsync(x => x.Id == fileId, ct);
        if (!await CanChangeFilesAsync(file?.EntryId ?? Guid.Empty, http, access, resolver, db, ct)) return Results.Forbid();
        if (file is null) return Results.NotFound(new { message = "El archivo no existe." });
        var error = MuseumFileRules.Validate(request);
        if (error is not null) return Results.BadRequest(new { message = error });
        file.Title = request.Title!.Trim();
        file.Story = Clean(request.Story);
        file.Credit = Clean(request.Credit);
        if (request.SortOrder is int order) file.SortOrder = order;
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.archivo.editado", nameof(MuseumEntry), file.EntryId.ToString(), null, AuditResults.Success, new { file.Kind }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(Item(file));
    }

    private static async Task<IResult> DeleteAsync(
        Guid fileId, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IInstitutionalMemberContextResolver resolver, IDocumentObjectStore store, CancellationToken ct)
    {
        var file = await AreaFiles(http, db).SingleOrDefaultAsync(x => x.Id == fileId, ct);
        if (!await CanChangeFilesAsync(file?.EntryId ?? Guid.Empty, http, access, resolver, db, ct)) return Results.Forbid();
        if (file is null) return Results.NotFound(new { message = "El archivo no existe." });
        db.MuseumFiles.Remove(file);
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"{PublicationArea.Of(http).AuditPrefix}.archivo.eliminado", nameof(MuseumEntry), file.EntryId.ToString(), null, AuditResults.Success, new { file.Kind }));
        await db.SaveChangesAsync(ct);
        try { await store.DeleteAsync(file.ObjectKey, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* el objeto huérfano no afecta al Museo */ }
        return Results.Ok(new { deleted = true });
    }

    private static string? Clean(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }
}
