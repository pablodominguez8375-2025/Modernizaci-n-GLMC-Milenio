using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Hospitalaria;
using PMGM.Api.Modules.Notifications;
using PMGM.Api.Modules.PhysicalLibrary;

namespace PMGM.Api.Modules.Membership;

/// <summary>Una de las tres áreas que el Taller revisa antes de una carta de retiro voluntario.</summary>
public sealed record ClearanceItem(string Area, string Label, bool Ok, string Summary);

/// <summary>
/// Sponsor, 30-12-2026: antes de hacer la carta de retiro voluntario el Hermano debe estar al día con Tesorería del Taller,
/// Hospitalaria y Biblioteca física. Es una ALERTA para la Secretaría y el Venerable: informa, no bloquea.
/// </summary>
public static class WithdrawalClearance
{
    public const string Treasury = "tesoreria";
    public const string Hospitalaria = "hospitalaria";
    public const string PhysicalLibrary = "biblioteca_fisica";
    public const string Template = "withdrawal.clearance_pending";
    private static readonly string[] AlertOffices = ["venerable_maestro", "secretario"];

    public static ClearanceItem TreasuryItem(int overduePeriods) => new(Treasury, "Tesorería del Taller", overduePeriods == 0,
        overduePeriods == 0 ? "Al día." : overduePeriods == 1 ? "Tiene 1 mes de cuota vencida." : $"Tiene {overduePeriods} meses de cuota vencida.");

    public static ClearanceItem HospitalariaItem(int pendingObligations) => new(Hospitalaria, "Hospitalaria", pendingObligations == 0,
        pendingObligations == 0 ? "Al día." : pendingObligations == 1 ? "Tiene 1 reposición pendiente." : $"Tiene {pendingObligations} reposiciones pendientes.");

    public static ClearanceItem LibraryItem(int onLoan, int overdue, int onHold)
    {
        if (onLoan == 0 && onHold == 0) return new(PhysicalLibrary, "Biblioteca física", true, "Al día.");
        var parts = new List<string>();
        if (onLoan > 0) parts.Add(onLoan == 1 ? "tiene 1 libro en préstamo" : $"tiene {onLoan} libros en préstamo");
        if (overdue > 0) parts.Add(overdue == 1 ? "1 está atrasado" : $"{overdue} están atrasados");
        if (onHold > 0) parts.Add(onHold == 1 ? "1 libro apartado sin retirar" : $"{onHold} libros apartados sin retirar");
        var text = string.Join(", ", parts);
        return new(PhysicalLibrary, "Biblioteca física", false, char.ToUpperInvariant(text[0]) + text[1..] + ".");
    }

    public static async Task<List<ClearanceItem>> ReadAsync(PmgmDbContext db, Guid memberId, Guid organizationId, DateOnly today, CancellationToken ct)
    {
        var dues = await GraduateDuesStandingReader.ReadAsync(db, organizationId, memberId, today, ct);
        var obligations = await db.DeathReplenishmentObligations.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.Status != HospitalariaCodes.ReplenishmentStatus.Paid)
            .Select(x => new { x.AmountDue, Paid = x.Payments.Sum(p => p.Amount) }).ToListAsync(ct);
        var loans = await db.PhysicalBookLoans.AsNoTracking()
            .Where(x => x.MemberId == memberId && (x.Status == PhysicalLoanStatus.Active || x.Status == PhysicalLoanStatus.Ready))
            .Select(x => new { x.Status, x.DueOn }).ToListAsync(ct);
        var onLoan = loans.Where(x => x.Status == PhysicalLoanStatus.Active).ToList();
        return
        [
            TreasuryItem(dues.OverduePeriods),
            HospitalariaItem(obligations.Count(x => x.AmountDue - x.Paid > 0m)),
            LibraryItem(onLoan.Count, onLoan.Count(x => x.DueOn is { } due && due < today), loans.Count(x => x.Status == PhysicalLoanStatus.Ready))
        ];
    }

    /// <summary>Avisa a la Secretaría y al Venerable del Taller (bandeja). Un aviso que falla nunca deshace la solicitud.</summary>
    public static async Task<int> NotifyAsync(PmgmDbContext db, IInstitutionalNotificationService notifications, Guid organizationId, Guid memberId,
        Guid requestId, IReadOnlyList<ClearanceItem> pending, DateOnly today, ILogger logger, CancellationToken ct)
    {
        if (pending.Count == 0) return 0;
        try
        {
            var name = await db.Members.AsNoTracking().Where(m => m.Id == memberId).Select(m => m.Person.FirstNames + " " + m.Person.LastNames).SingleOrDefaultAsync(ct) ?? "el hermano";
            var detail = $"Q:.H:., antes de la carta de retiro voluntario de {name}: " + string.Join(" ", pending.Select(x => $"{x.Label}: {x.Summary}"));
            var holders = await db.OfficeAssignments.AsNoTracking()
                .Where(x => AlertOffices.Contains(x.OfficeType) && x.OrganizationId == organizationId && (x.StartDate == null || x.StartDate <= today) && (x.EndDate == null || x.EndDate >= today))
                .Select(x => x.MemberId).Distinct().ToListAsync(ct);
            var created = 0;
            foreach (var holder in holders)
            {
                var subjects = await db.Database.SqlQuery<string>(
                    $"SELECT DISTINCT \"Subject\" AS \"Value\" FROM core.member_identity_links WHERE \"MemberId\" = {holder} AND \"RevokedAtUtc\" IS NULL").ToListAsync(ct);
                foreach (var subject in subjects)
                {
                    var result = await notifications.QueueAsync(new QueueNotificationCommand(Template, null, Template, subject, null, [NotificationCodes.Channel.Internal],
                        new Dictionary<string, string?> { ["detail"] = detail }, $"withdrawal-clearance:{requestId:N}:{subject}", requestId.ToString("N"),
                        requestId.ToString(), "/lodge", false, null, false, null, "member_withdrawal_request", requestId.ToString()), ct);
                    if (result.Created) created++;
                }
            }
            return created;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudieron enviar los avisos previos a la carta de retiro {RequestId}.", requestId);
            return 0;
        }
    }
}
