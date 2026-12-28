namespace PMGM.Api.Modules.UserAccounts;

/// <summary>
/// Datos propios de una cuenta de plataforma (Máster o Superusuario): nombre para mostrar y celular.
/// El correo vive en el sistema de ingreso (Keycloak); el usuario de ingreso y el id no se tocan.
/// </summary>
public sealed class PlatformAccountProfile
{
    public required string Subject { get; init; }
    public string? DisplayName { get; set; }
    public string? MobilePhone { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public static class PlatformAccountProfileRules
{
    /// <returns>null si el nombre es válido (2 a 120 caracteres, sin caracteres de control).</returns>
    public static string? ValidateName(string? name)
    {
        var value = name?.Trim() ?? "";
        if (value.Length is < 2 or > 120 || value.Any(char.IsControl)) return "Escriba su nombre (2 a 120 caracteres).";
        return null;
    }

    /// <summary>Normaliza un celular: quita espacios, guiones y paréntesis; admite «+» inicial y 8 a 15 dígitos. Vacío = sin celular.</summary>
    public static bool TryNormalizePhone(string? input, out string? phone)
    {
        phone = null;
        var raw = input?.Trim() ?? "";
        if (raw.Length == 0) return true;
        var plus = raw.StartsWith('+');
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        var allowed = raw.All(c => char.IsDigit(c) || c is '+' or ' ' or '-' or '(' or ')');
        if (!allowed || digits.Length is < 8 or > 15 || (raw.Contains('+') && !plus)) return false;
        phone = (plus ? "+" : "") + digits;
        return true;
    }

    public static string MaskPhone(string? phone)
        => string.IsNullOrEmpty(phone) ? "" : "***" + phone[^Math.Min(3, phone.Length)..];
}
