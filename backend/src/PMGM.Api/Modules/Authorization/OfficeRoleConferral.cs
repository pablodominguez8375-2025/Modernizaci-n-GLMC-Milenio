using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Bootstrap;

namespace PMGM.Api.Modules.Authorization;

/// <summary>
/// El cargo vigente cargado en la tabla de cargos (office_assignments) confiere el rol de Taller que le corresponde,
/// para que el menú y las vistas sean los de la demo aprobada sin asignar un perfil a mano. Los cargos de Tesorería y
/// Hospitalaria se confieren como el resto de los cargos: los de Taller los registra la Secretaría de forma directa y
/// auditada; los de la Orden exigen respaldo obligatorio.
/// El Máster nunca hereda cargos. Solo agrega roles de cuentas vinculadas a un Hermano (member_identity_links).
/// </summary>
public static class OfficeRoleConferral
{
    public static readonly IReadOnlyDictionary<string, string> RoleByOffice = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["venerable_maestro"] = InstitutionalRoles.TallerVenerable,
        ["inmediato_ex_venerable_maestro"] = InstitutionalRoles.TallerInmediatoExVenerable,
        ["primer_vigilante"] = InstitutionalRoles.TallerPrimerVigilante,
        ["segundo_vigilante"] = InstitutionalRoles.TallerSegundoVigilante,
        ["orador"] = InstitutionalRoles.TallerOrador,
        ["secretario"] = InstitutionalRoles.TallerSecretaria,
        ["maestro_de_ceremonias"] = InstitutionalRoles.TallerMaestroCeremonias,
        // Tesorería y Hospitalaria del Taller confieren su rol al registrarse como cargo (Sponsor 15-12-2026): los registra la
        // Secretaría del Taller, directo y auditado. Los adjuntos no confieren. Un Hermano suma los roles de todos sus cargos.
        ["tesorero"] = InstitutionalRoles.TallerTesoreria,
        ["hospitalario"] = InstitutionalRoles.TallerHospitalaria,
        ["worshipful_master"] = InstitutionalRoles.TallerVenerable,
        ["venerable_master"] = InstitutionalRoles.TallerVenerable,
        ["immediate_past_master"] = InstitutionalRoles.TallerInmediatoExVenerable,
        ["first_warden"] = InstitutionalRoles.TallerPrimerVigilante,
        ["second_warden"] = InstitutionalRoles.TallerSegundoVigilante,
        ["orator"] = InstitutionalRoles.TallerOrador,
        ["secretary"] = InstitutionalRoles.TallerSecretaria,
        ["master_of_ceremonies"] = InstitutionalRoles.TallerMaestroCeremonias,
        ["treasurer"] = InstitutionalRoles.TallerTesoreria,
        ["hospitalaria"] = InstitutionalRoles.TallerHospitalaria
    };

    /// <summary>
    /// Cargos de la Orden. Solo confieren si el cargo está registrado en la organización tipo Gran Logia: un cargo con
    /// este código registrado en un Taller no concede nada (evita que un Taller se otorgue permisos de toda la Orden).
    /// Gran Tesorero y Gran Hospitalario confieren sus roles; el flujo de registro exige respaldo normativo.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> OrderRoleByOffice = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["gran_maestro"] = InstitutionalRoles.GranMaestria,
        ["inmediato_ex_gran_maestro"] = InstitutionalRoles.InmediatoExGranMaestro,
        ["gran_primer_vigilante"] = InstitutionalRoles.GranPrimerVigilante,
        ["gran_segundo_vigilante"] = InstitutionalRoles.GranSegundoVigilante,
        ["gran_orador"] = InstitutionalRoles.GranOrador,
        ["gran_secretario"] = InstitutionalRoles.GranSecretaria,
        ["gran_tesorero"] = InstitutionalRoles.GranTesoreria,
        ["gran_hospitalario"] = InstitutionalRoles.GranHospitalaria,
        ["gran_archivero"] = InstitutionalRoles.GrandArchivist,
        ["bibliotecario"] = InstitutionalRoles.Librarian,
        ["comunicaciones"] = InstitutionalRoles.Communications,
        ["administracion_museo"] = InstitutionalRoles.MuseumAdmin,
        ["regimen_interior"] = InstitutionalRoles.RegimenInterior,
        ["jefatura_departamento_docencia"] = InstitutionalRoles.JefaturaDepartamentoDocencia,
    };

    private const string WorkshopOrganizationType = "workshop";
    private const string GrandLodgeOrganizationType = "grand_lodge";

    /// <summary>Rol que confiere un cargo según el tipo de organización donde está registrado (null si no confiere).</summary>
    public static string? RoleFor(string officeType, string organizationType)
    {
        officeType = OfficeCodeCatalog.Canonicalize(officeType);
        if (string.Equals(organizationType, WorkshopOrganizationType, StringComparison.Ordinal))
            return RoleByOffice.GetValueOrDefault(officeType);
        if (string.Equals(organizationType, GrandLodgeOrganizationType, StringComparison.Ordinal))
            return OrderRoleByOffice.GetValueOrDefault(officeType);
        return null;
    }

    /// <summary>El Delegado Regional se confiere aparte: su cargo no entra en <see cref="OrderRoleByOffice"/> para no darle alcance de toda la Orden.</summary>
    public static bool IsRegionalDelegate(string officeType, string organizationType)
        => string.Equals(organizationType, GrandLodgeOrganizationType, StringComparison.Ordinal)
           && OfficeCodeCatalog.Canonicalize(officeType) == "delegado_regional";

    public static bool IsOrderRole(string role) => OrderRoleByOffice.Values.Contains(role);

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
        List<(string OfficeType, Guid OrganizationId, string OrganizationType, DateOnly? Start, DateOnly? End)> offices;
        try
        {
            var memberId = await db.Database.SqlQuery<Guid>(
                $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
            if (memberId == Guid.Empty) return;
            var rows = await db.OfficeAssignments.AsNoTracking().Where(x => x.MemberId == memberId)
                .Select(x => new { x.OfficeType, x.OrganizationId, OrganizationType = x.Organization.Type, x.StartDate, x.EndDate }).ToListAsync(ct);
            offices = rows.Select(x => (x.OfficeType, x.OrganizationId, x.OrganizationType, x.StartDate, x.EndDate)).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return; // sin tabla o sin vínculo: no se confiere nada
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var claims = new List<Claim>();
        foreach (var o in offices)
        {
            if (IsRegionalDelegate(o.OfficeType, o.OrganizationType) && IsCurrent(o.Start, o.End, today))
            {
                // Solo el rol: sin alcance de la Orden ni Taller propio. Los Talleres que ve salen de sus ciudades asignadas.
                if (!user.HasClaim(InstitutionalClaims.Role, InstitutionalRoles.DelegadoRegional) && !claims.Any(c => c.Type == InstitutionalClaims.Role && c.Value == InstitutionalRoles.DelegadoRegional))
                    claims.Add(new Claim(InstitutionalClaims.Role, InstitutionalRoles.DelegadoRegional));
                continue;
            }
            var role = RoleFor(o.OfficeType, o.OrganizationType);
            if (role is null || !IsCurrent(o.Start, o.End, today)) continue;
            if (!user.HasClaim(InstitutionalClaims.Role, role) && !claims.Any(c => c.Type == InstitutionalClaims.Role && c.Value == role))
                claims.Add(new Claim(InstitutionalClaims.Role, role));
            if (IsOrderRole(role))
            {
                // Cargo de la Orden: ámbito de toda la Orden, sin Taller propio.
                if (!access.HasOrderScope(user) && !claims.Any(c => c.Type == InstitutionalClaims.Scope))
                    claims.Add(new Claim(InstitutionalClaims.Scope, "order"));
                continue;
            }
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
