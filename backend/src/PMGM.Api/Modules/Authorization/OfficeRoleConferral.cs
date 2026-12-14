using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;

namespace PMGM.Api.Modules.Authorization;

/// <summary>
/// El cargo vigente cargado en la tabla de cargos (office_assignments) confiere el rol de Taller que le corresponde,
/// para que el menú y las vistas sean los de la demo aprobada sin asignar un perfil a mano. Los cargos de Tesorería y
/// Hospitalaria (áreas sensibles) NO se confieren solos: siguen exigiendo motivo y término por perfil dinámico.
/// El Máster nunca hereda cargos. Solo agrega roles de cuentas vinculadas a un Hermano (member_identity_links).
/// </summary>
public static class OfficeRoleConferral
{
    public static readonly IReadOnlyDictionary<string, string> RoleByOffice = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["worshipful_master"] = InstitutionalRoles.TallerVenerable,
        ["venerable_master"] = InstitutionalRoles.TallerVenerable,
        ["immediate_past_master"] = InstitutionalRoles.TallerInmediatoExVenerable,
        ["first_warden"] = InstitutionalRoles.TallerPrimerVigilante,
        ["second_warden"] = InstitutionalRoles.TallerSegundoVigilante,
        ["orator"] = InstitutionalRoles.TallerOrador,
        ["secretary"] = InstitutionalRoles.TallerSecretaria
    };

    public static bool IsCurrent(DateOnly? start, DateOnly? end, DateOnly today)
        => (start is null || start <= today) && (end is null || end >= today);

    public static async Task ApplyAsync(HttpContext context)
    {
        var user = context.User;
        var subject = DynamicTreasuryAccess.Subject(user);
        if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(subject)) return;
        var access = context.RequestServices.GetRequiredService<IInstitutionalAccessService>();
        if (access.IsPlatformSuperAdmin(user)) return;
        var db = context.RequestServices.GetRequiredService<PmgmDbContext>();
        var ct = context.RequestAborted;
        List<(string OfficeType, Guid OrganizationId, DateOnly? Start, DateOnly? End)> offices;
        try
        {
            var memberId = await db.Database.SqlQuery<Guid>(
                $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
            if (memberId == Guid.Empty) return;
            var rows = await db.OfficeAssignments.AsNoTracking().Where(x => x.MemberId == memberId)
                .Select(x => new { x.OfficeType, x.OrganizationId, x.StartDate, x.EndDate }).ToListAsync(ct);
            offices = rows.Select(x => (x.OfficeType, x.OrganizationId, x.StartDate, x.EndDate)).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return; // sin tabla o sin vínculo: no se confiere nada
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var claims = new List<Claim>();
        foreach (var o in offices)
        {
            if (!RoleByOffice.TryGetValue(o.OfficeType, out var role) || !IsCurrent(o.Start, o.End, today)) continue;
            if (!user.HasClaim(InstitutionalClaims.Role, role) && !claims.Any(c => c.Type == InstitutionalClaims.Role && c.Value == role))
                claims.Add(new Claim(InstitutionalClaims.Role, role));
            var org = o.OrganizationId.ToString();
            if (!user.HasClaim(InstitutionalClaims.Organization, org) && !claims.Any(c => c.Type == InstitutionalClaims.Organization && c.Value == org))
                claims.Add(new Claim(InstitutionalClaims.Organization, org));
        }
        if (claims.Count > 0) user.AddIdentity(new ClaimsIdentity(claims, "office-assignment"));
    }
}

public sealed class OfficeRoleConferralMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await OfficeRoleConferral.ApplyAsync(context);
        await next(context);
    }
}
