using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;

namespace PMGM.Api.Modules.ModuleBanners;

/// <summary>
/// Encabezados editables de Biblioteca Virtual, Biblioteca física, Museo, Comunicaciones y Documentos oficiales. Cualquier usuario autenticado
/// los ve; solo los edita quien administra cada módulo (Bibliotecario para ambas bibliotecas, Museo, Comunicaciones, Gran Archivero).
/// La imagen sigue las mismas reglas de seguridad que las fotografías del Museo.
/// </summary>
public static class ModuleBannerEndpoints
{
    public static IEndpointRouteBuilder MapModuleBannerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/encabezados").WithTags("Encabezados de módulos").RequireAuthorization();
        group.MapGet("/{module}", GetAsync);
        group.MapGet("/{module}/imagen", ImageAsync);
        group.MapPut("/{module}", SaveParagraphAsync);
        group.MapPost("/{module}/imagen", UploadImageAsync);
        group.MapDelete("/{module}/imagen", RemoveImageAsync);
        return endpoints;
    }

    public static bool CanEdit(string module, HttpContext http, IInstitutionalAccessService access) => module switch
    {
        ModuleBannerKeys.VirtualLibrary or ModuleBannerKeys.PhysicalLibrary => LibraryMagazineMetadataAuthorization.IsLibrarianProfile(http.User, access),
        ModuleBannerKeys.Museum => access.CanManageMuseum(http.User),
        ModuleBannerKeys.Communications => access.CanManageCommunications(http.User),
        ModuleBannerKeys.OfficialDocuments => access.CanManageGrandArchive(http.User),
        _ => false
    };

    public static string? ValidateParagraph(string? paragraph)
    {
        var text = paragraph?.Trim() ?? "";
        if (text.Length > ModuleBannerKeys.MaxParagraph) return $"El párrafo admite hasta {ModuleBannerKeys.MaxParagraph} caracteres.";
        if (text.Any(c => char.IsControl(c) && c != '\n')) return "El párrafo contiene caracteres no permitidos.";
        return null;
    }

    private static object Dto(string module, ModuleBanner? x, bool canEdit) => new
    {
        module, paragraph = x?.Paragraph, hasImage = x?.ImageObjectKey is not null, imageVersion = x?.ImageVersion ?? 0, imageAlt = x?.ImageAlt, canEdit
    };

    private static async Task<IResult> GetAsync(string module, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!ModuleBannerKeys.All.Contains(module)) return Results.NotFound();
        http.Response.Headers.CacheControl = "private, no-store";
        var row = await db.ModuleBanners.AsNoTracking().SingleOrDefaultAsync(x => x.ModuleKey == module, ct);
        return Results.Ok(Dto(module, row, CanEdit(module, http, access)));
    }

    private static async Task<IResult> ImageAsync(string module, HttpContext http, PmgmDbContext db, IDocumentObjectStore store, CancellationToken ct)
    {
        if (!ModuleBannerKeys.All.Contains(module)) return Results.NotFound();
        var row = await db.ModuleBanners.AsNoTracking().SingleOrDefaultAsync(x => x.ModuleKey == module, ct);
        if (row?.ImageObjectKey is null || row.ImageContentType is null || !await store.ExistsAsync(row.ImageObjectKey, ct)) return Results.NotFound();
        http.Response.Headers.CacheControl = "private, max-age=3600";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.Stream(await store.OpenReadAsync(row.ImageObjectKey, ct), row.ImageContentType, enableRangeProcessing: false);
    }

    private static async Task<ModuleBanner> RowAsync(string module, PmgmDbContext db, CancellationToken ct)
    {
        var row = await db.ModuleBanners.SingleOrDefaultAsync(x => x.ModuleKey == module, ct);
        if (row is not null) return row;
        row = new ModuleBanner { ModuleKey = module };
        db.ModuleBanners.Add(row);
        return row;
    }

    private static async Task<IResult> SaveParagraphAsync(string module, ParagraphRequest request, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!ModuleBannerKeys.All.Contains(module)) return Results.NotFound();
        if (!CanEdit(module, http, access)) return Results.Forbid();
        if (ValidateParagraph(request.Paragraph) is { } error) return Results.BadRequest(new { message = error });
        var row = await RowAsync(module, db, ct);
        row.Paragraph = string.IsNullOrWhiteSpace(request.Paragraph) ? null : request.Paragraph.Trim();
        Touch(row, http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "encabezado.parrafo_editado", nameof(ModuleBanner), module, null, AuditResults.Success, new { Length = row.Paragraph?.Length ?? 0 }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(Dto(module, row, true));
    }

    private static async Task<IResult> UploadImageAsync(string module, string? alt, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IDocumentObjectStore store, IDocumentMalwareScanner scanner, CancellationToken ct)
    {
        if (!ModuleBannerKeys.All.Contains(module)) return Results.NotFound();
        if (!CanEdit(module, http, access)) return Results.Forbid();
        if (SafeImageUpload.ValidateAlt(alt) is { } altError) return Results.BadRequest(new { message = altError });
        var (image, rejection) = await SafeImageUpload.ReadAsync(http, db, scanner, SafeImageUpload.MaxBannerBytes, "encabezado.imagen", nameof(ModuleBanner), module, ct);
        if (rejection is not null) return rejection;

        var row = await RowAsync(module, db, ct);
        var previous = row.ImageObjectKey;
        var key = $"banners/{module}/{Guid.NewGuid():N}";
        await store.StoreAsync(key, image!.Content, image.ContentType, ct);
        row.ImageObjectKey = key;
        row.ImageContentType = image.ContentType;
        row.ImageSha256 = image.Sha256;
        row.ImageAlt = alt!.Trim();
        row.ImageVersion++;
        Touch(row, http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "encabezado.imagen_subida", nameof(ModuleBanner), module, null, AuditResults.Success, new { image.ContentType, Bytes = image.Content.Length }));
        await db.SaveChangesAsync(ct);
        if (previous is not null) await store.DeleteAsync(previous, ct);
        return Results.Ok(Dto(module, row, true));
    }

    private static async Task<IResult> RemoveImageAsync(string module, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IDocumentObjectStore store, CancellationToken ct)
    {
        if (!ModuleBannerKeys.All.Contains(module)) return Results.NotFound();
        if (!CanEdit(module, http, access)) return Results.Forbid();
        var row = await db.ModuleBanners.SingleOrDefaultAsync(x => x.ModuleKey == module, ct);
        if (row?.ImageObjectKey is null) return Results.Ok(Dto(module, row, true));
        var previous = row.ImageObjectKey;
        row.ImageObjectKey = null; row.ImageContentType = null; row.ImageSha256 = null; row.ImageAlt = null;
        row.ImageVersion++;
        Touch(row, http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "encabezado.imagen_quitada", nameof(ModuleBanner), module, null, AuditResults.Success, new { }));
        await db.SaveChangesAsync(ct);
        await store.DeleteAsync(previous, ct);
        return Results.Ok(Dto(module, row, true));
    }

    private static void Touch(ModuleBanner row, HttpContext http)
    {
        row.UpdatedAtUtc = DateTimeOffset.UtcNow;
        row.UpdatedBySubject = http.User.FindFirst("sub")?.Value;
    }

    public sealed record ParagraphRequest(string? Paragraph);
}
