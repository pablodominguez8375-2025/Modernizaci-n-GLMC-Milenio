using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Treasury.Entities;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Reglamento Art. 3.2 a: «estar a plomo con el Tesoro de la Logia». Misma noción de mora que la ficha personal
/// (saldo vencido): cuotas de meses anteriores al mes en curso, con saldo impago en la tesorería del Taller.
/// El mes en curso no cuenta como vencido.
/// </summary>
public static class GraduateDuesStandingReader
{
    public static async Task<GraduateDuesStanding> ReadAsync(
        PmgmDbContext db, Guid organizationId, Guid? memberId, DateOnly today, CancellationToken cancellationToken)
    {
        if (memberId is null) return new GraduateDuesStanding(false, 0);

        var currentPeriod = today.Year * 100 + today.Month;
        var charges = await db.LodgeMemberCharges.AsNoTracking()
            .Include(x => x.Payments).Include(x => x.Allocations)
            .Where(x => x.OrganizationId == organizationId && x.MemberId == memberId.Value &&
                        x.PeriodYear * 100 + x.PeriodMonth < currentPeriod)
            .ToListAsync(cancellationToken);

        return new GraduateDuesStanding(true, CountOverduePeriods(charges, currentPeriod));
    }

    /// <summary>Meses anteriores al período en curso (AAAAMM) con saldo impago.</summary>
    public static int CountOverduePeriods(IEnumerable<LodgeMemberCharge> charges, int currentPeriod) => charges
        .Where(x => x.PeriodYear * 100 + x.PeriodMonth < currentPeriod &&
                    x.MemberAmount - (x.Payments.Sum(p => p.Amount) + x.Allocations.Sum(a => a.Amount)) > 0m)
        .Select(x => x.PeriodYear * 100 + x.PeriodMonth)
        .Distinct()
        .Count();
}
