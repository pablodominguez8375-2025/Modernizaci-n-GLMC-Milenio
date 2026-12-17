using PMGM.Api.Modules.Ceremonies;

namespace PMGM.Api.Modules.GrandSecretariat;

public static class CeremonyReviewDecisionPolicy
{
    public const string Observe = "observe";
    public const string RequestAntecedents = "request_antecedents";
    public const string Reject = "reject";
    /// <summary>El auditor descarta por diseño el campo «Notes»; el motivo de la revisión se guarda en CeremonyValidation.</summary>
    public const string ReviewNoteValidationType = "grand_secretariat_review";

    public static bool IsSupportedCeremony(string ceremonyType)
        => ceremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation;

    public static bool IsAllowedDecision(string decision)
        => decision is Observe or RequestAntecedents or Reject;

    public static string ResultingStatus(string decision)
        => decision == Reject
            ? CeremonyCodes.RequestStatus.Rejected
            : CeremonyCodes.RequestStatus.Observed;

    public static string AuditAction(string decision)
        => decision switch
        {
            Observe => "grand_secretariat.ceremony.observed",
            RequestAntecedents => "grand_secretariat.ceremony.antecedents_requested",
            Reject => "grand_secretariat.ceremony.rejected",
            _ => throw new ArgumentOutOfRangeException(nameof(decision), decision, "Decisión no admitida.")
        };
}
