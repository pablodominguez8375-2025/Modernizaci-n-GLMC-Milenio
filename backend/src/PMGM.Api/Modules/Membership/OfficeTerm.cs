namespace PMGM.Api.Modules.Membership;

/// <summary>Los cargos de Taller duran dos años desde su inicio (decisión del Sponsor, 14-dic-2026).
/// Al registrarlos sin fecha de término, vencen solos a los dos años; la Secretaría puede editar la fecha por la propuesta de historial.</summary>
public static class OfficeTerm
{
    public const int WorkshopYears = 2;

    /// <summary>Venerable y Secretaría NO vencen solos: deben entregar el cargo primero (registrar el término al entregarlo);
    /// si vencieran, nadie podría entrar a operar el Taller (Sponsor, 15-dic-2026). Incluir aquí los códigos en español si el catálogo cambia.</summary>
    public static readonly IReadOnlySet<string> NeverAutoExpire = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "worshipful_master", "venerable_master", "secretary",
    };

    public static bool AutoExpires(string? officeType) => !string.IsNullOrWhiteSpace(officeType) && !NeverAutoExpire.Contains(officeType.Trim());

    public static DateOnly? DefaultEnd(DateOnly? start, string? officeType) => AutoExpires(officeType) ? start?.AddYears(WorkshopYears) : null;
}
