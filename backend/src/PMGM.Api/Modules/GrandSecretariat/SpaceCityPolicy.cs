using System.Globalization;
using System.Text;

namespace PMGM.Api.Modules.GrandSecretariat;

/// <summary>
/// Un templo o sala pertenece a una ciudad; el Taller solo ve y reserva los de su ciudad.
/// Sin ciudad en el espacio = visible para todos los Talleres.
/// </summary>
public static class SpaceCityPolicy
{
    public static string? Normalize(string? city)
        => string.IsNullOrWhiteSpace(city) ? null : CollapseSpaces(city);

    public static bool IsVisibleTo(string? spaceCity, string? organizationCity)
    {
        if (string.IsNullOrWhiteSpace(spaceCity)) return true;
        if (string.IsNullOrWhiteSpace(organizationCity)) return false;
        return Key(spaceCity) == Key(organizationCity);
    }

    private static string Key(string value)
    {
        var decomposed = CollapseSpaces(value).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) builder.Append(char.ToLowerInvariant(ch));
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string CollapseSpaces(string value)
        => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
