using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.LodgeManagement;

namespace PMGM.Api.Modules.RegionalDelegates;

/// <summary>
/// Supervisión de los Talleres a cargo de un Delegado Regional (Sponsor, 30-12-2026: «vela por la buena gestión de sus talleres a cargo»).
/// Solo lectura: resumen, hermanos (sin RUT ni contactos), cargos, asistencia por Tenida (solo cantidades) y docencia. No da acceso a actas,
/// votaciones, tesorería ni a ninguna escritura. Cada consulta queda auditada.
/// </summary>
public static class RegionalDelegateWorkshopEndpoints
{
    public static IEndpointRouteBuilder MapRegionalDelegateWorkshopEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/delegado-regional/talleres/{organizationId:guid}").WithTags("Delegados Regionales").RequireAuthorization();
        group.MapGet("/resumen", SummaryAsync);
        group.MapGet("/hermanos", BrothersAsync);
        group.MapGet("/cargos", OfficesAsync);
        group.MapGet("/asistencia", AttendanceAsync);
        group.MapGet("/docencia", InstructionAsync);
        return endpoints;
    }

    private static IResult Denied(string message) => Results.Json(new { message }, statusCode: StatusCodes.Status403Forbidden);

    /// <summary>Verifica el cargo de Delegado Regional vigente y que el Taller pertenezca a una de sus Delegaciones.</summary>
    private static async Task<(Guid MemberId, IResult? Failure)> AuthorizeAsync(Guid organizationId, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.HasRole(http.User, InstitutionalRoles.DelegadoRegional)) return (Guid.Empty, Denied("Esta consulta es solo para Delegados Regionales."));
        var subject = DynamicTreasuryAccess.Subject(http.User);
        var memberId = await db.Database.SqlQuery<Guid>(
            $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
        if (memberId == Guid.Empty) return (Guid.Empty, Denied("No se encontró su ficha de Hermano."));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var offices = (await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.OfficeType == RegionalDelegateRules.OfficeCode && x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .Select(x => new { x.Id, x.StartDate, x.EndDate }).ToListAsync(ct)).Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).Select(x => x.Id).ToList();
        var delegationIds = await db.RegionalDelegateDelegations.AsNoTracking().Where(x => offices.Contains(x.OfficeAssignmentId)).Select(x => x.DelegationId).Distinct().ToListAsync(ct);
        var keys = (await db.RegionalDelegationCities.AsNoTracking()
            .Where(x => delegationIds.Contains(x.DelegationId) && db.RegionalDelegations.Any(d => d.Id == x.DelegationId && d.Status == "active"))
            .Select(x => x.CityKey).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var city = await db.Organizations.AsNoTracking().Where(x => x.Id == organizationId && x.Type == "workshop" && x.Status == "active").Select(x => x.City).FirstOrDefaultAsync(ct);
        if (city is null || !keys.Contains(RegionalDelegateRules.Key(city))) return (Guid.Empty, Denied("Ese Taller no está a su cargo."));
        return (memberId, null);
    }

    private static async Task AuditAsync(HttpContext http, PmgmDbContext db, Guid memberId, Guid organizationId, string what, CancellationToken ct)
    {
        db.AuditEvents.Add(AuditEventFactory.Create(http, $"delegado_regional.taller.{what}", "RegionalDelegateView", memberId.ToString(), organizationId, AuditResults.Success, new { organizationId }));
        await db.SaveChangesAsync(ct);
    }

    private static async Task<IResult> SummaryAsync(Guid organizationId, PmgmDbContext db, LodgeManagementDbContext lodge, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        var (memberId, failure) = await AuthorizeAsync(organizationId, db, access, http, ct);
        if (failure is not null) return failure;
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var since = today.AddYears(-1);
        var brothers = await db.Memberships.AsNoTracking().Where(m => m.OrganizationId == organizationId && m.Status == "active" && (m.EndDate == null || m.EndDate >= today)).Select(m => m.MemberId).Distinct().CountAsync(ct);
        var held = new[] { LodgeManagementCodes.MeetingStatus.Held, LodgeManagementCodes.MeetingStatus.Closed };
        var meetings = await lodge.LodgeMeetings.AsNoTracking().Where(x => x.OrganizationId == organizationId && x.MeetingDate >= since && x.MeetingDate <= today && held.Contains(x.Status)).Select(x => new { x.Id, x.MeetingDate }).ToListAsync(ct);
        var ids = meetings.Select(x => x.Id).ToList();
        var attendance = await lodge.LodgeAttendanceRecords.AsNoTracking().Where(x => ids.Contains(x.MeetingId) && x.AttendanceType == "member").GroupBy(x => x.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var present = attendance.Where(x => x.Status == LodgeManagementCodes.AttendanceStatus.Present).Sum(x => x.Count);
        var total = attendance.Sum(x => x.Count);
        var instructions = await lodge.LodgeInstructionSessions.AsNoTracking().CountAsync(x => x.OrganizationId == organizationId && x.Status == LodgeManagementCodes.InstructionStatus.Held && x.InstructionDate >= since && x.InstructionDate <= today, ct);
        var lastInstruction = await lodge.LodgeInstructionSessions.AsNoTracking().Where(x => x.OrganizationId == organizationId && x.Status == LodgeManagementCodes.InstructionStatus.Held && x.InstructionDate <= today).MaxAsync(x => (DateOnly?)x.InstructionDate, ct);
        var currentOffices = (await db.OfficeAssignments.AsNoTracking().Where(x => x.OrganizationId == organizationId).Select(x => new { x.OfficeType, x.StartDate, x.EndDate }).ToListAsync(ct))
            .Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).Select(x => x.OfficeType).Distinct().Count();
        await AuditAsync(http, db, memberId, organizationId, "resumen_consultado", ct);
        return Results.Ok(new
        {
            brothers,
            meetingsHeldLast12Months = meetings.Count,
            lastMeeting = meetings.Count == 0 ? (DateOnly?)null : meetings.Max(x => x.MeetingDate),
            attendancePercent = total == 0 ? (int?)null : (int)Math.Round(100.0 * present / total),
            instructionsHeldLast12Months = instructions,
            lastInstruction,
            currentOfficeTypes = currentOffices
        });
    }

    private static async Task<IResult> BrothersAsync(Guid organizationId, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        var (memberId, failure) = await AuthorizeAsync(organizationId, db, access, http, ct);
        if (failure is not null) return failure;
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await db.Memberships.AsNoTracking().Where(m => m.OrganizationId == organizationId && m.Status == "active" && (m.EndDate == null || m.EndDate >= today))
            .Select(m => new { m.MemberId, name = m.Member.Person.FirstNames + " " + m.Member.Person.LastNames, m.Member.CurrentDegree, m.Member.InstitutionalNumber, m.MembershipType, m.StartDate }).ToListAsync(ct);
        await AuditAsync(http, db, memberId, organizationId, "hermanos_consultados", ct);
        return Results.Ok(new { items = rows.GroupBy(x => x.MemberId).Select(g => g.First()).OrderBy(x => x.name, StringComparer.CurrentCultureIgnoreCase).Select(x => new { id = x.MemberId, x.name, degree = x.CurrentDegree, number = x.InstitutionalNumber, type = x.MembershipType, since = x.StartDate }) });
    }

    private static async Task<IResult> OfficesAsync(Guid organizationId, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        var (memberId, failure) = await AuthorizeAsync(organizationId, db, access, http, ct);
        if (failure is not null) return failure;
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await db.OfficeAssignments.AsNoTracking().Where(x => x.OrganizationId == organizationId)
            .Select(x => new { x.OfficeType, x.Period, x.StartDate, x.EndDate, name = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames }).ToListAsync(ct);
        await AuditAsync(http, db, memberId, organizationId, "cargos_consultados", ct);
        return Results.Ok(new { items = rows.OrderByDescending(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).ThenBy(x => x.OfficeType).ThenByDescending(x => x.StartDate)
            .Select(x => new { office = x.OfficeType, x.name, x.Period, x.StartDate, x.EndDate, current = RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today) }) });
    }

    private static async Task<IResult> AttendanceAsync(Guid organizationId, PmgmDbContext db, LodgeManagementDbContext lodge, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        var (memberId, failure) = await AuthorizeAsync(organizationId, db, access, http, ct);
        if (failure is not null) return failure;
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var held = new[] { LodgeManagementCodes.MeetingStatus.Held, LodgeManagementCodes.MeetingStatus.Closed };
        var meetings = await lodge.LodgeMeetings.AsNoTracking().Where(x => x.OrganizationId == organizationId && x.MeetingDate >= today.AddYears(-1) && x.MeetingDate <= today && held.Contains(x.Status))
            .OrderByDescending(x => x.MeetingDate).Select(x => new { x.Id, x.MeetingDate, x.MeetingType, x.Grade, x.Status }).ToListAsync(ct);
        var ids = meetings.Select(x => x.Id).ToList();
        var counts = await lodge.LodgeAttendanceRecords.AsNoTracking().Where(x => ids.Contains(x.MeetingId) && x.AttendanceType == "member")
            .GroupBy(x => new { x.MeetingId, x.Status }).Select(g => new { g.Key.MeetingId, g.Key.Status, Count = g.Count() }).ToListAsync(ct);
        int Count(Guid id, string status) => counts.Where(c => c.MeetingId == id && c.Status == status).Sum(c => c.Count);
        await AuditAsync(http, db, memberId, organizationId, "asistencia_consultada", ct);
        return Results.Ok(new { items = meetings.Select(x => new { date = x.MeetingDate, type = x.MeetingType, grade = x.Grade, present = Count(x.Id, LodgeManagementCodes.AttendanceStatus.Present), excused = Count(x.Id, LodgeManagementCodes.AttendanceStatus.Excused), absent = Count(x.Id, LodgeManagementCodes.AttendanceStatus.Absent) }) });
    }

    private static async Task<IResult> InstructionAsync(Guid organizationId, PmgmDbContext db, LodgeManagementDbContext lodge, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        var (memberId, failure) = await AuthorizeAsync(organizationId, db, access, http, ct);
        if (failure is not null) return failure;
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sessions = await lodge.LodgeInstructionSessions.AsNoTracking().Where(x => x.OrganizationId == organizationId && x.Status != LodgeManagementCodes.InstructionStatus.Cancelled && x.InstructionDate >= today.AddYears(-1))
            .OrderByDescending(x => x.InstructionDate).Select(x => new { x.Id, x.InstructionDate, x.Grade, x.Topic, x.Category, x.ResponsibleOffice, x.Status }).ToListAsync(ct);
        var ids = sessions.Select(x => x.Id).ToList();
        var present = await lodge.LodgeInstructionAttendanceRecords.AsNoTracking().Where(x => ids.Contains(x.InstructionSessionId) && x.Status == LodgeManagementCodes.InstructionAttendanceStatus.Present)
            .GroupBy(x => x.InstructionSessionId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
        await AuditAsync(http, db, memberId, organizationId, "docencia_consultada", ct);
        return Results.Ok(new { items = sessions.Select(x => new { date = x.InstructionDate, x.Grade, x.Topic, x.Category, office = x.ResponsibleOffice, x.Status, present = present.FirstOrDefault(p => p.Id == x.Id)?.Count ?? 0 }) });
    }
}
