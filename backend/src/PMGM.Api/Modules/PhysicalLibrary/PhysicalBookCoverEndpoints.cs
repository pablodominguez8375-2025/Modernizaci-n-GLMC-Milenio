using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;
using PMGM.Api.Modules.ModuleBanners;

namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>
/// Portada opcional de cada libro. La sube solo el Bibliotecario (PNG o JPG de hasta 1 MB, con texto alternativo). La ve quien
/// puede ver el libro por su grado; sin ficha vinculada no se entrega (no se revela que el libro exista).
/// </summary>
public static class PhysicalBookCoverEndpoints
{
    public static RouteGroupBuilder MapPhysicalBookCoverEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/libros/{id:guid}/portada", GetAsync);
        group.MapPost("/libros/{id:guid}/portada", UploadAsync);
        group.MapDelete("/libros/{id:guid}/portada", RemoveAsync);
        return group;
    }

    private static bool CanManage(HttpContext http, IInstitutionalAccessService access) => LibraryMagazineMetadataAuthorization.IsLibrarianProfile(http.User, access);

    private static object Dto(PhysicalBook b) => new { b.Id, hasCover = b.CoverObjectKey != null, coverVersion = b.CoverVersion, coverAlt = b.CoverAlt };

    private static async Task<IResult> GetAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IInstitutionalMemberContextResolver resolver, IDocumentObjectStore store, CancellationToken ct)
    {
        var book = await db.PhysicalBooks.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (book?.CoverObjectKey is null || book.CoverContentType is null) return Results.NotFound();
        var degree = CanManage(http, access) ? 3 : (await resolver.ResolveAsync(http.User, ct))?.EffectiveDegree ?? 0;
        if (book.MinimumDegree > degree || !await store.ExistsAsync(book.CoverObjectKey, ct)) return Results.NotFound();
        http.Response.Headers.CacheControl = "private, max-age=3600";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.Stream(await store.OpenReadAsync(book.CoverObjectKey, ct), book.CoverContentType, enableRangeProcessing: false);
    }

    private static async Task<IResult> UploadAsync(Guid id, string? alt, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access,
        IDocumentObjectStore store, IDocumentMalwareScanner scanner, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var book = await db.PhysicalBooks.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (book is null) return Results.NotFound(new { message = "El libro no existe." });
        if (SafeImageUpload.ValidateAlt(alt) is { } altError) return Results.BadRequest(new { message = altError });
        var (image, rejection) = await SafeImageUpload.ReadAsync(http, db, scanner, SafeImageUpload.MaxCoverBytes, "biblioteca_fisica.portada", nameof(PhysicalBook), id.ToString(), ct);
        if (rejection is not null) return rejection;

        var previous = book.CoverObjectKey;
        var key = $"physical-books/{id:N}/{Guid.NewGuid():N}";
        await store.StoreAsync(key, image!.Content, image.ContentType, ct);
        book.CoverObjectKey = key;
        book.CoverContentType = image.ContentType;
        book.CoverSha256 = image.Sha256;
        book.CoverAlt = alt!.Trim();
        book.CoverVersion++;
        Touch(book, http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.portada_subida", nameof(PhysicalBook), id.ToString(), null, AuditResults.Success, new { image.ContentType, Bytes = image.Content.Length }));
        await db.SaveChangesAsync(ct);
        if (previous is not null) await store.DeleteAsync(previous, ct);
        return Results.Ok(Dto(book));
    }

    private static async Task<IResult> RemoveAsync(Guid id, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, IDocumentObjectStore store, CancellationToken ct)
    {
        if (!CanManage(http, access)) return Results.Forbid();
        var book = await db.PhysicalBooks.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (book is null) return Results.NotFound(new { message = "El libro no existe." });
        if (book.CoverObjectKey is null) return Results.Ok(Dto(book));
        var previous = book.CoverObjectKey;
        book.CoverObjectKey = null; book.CoverContentType = null; book.CoverSha256 = null; book.CoverAlt = null;
        book.CoverVersion++;
        Touch(book, http);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "biblioteca_fisica.portada_quitada", nameof(PhysicalBook), id.ToString(), null, AuditResults.Success, new { }));
        await db.SaveChangesAsync(ct);
        await store.DeleteAsync(previous, ct);
        return Results.Ok(Dto(book));
    }

    private static void Touch(PhysicalBook book, HttpContext http)
    {
        book.UpdatedAtUtc = DateTimeOffset.UtcNow;
        book.UpdatedBySubject = http.User.FindFirst("sub")?.Value;
    }
}
