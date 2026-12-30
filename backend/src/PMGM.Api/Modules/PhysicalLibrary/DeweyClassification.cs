using System.Text.RegularExpressions;

namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>
/// Clasificación Decimal Dewey: diez clases principales (000 a 900) y un número libre de tres dígitos con decimales opcionales (por ejemplo 297.4).
/// La clase se deduce del primer dígito del número, de modo que nunca puede contradecirse con él. Lo usan la Biblioteca física y la Virtual.
/// </summary>
public static partial class DeweyClassification
{
    public const int MaxLength = 20;
    public const string Invalid = "El número Dewey debe tener tres dígitos y, si quiere, decimales; por ejemplo 297 o 297.4.";
    public const string InvalidClass = "Elija una de las diez clases Dewey (000 a 900).";

    /// <summary>Las diez clases principales, con el nombre oficial en español.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Classes =
    [
        ("000", "Generalidades, informática y obras de referencia"),
        ("100", "Filosofía y psicología"),
        ("200", "Religión"),
        ("300", "Ciencias sociales"),
        ("400", "Lenguas"),
        ("500", "Ciencias naturales y matemáticas"),
        ("600", "Tecnología y ciencias aplicadas"),
        ("700", "Artes y recreación"),
        ("800", "Literatura"),
        ("900", "Historia y geografía"),
    ];

    [GeneratedRegex(@"^\d{3}(\.\d{1,12})?$")]
    private static partial Regex NumberPattern();

    /// <summary>Limpia el número escrito (espacios y coma decimal). Devuelve null si venía vacío.</summary>
    public static string? Clean(string? value)
    {
        var text = value?.Trim().Replace(',', '.');
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>null si es válido o vacío (la clasificación es opcional); si no, el mensaje en español.</summary>
    public static string? Validate(string? value)
        => Clean(value) is { } n && !NumberPattern().IsMatch(n) ? Invalid : null;

    /// <summary>Clase principal (000 a 900) de un número válido, o null si no hay número.</summary>
    public static string? ClassOf(string? value)
        => Clean(value) is { Length: >= 3 } n && NumberPattern().IsMatch(n) ? n[0] + "00" : null;

    public static bool IsClass(string? code) => code is not null && Classes.Any(c => c.Code == code);
}
