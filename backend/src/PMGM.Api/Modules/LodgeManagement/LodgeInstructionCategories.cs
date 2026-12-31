using System.Globalization;
using System.Text;

namespace PMGM.Api.Modules.LodgeManagement;

/// <summary>
/// Categorías de instrucción: cinco base, definidas por el Sponsor (30-12-2026), y las que cada Taller crea al registrar una sesión.
/// Una categoría existe mientras alguna instrucción del Taller la use; por eso no hay una tabla aparte que mantener.
/// </summary>
public static class LodgeInstructionCategories
{
    public const int MaxLength = 80;
    public static readonly IReadOnlyList<string> Base = [
        "Simbolismo y Esoterismo", "Ritualística y Liturgia", "Filosofía y Moral",
        "Historia Masónica", "Legislación y Administración (Jurisprudencia)"
    ];

    public static IReadOnlyList<string> List(IEnumerable<string?> used)
        => Base.Concat(used.OfType<string>().OrderBy(Key, StringComparer.Ordinal).ThenBy(x => x, StringComparer.Ordinal))
            .DistinctBy(Key)
            .ToArray();

    public static bool IsBase(string value) => Base.Any(x => Key(x) == Key(value));

    /// <summary>Nombre limpio, o el ya existente si solo difiere en mayúsculas, tildes o espacios. Nulo si no es válido.</summary>
    public static string? Resolve(string? value, IEnumerable<string?> used)
    {
        var name = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length is 0 or > MaxLength || !name.Any(char.IsLetter)) return null;
        var key = Key(name);
        return List(used).FirstOrDefault(x => Key(x) == key) ?? char.ToUpper(name[0], CultureInfo.InvariantCulture) + name[1..];
    }

    // La ñ se conserva: «Año» y «Ano» no son la misma palabra.
    private static string Key(string value)
        => string.Concat(value.ToLowerInvariant().Normalize(NormalizationForm.FormC)
            .Select(c => c == 'ñ' ? "ñ" : string.Concat(c.ToString().Normalize(NormalizationForm.FormD)
                .Where(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark))));
}
