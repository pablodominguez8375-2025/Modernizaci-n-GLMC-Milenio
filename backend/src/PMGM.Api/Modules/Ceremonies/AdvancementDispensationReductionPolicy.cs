namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Calcula únicamente el límite material de una reducción de ascenso.
/// Reglamento General art. 3.4: a lo sumo 50 % de los requisitos
/// de art. 3.2 d) y e). Por decisión del Sponsor (25-dic-2026) la Cámara
/// también puede dispensar hasta el 50 % de los trabajos (art. 3.2 b y c),
/// dejando escrito qué se dispensa. No acredita votación, acta, continuidad ni
/// resolución de Régimen Interior y NUNCA autoriza una ceremonia.
/// </summary>
public static class AdvancementDispensationReductionPolicy
{
    public const string SeniorityMonths = "seniority_months";

    public static bool TryCalculateEffectiveMinimum(
        string? requirementCode,
        int originalMinimum,
        int authorizedReduction,
        out int effectiveMinimum)
    {
        effectiveMinimum = originalMinimum;

        if (originalMinimum < 0 || authorizedReduction < 0)
            return false;

        // Antigüedad, asistencias y trabajos son dispensables hasta la mitad.
        // Una reducción cero conserva el mínimo original.
        var reducible = requirementCode is SeniorityMonths
            or AdvancementRequirementCodes.MeetingAttendance
            or AdvancementRequirementCodes.InstructionAttendance
            or AdvancementRequirementCodes.WorkPapers;

        if (!reducible) return false;

        // División entera: ante mínimos impares no se permite reducir
        // más de la mitad redondeando hacia arriba.
        if (authorizedReduction > originalMinimum / 2)
            return false;

        effectiveMinimum = originalMinimum - authorizedReduction;
        return true;
    }
}
