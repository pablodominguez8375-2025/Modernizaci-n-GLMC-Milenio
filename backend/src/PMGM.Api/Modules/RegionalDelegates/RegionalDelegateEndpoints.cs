using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;

namespace PMGM.Api.Modules.RegionalDelegates;

/// <summary>
/// Delegados Regionales: la Gran Maestría, la Gran Secretaría y Régimen Interior asignan las ciudades a cargo de cada Delegado;
/// el Delegado consulta, solo en lectura, los Talleres vigentes de esas ciudades.
/// </summary>
public static class RegionalDelegateEndpoints
{
    public static IEndpointRouteBuilder MapRegionalDelegateEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/delegados-regionales").WithTags("Delegados Regionales").RequireAuthorization();
        admin.MapGet("", ListAsync);
        admin.MapGet("/ciudades", CitiesAsync);
        admin.MapPut("/{officeAssignmentId:guid}/ciudades", SetCitiesAsync);
        endpoints.MapGet("/api/delegado-regional/talleres", MyWorkshopsAsync).WithTags("Delegados Regionales").RequireAuthorization();
        return endpoints;
    }

    private static IResult Denied(string message) => Results.Json(new { message }, statusCode: StatusCodes.Status403Forbidden);

    /// <summary>Delegados con cargo vigente y sus ciudades. Lo ve quien puede consultar los cargos de la Orden.</summary>
    private static async Task<IResult> ListAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanReadOrderOffices(http.User)) return Denied("Su cargo no puede consultar los Delegados Regionales.");
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var offices = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.OfficeType == RegionalDelegateRules.OfficeCode && x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .OrderBy(x => x.Member.Person.LastNames).ThenBy(x => x.Member.Person.FirstNames)
            .Select(x => new { x.Id, x.MemberId, member = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames, x.StartDate, x.EndDate })
            .ToListAsync(ct);
        var ids = offices.Select(x => x.Id).ToList();
        var cities = await db.RegionalDelegateCities.AsNoTracking().Where(x => ids.Contains(x.OfficeAssignmentId))
            .OrderBy(x => x.City).Select(x => new { x.OfficeAssignmentId, x.City }).ToListAsync(ct);
        var items = offices.Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).Select(x => new
        {
            officeAssignmentId = x.Id, x.MemberId, x.member,
            cities = cities.Where(c => c.OfficeAssignmentId == x.Id).Select(c => c.City).ToArray()
        });
        return Results.Ok(new { items });
    }

    /// <summary>Ciudades registradas en los Talleres vigentes, para elegirlas sin variantes de escritura.</summary>
    private static async Task<IResult> CitiesAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanReadOrderOffices(http.User)) return Denied("Su cargo no puede consultar las ciudades de los Talleres.");
        http.Response.Headers.CacheControl = "private, no-store";
        var rows = await db.Organizations.AsNoTracking()
            .Where(x => x.Type == "workshop" && x.Status == "active" && x.City != null && x.City != "")
            .Select(x => x.City!).ToListAsync(ct);
        var items = rows.GroupBy(RegionalDelegateRules.Key).Where(g => g.Key.Length > 0)
            .Select(g => new { city = g.OrderByDescending(x => x.Length).First().Trim(), workshops = g.Count() })
            .OrderBy(x => x.city, StringComparer.CurrentCultureIgnoreCase);
        return Results.Ok(new { items });
    }

    public sealed record SetCitiesRequest(string[]? Cities);

    private static async Task<IResult> SetCitiesAsync(Guid officeAssignmentId, SetCitiesRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Denied(RegionalDelegateRules.Forbidden);
        var office = await db.OfficeAssignments.AsNoTracking().Where(x => x.Id == officeAssignmentId)
            .Select(x => new { x.Id, x.OfficeType, x.OrganizationId, OrganizationType = x.Organization.Type, x.StartDate, x.EndDate }).FirstOrDefaultAsync(ct);
        if (office is null || office.OfficeType != RegionalDelegateRules.OfficeCode || office.OrganizationType != BootstrapCodes.GrandLodgeType)
            return Results.BadRequest(new { message = RegionalDelegateRules.NotARegionalDelegate });
        if (!RegionalDelegateRules.IsCurrent(office.StartDate, office.EndDate, DateOnly.FromDateTime(DateTime.UtcNow)))
            return Results.BadRequest(new { message = RegionalDelegateRules.OfficeClosed });
        var (wanted, error) = RegionalDelegateRules.Clean(request.Cities);
        if (error is not null) return Results.BadRequest(new { message = error });

        var current = await db.RegionalDelegateCities.Where(x => x.OfficeAssignmentId == officeAssignmentId).ToListAsync(ct);
        var keep = wanted.Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        var removed = current.Where(x => !keep.Contains(x.CityKey)).ToList();
        var added = wanted.Where(w => current.All(c => c.CityKey != w.Key)).ToList();
        db.RegionalDelegateCities.RemoveRange(removed);
        var subject = DynamicTreasuryAccess.Subject(http.User);
        foreach (var (city, key) in added)
            db.RegionalDelegateCities.Add(new RegionalDelegateCity { OfficeAssignmentId = officeAssignmentId, City = city, CityKey = key, AssignedBySubject = subject });
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.delegado_regional.ciudades", nameof(RegionalDelegateCity), officeAssignmentId.ToString(), office.OrganizationId, AuditResults.Success,
            new { added = added.Select(x => x.City).ToArray(), removed = removed.Select(x => x.City).ToArray() }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { cities = wanted.Select(x => x.City).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray() });
    }

    /// <summary>Talleres vigentes de las ciudades a cargo del Delegado que consulta. Solo lectura y sin datos personales de los Hermanos.</summary>
    private static async Task<IResult> MyWorkshopsAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.HasRole(http.User, InstitutionalRoles.DelegadoRegional)) return Denied("Esta consulta es solo para Delegados Regionales.");
        http.Response.Headers.CacheControl = "private, no-store";
        var subject = DynamicTreasuryAccess.Subject(http.User);
        var memberId = await db.Database.SqlQuery<Guid>(
            $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
        if (memberId == Guid.Empty) return Results.Ok(new { cities = Array.Empty<string>(), workshops = Array.Empty<object>() });
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var offices = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.OfficeType == RegionalDelegateRules.OfficeCode && x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .Select(x => new { x.Id, x.StartDate, x.EndDate }).ToListAsync(ct);
        var officeIds = offices.Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).Select(x => x.Id).ToList();
        var cities = await db.RegionalDelegateCities.AsNoTracking().Where(x => officeIds.Contains(x.OfficeAssignmentId)).Select(x => new { x.City, x.CityKey }).ToListAsync(ct);
        var keys = cities.Select(x => x.CityKey).Distinct().ToHashSet(StringComparer.Ordinal);
        var workshops = (await db.Organizations.AsNoTracking()
            .Where(x => x.Type == "workshop" && x.Status == "active" && x.City != null)
            .Select(x => new { x.Id, x.Number, x.Name, x.OrienteCode, x.City, x.EstablishedOn }).ToListAsync(ct))
            .Where(x => keys.Contains(RegionalDelegateRules.Key(x.City))).ToList();
        var ids = workshops.Select(x => x.Id).ToList();
        var offices2 = await db.OfficeAssignments.AsNoTracking().Where(x => ids.Contains(x.OrganizationId))
            .Select(x => new { x.OrganizationId, x.OfficeType, x.StartDate, x.EndDate, name = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames }).ToListAsync(ct);
        var current = offices2.Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).ToList();
        var members = await db.Memberships.AsNoTracking().Where(m => ids.Contains(m.OrganizationId) && m.Status == "active" && (m.EndDate == null || m.EndDate >= today))
            .GroupBy(m => m.OrganizationId).Select(g => new { Id = g.Key, Count = g.Select(m => m.MemberId).Distinct().Count() }).ToListAsync(ct);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "delegado_regional.talleres.consultado", "RegionalDelegateView", memberId.ToString(), null, AuditResults.Success, new { workshops = workshops.Count }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new
        {
            cities = cities.Select(x => x.City).Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            workshops = workshops.OrderBy(x => x.City).ThenBy(x => x.Name).Select(x => new
            {
                x.Id, x.Number, x.Name, x.OrienteCode, x.City, x.EstablishedOn,
                brothers = members.FirstOrDefault(m => m.Id == x.Id)?.Count ?? 0,
                officers = current.Where(o => o.OrganizationId == x.Id).OrderBy(o => o.OfficeType).Select(o => new { office = o.OfficeType, o.name })
            })
        });
    }
}
