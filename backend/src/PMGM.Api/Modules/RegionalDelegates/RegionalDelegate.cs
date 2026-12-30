using System.Globalization;
using System.Text;

namespace PMGM.Api.Modules.RegionalDelegates;

/// <summary>Ciudad a cargo de un Delegado Regional. Se asigna al cargo (office_assignments) vigente del Delegado; un Delegado puede tener varias ciudades.</summary>
public sealed class RegionalDelegateCity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OfficeAssignmentId { get; set; }
    /// <summary>Nombre de la ciudad tal como se muestra.</summary>
    public required string City { get; set; }
    /// <summary>Nombre normalizado (minúsculas, sin tildes ni espacios sobrantes) para comparar con la ciudad de cada Taller.</summary>
    public required string CityKey { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? AssignedBySubject { get; set; }
}

public static class RegionalDelegateRules
{
    public const string OfficeCode = "delegado_regional";
    public const int MaxCities = 40;
    public const int MaxCityLength = 80;
    public const string TooManyCities = "Un Delegado Regional puede tener hasta 40 ciudades a su cargo.";
    public const string CityTooLong = "El nombre de una ciudad no puede superar los 80 caracteres.";
    public const string NotARegionalDelegate = "El cargo indicado no es de Delegado Regional.";
    public const string OfficeClosed = "El cargo de Delegado Regional ya no está vigente.";
    public const string Forbidden = "Su cargo no puede asignar ciudades a un Delegado Regional.";

    /// <summary>Normaliza una ciudad para compararla: sin tildes, en minúsculas y con espacios simples.</summary>
    public static string Key(string? city)
    {
        if (string.IsNullOrWhiteSpace(city)) return string.Empty;
        var decomposed = city.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return string.Join(' ', sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Limpia la lista pedida: quita vacías y repetidas (por nombre normalizado). Devuelve el error o null.</summary>
    public static (List<(string City, string Key)> Cities, string? Error) Clean(IEnumerable<string>? requested)
    {
        var result = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in requested ?? [])
        {
            var name = string.Join(' ', (raw ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (name.Length == 0) continue;
            if (name.Length > MaxCityLength) return (result, CityTooLong);
            var key = Key(name);
            if (seen.Add(key)) result.Add((name, key));
        }
        return (result, result.Count > MaxCities ? TooManyCities : null);
    }

    public static bool IsCurrent(DateOnly? start, DateOnly? end, DateOnly today) => (start is null || start <= today) && (end is null || end >= today);
}
