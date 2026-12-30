using System.Globalization;
using System.Text;

namespace PMGM.Api.Modules.RegionalDelegates;

/// <summary>Delegación: grupo con nombre propio de ciudades (por ejemplo «Maule» o «Perú»). La crea y la edita la Gran Maestría o la Gran Secretaría.</summary>
public sealed class RegionalDelegation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    /// <summary>Nombre normalizado, único entre Delegaciones.</summary>
    public required string NameKey { get; set; }
    /// <summary>«active» o «retired» (dada de baja; libera sus ciudades).</summary>
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

/// <summary>Ciudad de una Delegación. Una ciudad pertenece a una sola Delegación (índice único por ciudad normalizada).</summary>
public sealed class RegionalDelegationCity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DelegationId { get; set; }
    public required string City { get; set; }
    public required string CityKey { get; set; }
}

/// <summary>Delegación a cargo de un Delegado Regional (por su cargo vigente). Un Delegado puede tener varias Delegaciones.</summary>
public sealed class RegionalDelegateDelegation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OfficeAssignmentId { get; set; }
    public Guid DelegationId { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? AssignedBySubject { get; set; }
}

public static class RegionalDelegateRules
{
    public const string OfficeCode = "delegado_regional";
    public const int MaxCities = 60;
    public const int MaxNameLength = 80;
    public const int MaxCityLength = 80;
    public const string TooManyCities = "Una Delegación puede tener hasta 60 ciudades.";
    public const string CityTooLong = "El nombre de una ciudad no puede superar los 80 caracteres.";
    public const string NotARegionalDelegate = "El cargo indicado no es de Delegado Regional.";
    public const string OfficeClosed = "El cargo de Delegado Regional ya no está vigente.";
    public const string Forbidden = "Su cargo no puede administrar Delegaciones ni asignarlas a un Delegado Regional.";
    public const string NameInvalid = "Escriba el nombre de la Delegación (entre 3 y 80 caracteres).";
    public const string NameTaken = "Ya existe una Delegación con ese nombre.";
    public const string CityTaken = "Una ciudad solo puede estar en una Delegación; ya pertenece a otra: ";
    public const string UnknownDelegation = "Una de las Delegaciones indicadas no existe o fue dada de baja.";
    public const string NotFound = "La Delegación no existe.";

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

    /// <summary>Valida y limpia el nombre. Devuelve el nombre sin espacios sobrantes o el error.</summary>
    public static (string Name, string? Error) CleanName(string? raw)
    {
        var name = string.Join(' ', (raw ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return name.Length is < 3 or > MaxNameLength ? (name, NameInvalid) : (name, null);
    }

    /// <summary>Delegaciones vigentes de la Orden al iniciar el sistema. Sin ciudades: las asigna la Gran Secretaría.</summary>
    public static readonly string[] InitialDelegations = ["Valparaíso", "Ñuble y Bío Bío", "Norte", "Maule", "Araucanía", "Perú"];

    public static bool IsCurrent(DateOnly? start, DateOnly? end, DateOnly today) => (start is null || start <= today) && (end is null || end >= today);
}
