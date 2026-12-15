namespace PMGM.Api.Modules.Membership;

/// <summary>Los cargos de Taller duran dos años desde su inicio (decisión del Sponsor, 14-dic-2026).
/// Al registrarlos sin fecha de término, vencen solos a los dos años; la Secretaría puede editar la fecha por la propuesta de historial.</summary>
public static class OfficeTerm
{
    public const int WorkshopYears = 2;

    public static DateOnly? DefaultEnd(DateOnly? start) => start?.AddYears(WorkshopYears);
}
