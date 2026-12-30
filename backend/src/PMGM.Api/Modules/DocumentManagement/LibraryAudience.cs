using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;

namespace PMGM.Api.Modules.DocumentManagement;

/// <summary>
/// Audiencia por cargo de las categorías de la Biblioteca Virtual (p. ej. los manuales de la plataforma, uno por cargo).
/// Sin cargos definidos la ve todo usuario con acceso a la Biblioteca. Con cargos, la ven quienes tienen alguno de ellos,
/// el Bibliotecario (que administra la Biblioteca) y el Venerable respecto de los cargos del Taller (lectura de los demás
/// perfiles de su Taller). La subcategoría hereda la audiencia de su categoría si no define la propia. El grado mínimo de
/// cada publicación se sigue aplicando aparte.
/// </summary>
public static class LibraryAudience
{
    public const int MaxRoles = 40;

    /// <summary>Cargos que se pueden elegir como audiencia.</summary>
    public static readonly string[] AssignableRoles =
    [
        InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerTesoreria,
        InstitutionalRoles.TallerHospitalaria, InstitutionalRoles.TallerOrador, InstitutionalRoles.TallerMaestroCeremonias,
        InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerSegundoVigilante, InstitutionalRoles.TallerInmediatoExVenerable,
        InstitutionalRoles.GranMaestria, InstitutionalRoles.GranSecretaria, InstitutionalRoles.RegimenInterior,
        InstitutionalRoles.GranTesoreria, InstitutionalRoles.GranHospitalaria, InstitutionalRoles.GranOrador,
        InstitutionalRoles.GranPrimerVigilante, InstitutionalRoles.GranSegundoVigilante, InstitutionalRoles.InmediatoExGranMaestro,
        InstitutionalRoles.JefaturaDepartamentoDocencia, InstitutionalRoles.GrandArchivist, InstitutionalRoles.Librarian,
        InstitutionalRoles.Communications, InstitutionalRoles.MuseumAdmin,
    ];

    private static readonly HashSet<string> TallerRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerTesoreria,
        InstitutionalRoles.TallerHospitalaria, InstitutionalRoles.TallerOrador, InstitutionalRoles.TallerMaestroCeremonias,
        InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerSegundoVigilante, InstitutionalRoles.TallerInmediatoExVenerable,
    };

    public static string[] Parse(string? stored)
        => string.IsNullOrWhiteSpace(stored)
            ? []
            : stored.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string? Serialize(IEnumerable<string> roles)
    {
        var list = roles.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        return list.Length == 0 ? null : string.Join(',', list);
    }

    /// <summary>Audiencia efectiva: la propia o, si no tiene, la de su categoría padre.</summary>
    public static string[] Effective(LibraryCategoryRow category, IReadOnlyDictionary<string, LibraryCategoryRow> byCode)
    {
        var own = Parse(category.AudienceRoles);
        if (own.Length > 0 || category.ParentCode is null) return own;
        return byCode.TryGetValue(category.ParentCode, out var parent) ? Parse(parent.AudienceRoles) : [];
    }

    public static bool CanSee(ClaimsPrincipal user, IInstitutionalAccessService access, IReadOnlyCollection<string> audience)
    {
        if (audience.Count == 0) return true;
        if (LibraryMagazineMetadataAuthorization.IsLibrarianProfile(user, access)) return true;
        if (access.HasRole(user, [.. audience])) return true;
        // El Venerable lee, en solo lectura, los perfiles de su Taller.
        return audience.Any(TallerRoles.Contains) && access.HasRole(user, InstitutionalRoles.TallerVenerable);
    }

    /// <summary>Valida los cargos elegidos; devuelve el texto a guardar (nulo = todos) o un mensaje de error.</summary>
    public static (string? Stored, string? Error) Validate(string[]? roles)
    {
        var clean = (roles ?? []).Select(x => (x ?? string.Empty).Trim().ToLowerInvariant()).Where(x => x.Length > 0).Distinct().ToArray();
        if (clean.Length > MaxRoles) return (null, "Demasiados cargos en la audiencia.");
        var invalid = clean.FirstOrDefault(x => !AssignableRoles.Contains(x, StringComparer.OrdinalIgnoreCase));
        if (invalid is not null) return (null, "Uno de los cargos de la audiencia no es válido.");
        return (Serialize(clean), null);
    }

    public sealed record LibraryCategoryRow(string Code, string? ParentCode, string? AudienceRoles);

    private static async Task<Dictionary<string, LibraryCategoryRow>> LoadAsync(DocumentManagementDbContext db, CancellationToken ct)
        => (await db.LibraryCategories.AsNoTracking().Select(x => new LibraryCategoryRow(x.Code, x.ParentCode, x.AudienceRoles)).ToListAsync(ct))
            .ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);

    /// <summary>Códigos de categoría (en minúsculas) cuyas publicaciones el usuario no debe ver.</summary>
    public static async Task<List<string>> HiddenCodesAsync(DocumentManagementDbContext db, ClaimsPrincipal user, IInstitutionalAccessService access, CancellationToken ct)
    {
        var byCode = await LoadAsync(db, ct);
        return byCode.Values
            .Where(row => !CanSee(user, access, Effective(row, byCode)))
            .Select(row => row.Code.ToLowerInvariant())
            .ToList();
    }

    /// <summary>Indica si el usuario puede ver publicaciones del tipo documental (código de categoría) indicado.</summary>
    public static async Task<bool> CanSeeTypeAsync(DocumentManagementDbContext db, ClaimsPrincipal user, IInstitutionalAccessService access, string documentType, CancellationToken ct)
    {
        var byCode = await LoadAsync(db, ct);
        return !byCode.TryGetValue(documentType, out var row) || CanSee(user, access, Effective(row, byCode));
    }
}
