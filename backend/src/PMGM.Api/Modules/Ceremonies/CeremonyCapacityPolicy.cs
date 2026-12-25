using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Reglamento 1.6 (iniciación) y 3.5 (aumento de salario y exaltación): hasta tres graduantes por ceremonia.
/// Decisión del Sponsor (24-dic-2026): una ceremonia es el mismo Taller, el mismo tipo y la misma fecha propuesta.
/// </summary>
public static class CeremonyCapacityPolicy
{
    public const int MaxGraduatesPerCeremony = 3;
    public const string ErrorCode = "ceremony_graduate_limit";

    private static readonly string[] ActiveStatuses =
    [
        CeremonyCodes.RequestStatus.Draft, CeremonyCodes.RequestStatus.UnderReview, CeremonyCodes.RequestStatus.Eligible,
        CeremonyCodes.RequestStatus.Observed, CeremonyCodes.RequestStatus.Authorized
    ];

    /// <summary>Sólo aplica a iniciación, aumento de salario y exaltación (las que fijan tres graduantes).</summary>
    public static bool Applies(string ceremonyType) =>
        ceremonyType is CeremonyCodes.Type.Initiation or CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation;

    public static bool IsFull(int activeRequests) => activeRequests >= MaxGraduatesPerCeremony;

    public static string Message(string ceremonyType) =>
        $"Esa ceremonia ya tiene {MaxGraduatesPerCeremony} graduantes para la misma fecha (Reglamento {(ceremonyType == CeremonyCodes.Type.Initiation ? "1.6" : "3.5")}). Proponga otra fecha.";

    public static async Task<bool> WouldExceedAsync(PmgmDbContext db, Guid organizationId, string ceremonyType, DateOnly? proposedDate,
        Guid? exceptRequestId, CancellationToken cancellationToken)
    {
        if (!Applies(ceremonyType) || proposedDate is null) return false;
        var active = await db.CeremonyRequests.CountAsync(x =>
            x.OrganizationId == organizationId && x.CeremonyType == ceremonyType && x.ProposedDate == proposedDate &&
            ActiveStatuses.Contains(x.Status) && (exceptRequestId == null || x.Id != exceptRequestId), cancellationToken);
        return IsFull(active);
    }
}
