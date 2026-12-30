using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement.Entities;

namespace PMGM.Api.Modules.DocumentManagement;

/// <summary>
/// Portada personalizada de cualquier publicación de la Biblioteca. Imagen PNG/JPEG de hasta 2 MiB: se valida
/// el tipo declarado y la firma real, se analiza con el antimalware y se guarda en el almacén documental. La
/// lectura sigue las mismas reglas de acceso del documento (publicado + grado) o es del editor autorizado;
/// nunca es pública.
/// </summary>
public static class LibraryCoverEndpoints
{
    public const long MaxCoverBytes = 2 * 1024 * 1024;

    public static IEndpointRouteBuilder MapLibraryCoverEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/biblioteca/{documentId:guid}/portada").WithTags("Biblioteca Virtual").RequireAuthorization();
        group.MapGet("", GetCoverAsync);
        group.MapPut("", SetCoverAsync);
        group.MapDelete("", RemoveCoverAsync);
        return endpoints;
    }

    private static async Task<IResult> GetCoverAsync(
        Guid documentId, HttpContext ctx, PmgmDbContext institutionalDb, DocumentManagementDbContext db,
        IInstitutionalAccessService access, IInstitutionalMemberContextResolver memberResolver,
        IDocumentObjectStore objectStore, CancellationToken ct)
    {
        var document = await db.InstitutionalDocuments.AsNoTracking().Include(x => x.Collection)
            .SingleOrDefaultAsync(x => x.Id == documentId, ct);
        if (document?.CoverObjectKey is null || document.CoverContentType is null) return Results.NotFound();

        var catalog = await DynamicAccessEndpoints.LoadAsync(institutionalDb, ct);
        var isEditor = LibraryMagazineMetadataAuthorization.CanEditCover(ctx.User, access, catalog, document);
        if (!isEditor)
        {
            if (document.Status != DocumentManagementCodes.DocumentStatus.Published || document.PublishedVersionId is null)
                return Results.NotFound();
            var member = await memberResolver.ResolveAsync(ctx.User, ct);
            if (!DocumentContentEndpoints.CanReadPublishedDocument(ctx, access, document, member?.EffectiveDegree))
                return Results.Forbid();
            if (!await LibraryAudience.CanSeeTypeAsync(db, ctx.User, access, document.DocumentType, ct)) return Results.NotFound();
        }
        if (!await objectStore.ExistsAsync(document.CoverObjectKey, ct)) return Results.NotFound();

        var content = await objectStore.OpenReadAsync(document.CoverObjectKey, ct);
        ctx.Response.Headers.CacheControl = "private, no-store";
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.Stream(content, document.CoverContentType, enableRangeProcessing: false);
    }

    private static async Task<IResult> SetCoverAsync(
        Guid documentId, HttpContext ctx, PmgmDbContext institutionalDb, DocumentManagementDbContext db,
        IInstitutionalAccessService access, IDocumentObjectStore objectStore, IDocumentMalwareScanner scanner,
        CancellationToken ct)
    {
        var document = await db.InstitutionalDocuments.Include(x => x.Collection)
            .SingleOrDefaultAsync(x => x.Id == documentId, ct);
        if (document is null) return Results.NotFound();
        var catalog = await DynamicAccessEndpoints.LoadAsync(institutionalDb, ct);
        if (!LibraryMagazineMetadataAuthorization.CanEditCover(ctx.User, access, catalog, document)) return Results.Forbid();

        var contentType = DocumentContentTypePolicy.Normalize(ctx.Request.ContentType);
        if (contentType is not ("image/png" or "image/jpeg"))
            return Results.Json(new { message = "La portada debe ser una imagen PNG o JPG." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        var length = ctx.Request.ContentLength;
        if (length is null)
            return Results.Json(new { message = "La carga requiere Content-Length." }, statusCode: StatusCodes.Status411LengthRequired);
        if (length <= 0) return Results.BadRequest(new { message = "La imagen está vacía." });
        if (length > MaxCoverBytes)
            return Results.Json(new { message = "La portada excede 2 MB." }, statusCode: StatusCodes.Status413PayloadTooLarge);

        var buffer = new MemoryStream((int)length.Value);
        await ctx.Request.Body.CopyToAsync(buffer, ct);
        if (buffer.Length != length || buffer.Length > MaxCoverBytes)
            return Results.BadRequest(new { message = "El tamaño recibido no coincide con el tamaño declarado." });

        buffer.Position = 0;
        if (!await DocumentContentTypePolicy.MatchesContentAsync(buffer, contentType, ct))
        {
            db.AuditEvents.Add(AuditEventFactory.Create(ctx, "library.cover.signature_rejected", nameof(InstitutionalDocument),
                document.Id.ToString(), document.OrganizationId, AuditResults.Rejected, new { ExpectedContentType = contentType }));
            await db.SaveChangesAsync(ct);
            return Results.Json(new { message = "El archivo no es una imagen PNG o JPG válida." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        DocumentMalwareScanResult scan;
        try
        {
            buffer.Position = 0;
            scan = await scanner.ScanAsync(buffer, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Results.Json(new { message = "No fue posible analizar la imagen. Intenta nuevamente más tarde." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        if (!scan.IsClean)
        {
            db.AuditEvents.Add(AuditEventFactory.Create(ctx, "library.cover.malware_rejected", nameof(InstitutionalDocument),
                document.Id.ToString(), document.OrganizationId, AuditResults.Rejected, new { }));
            await db.SaveChangesAsync(ct);
            return Results.Json(new { message = "La imagen fue rechazada por el análisis de seguridad." }, statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        buffer.Position = 0;
        var integrity = await DocumentContentIntegrity.ComputeAsync(buffer, ct);
        var newKey = $"library-covers/{document.Id:N}/{Guid.NewGuid():N}";
        buffer.Position = 0;
        await objectStore.StoreAsync(newKey, buffer, contentType, ct);

        var previousKey = document.CoverObjectKey;
        document.CoverObjectKey = newKey;
        document.CoverContentType = contentType;
        document.CoverSha256 = integrity.Sha256;
        document.CoverUpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(AuditEventFactory.Create(ctx, "library.cover.set", nameof(InstitutionalDocument),
            document.Id.ToString(), document.OrganizationId, AuditResults.Success,
            new { document.DocumentType, ContentType = contentType, SizeBytes = buffer.Length, Replaced = previousKey is not null }));
        await db.SaveChangesAsync(ct);
        if (previousKey is not null) await TryDeleteAsync(objectStore, previousKey, ct);

        ctx.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { documentId = document.Id, hasCover = true, updatedAtUtc = document.CoverUpdatedAtUtc });
    }

    private static async Task<IResult> RemoveCoverAsync(
        Guid documentId, HttpContext ctx, PmgmDbContext institutionalDb, DocumentManagementDbContext db,
        IInstitutionalAccessService access, IDocumentObjectStore objectStore, CancellationToken ct)
    {
        var document = await db.InstitutionalDocuments.Include(x => x.Collection)
            .SingleOrDefaultAsync(x => x.Id == documentId, ct);
        if (document is null) return Results.NotFound();
        var catalog = await DynamicAccessEndpoints.LoadAsync(institutionalDb, ct);
        if (!LibraryMagazineMetadataAuthorization.CanEditCover(ctx.User, access, catalog, document)) return Results.Forbid();
        if (document.CoverObjectKey is null) return Results.NoContent();

        var previousKey = document.CoverObjectKey;
        document.CoverObjectKey = null;
        document.CoverContentType = null;
        document.CoverSha256 = null;
        document.CoverUpdatedAtUtc = null;
        db.AuditEvents.Add(AuditEventFactory.Create(ctx, "library.cover.removed", nameof(InstitutionalDocument),
            document.Id.ToString(), document.OrganizationId, AuditResults.Success, new { document.DocumentType }));
        await db.SaveChangesAsync(ct);
        await TryDeleteAsync(objectStore, previousKey, ct);
        return Results.NoContent();
    }

    private static async Task TryDeleteAsync(IDocumentObjectStore store, string key, CancellationToken ct)
    {
        try { await store.DeleteAsync(key, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* el objeto huérfano no afecta al catálogo */ }
    }
}
