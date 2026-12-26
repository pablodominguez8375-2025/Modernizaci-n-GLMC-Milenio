namespace PMGM.Api.Modules.Admissions;

/// <summary>Causas de la Carta de Retiro Forzoso (Reglamento, arts. 4.2 y 4.5).</summary>
public static class ForcedWithdrawalCause
{
    public const string UnjustifiedAbsence = "unjustified_absence";
    public const string NonPayment = "non_payment";
    public const string LackOfMasonicSpirit = "lack_of_masonic_spirit";

    public static bool IsValid(string? value) => value is UnjustifiedAbsence or NonPayment or LackOfMasonicSpirit;
}

public sealed record ForcedWithdrawalReinstatementInput(
    string Cause,
    DateOnly LetterDate,
    bool? DuesPaid,
    bool? ChamberFavorableResolution,
    bool? IssuingLodgeActive,
    bool GrandMasterAuthorization);

public sealed record ForcedWithdrawalReinstatementResult(bool Complies, string Reason);

/// <summary>
/// Art. 2.2 del Reglamento: no se tramitan en Logia reintegros de masones con Carta de Retiro Forzoso mientras no se cumpla
/// (a) un año desde la carta si fue por inasistencia injustificada; (b) cuotas adeudadas canceladas (art. 4.4) si fue por falta de pago;
/// (c) resolución favorable de la Cámara del Medio que la emitió si fue por falta de espíritu masónico.
/// Transcurridos dos años desde la carta, si la Logia emisora no está en actividad, basta la autorización del Gran Maestro.
/// </summary>
public static class ForcedWithdrawalReinstatementPolicy
{
    public static ForcedWithdrawalReinstatementResult Evaluate(ForcedWithdrawalReinstatementInput input, DateOnly asOf)
    {
        if (input.LetterDate > asOf)
            return new(false, "La fecha de la Carta de Retiro Forzoso no puede ser futura.");

        if (input.GrandMasterAuthorization)
        {
            if (input.IssuingLodgeActive != false)
                return new(false, "La autorización del Gran Maestro solo sustituye los requisitos si el Taller que emitió la carta no está en actividad.");
            if (asOf < input.LetterDate.AddYears(2))
                return new(false, "La autorización del Gran Maestro solo procede transcurridos dos años desde la carta.");
            return new(true, "Reintegro autorizado por el Gran Maestro: pasaron dos años desde la carta y el Taller emisor no está en actividad (art. 2.2).");
        }

        switch (input.Cause)
        {
            case ForcedWithdrawalCause.UnjustifiedAbsence:
                return asOf >= input.LetterDate.AddYears(1)
                    ? new(true, "Transcurrió un año desde la carta de Retiro Forzoso por inasistencia injustificada (art. 2.2 a).")
                    : new(false, $"Debe transcurrir un año desde la carta; se cumple el {input.LetterDate.AddYears(1):yyyy-MM-dd} (art. 2.2 a).");
            case ForcedWithdrawalCause.NonPayment:
                return input.DuesPaid == true
                    ? new(true, "Las cuotas adeudadas están canceladas según el art. 4.4 (art. 2.2 b).")
                    : new(false, "Deben estar canceladas las cuotas adeudadas según el art. 4.4 (art. 2.2 b).");
            case ForcedWithdrawalCause.LackOfMasonicSpirit:
                return input.ChamberFavorableResolution == true
                    ? new(true, "La Cámara del Medio que emitió la carta resolvió favorablemente la reincorporación (art. 2.2 c).")
                    : new(false, "Se requiere resolución favorable de la Cámara del Medio que emitió la carta (art. 2.2 c).");
            default:
                return new(false, "Indique la causa de la Carta de Retiro Forzoso.");
        }
    }
}
