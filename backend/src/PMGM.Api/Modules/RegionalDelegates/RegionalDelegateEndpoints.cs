using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;

namespace PMGM.Api.Modules.RegionalDelegates;

/// <summary>
/// Delegaciones y Delegados Regionales. La Gran Maestría, la Gran Secretaría y Régimen Interior crean Delegaciones (nombre y ciudades) y
/// se las asignan a cada Delegado; el Delegado consulta, solo en lectura, los Talleres vigentes de las ciudades de sus Delegaciones.
/// </summary>
public static class RegionalDelegateEndpoints
{
    public static IEndpointRouteBuilder MapRegionalDelegateEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var delegations = endpoints.MapGroup("/api/delegaciones").WithTags("Delegaciones").RequireAuthorization();
        delegations.MapGet("", ListDelegationsAsync);
        delegations.MapGet("/ciudades", CitiesAsync);
        delegations.MapPost("", CreateAsync);
        delegations.MapPut("/{id:guid}", UpdateAsync);
        delegations.MapPost("/{id:guid}/baja", RetireAsync);
        var admin = endpoints.MapGroup("/api/delegados-regionales").WithTags("Delegados Regionales").RequireAuthorization();
        admin.MapGet("", ListDelegatesAsync);
        admin.MapPut("/{officeAssignmentId:guid}/delegaciones", SetDelegationsAsync);
        endpoints.MapGet("/api/delegado-regional/talleres", MyWorkshopsAsync).WithTags("Delegados Regionales").RequireAuthorization();
        return endpoints;
    }

    public sealed record DelegationRequest(string? Name, string[]? Cities);
    public sealed record SetDelegationsRequest(Guid[]? DelegationIds);

    private static IResult Denied(string message) => Results.Json(new { message }, statusCode: StatusCodes.Status403Forbidden);
    private static IResult Bad(string message) => Results.BadRequest(new { message });

    private static async Task<IResult> ListDelegationsAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanReadOrderOffices(http.User)) return Denied("Su cargo no puede consultar las Delegaciones.");
        http.Response.Headers.CacheControl = "private, no-store";
        var rows = await db.RegionalDelegations.AsNoTracking().Where(x => x.Status == "active").OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToListAsync(ct);
        var cities = await db.RegionalDelegationCities.AsNoTracking().OrderBy(x => x.City).Select(x => new { x.DelegationId, x.City }).ToListAsync(ct);
        return Results.Ok(new { items = rows.Select(x => new { x.Id, x.Name, cities = cities.Where(c => c.DelegationId == x.Id).Select(c => c.City).ToArray() }) });
    }

    /// <summary>Ciudades registradas en los Talleres vigentes, con la Delegación a la que ya pertenecen (si alguna).</summary>
    private static async Task<IResult> CitiesAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanReadOrderOffices(http.User)) return Denied("Su cargo no puede consultar las ciudades de los Talleres.");
        http.Response.Headers.CacheControl = "private, no-store";
        var rows = await db.Organizations.AsNoTracking().Where(x => x.Type == "workshop" && x.Status == "active" && x.City != null && x.City != "").Select(x => x.City!).ToListAsync(ct);
        var owners = await db.RegionalDelegationCities.AsNoTracking().Join(db.RegionalDelegations, c => c.DelegationId, d => d.Id, (c, d) => new { c.CityKey, d.Name }).ToListAsync(ct);
        var items = rows.GroupBy(RegionalDelegateRules.Key).Where(g => g.Key.Length > 0)
            .Select(g => new { city = g.OrderByDescending(x => x.Length).First().Trim(), workshops = g.Count(), delegation = owners.FirstOrDefault(o => o.CityKey == g.Key)?.Name })
            .OrderBy(x => x.city, StringComparer.CurrentCultureIgnoreCase);
        return Results.Ok(new { items });
    }

    private static async Task<(RegionalDelegation? Delegation, IResult? Failure)> SaveAsync(Guid? id, DelegationRequest request, PmgmDbContext db, HttpContext http, CancellationToken ct)
    {
        var (name, nameError) = RegionalDelegateRules.CleanName(request.Name);
        if (nameError is not null) return (null, Bad(nameError));
        var (cities, citiesError) = RegionalDelegateRules.Clean(request.Cities);
        if (citiesError is not null) return (null, Bad(citiesError));
        var key = RegionalDelegateRules.Key(name);
        if (await db.RegionalDelegations.AnyAsync(x => x.NameKey == key && x.Id != id, ct)) return (null, Bad(RegionalDelegateRules.NameTaken));
        var keys = cities.Select(x => x.Key).ToList();
        var taken = await db.RegionalDelegationCities.AsNoTracking().Where(x => keys.Contains(x.CityKey) && x.DelegationId != id).Select(x => x.City).ToListAsync(ct);
        if (taken.Count > 0) return (null, Bad(RegionalDelegateRules.CityTaken + string.Join(", ", taken) + "."));
        RegionalDelegation delegation;
        if (id is null)
        {
            delegation = new RegionalDelegation { Name = name, NameKey = key, UpdatedBySubject = DynamicTreasuryAccess.Subject(http.User) };
            db.RegionalDelegations.Add(delegation);
        }
        else
        {
            delegation = (await db.RegionalDelegations.FirstOrDefaultAsync(x => x.Id == id && x.Status == "active", ct))!;
            delegation.Name = name; delegation.NameKey = key; delegation.UpdatedBySubject = DynamicTreasuryAccess.Subject(http.User);
            db.RegionalDelegationCities.RemoveRange(await db.RegionalDelegationCities.Where(x => x.DelegationId == delegation.Id).ToListAsync(ct));
        }
        foreach (var (city, ck) in cities) db.RegionalDelegationCities.Add(new RegionalDelegationCity { DelegationId = delegation.Id, City = city, CityKey = ck });
        return (delegation, null);
    }

    private static async Task<IResult> CreateAsync(DelegationRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Denied(RegionalDelegateRules.Forbidden);
        var (delegation, failure) = await SaveAsync(null, request, db, http, ct);
        if (failure is not null) return failure;
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.delegacion.creada", nameof(RegionalDelegation), delegation!.Id.ToString(), null, AuditResults.Success, new { delegation.Name, cities = request.Cities }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { delegation.Id, delegation.Name });
    }

    private static async Task<IResult> UpdateAsync(Guid id, DelegationRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Denied(RegionalDelegateRules.Forbidden);
        if (!await db.RegionalDelegations.AnyAsync(x => x.Id == id && x.Status == "active", ct)) return Results.NotFound(new { message = RegionalDelegateRules.NotFound });
        var (delegation, failure) = await SaveAsync(id, request, db, http, ct);
        if (failure is not null) return failure;
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.delegacion.editada", nameof(RegionalDelegation), id.ToString(), null, AuditResults.Success, new { delegation!.Name, cities = request.Cities }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { delegation.Id, delegation.Name });
    }

    /// <summary>Da de baja la Delegación: libera sus ciudades y la quita de los Delegados. La historia queda en la auditoría.</summary>
    private static async Task<IResult> RetireAsync(Guid id, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Denied(RegionalDelegateRules.Forbidden);
        var delegation = await db.RegionalDelegations.FirstOrDefaultAsync(x => x.Id == id && x.Status == "active", ct);
        if (delegation is null) return Results.NotFound(new { message = RegionalDelegateRules.NotFound });
        delegation.Status = "retired"; delegation.UpdatedBySubject = DynamicTreasuryAccess.Subject(http.User);
        db.RegionalDelegationCities.RemoveRange(await db.RegionalDelegationCities.Where(x => x.DelegationId == id).ToListAsync(ct));
        db.RegionalDelegateDelegations.RemoveRange(await db.RegionalDelegateDelegations.Where(x => x.DelegationId == id).ToListAsync(ct));
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.delegacion.baja", nameof(RegionalDelegation), id.ToString(), null, AuditResults.Success, new { delegation.Name }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { delegation.Id });
    }

    /// <summary>Delegados con cargo vigente y las Delegaciones que tienen asignadas.</summary>
    private static async Task<IResult> ListDelegatesAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanReadOrderOffices(http.User)) return Denied("Su cargo no puede consultar los Delegados Regionales.");
        http.Response.Headers.CacheControl = "private, no-store";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var offices = (await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.OfficeType == RegionalDelegateRules.OfficeCode && x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .OrderBy(x => x.Member.Person.LastNames).ThenBy(x => x.Member.Person.FirstNames)
            .Select(x => new { x.Id, x.MemberId, member = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames, x.StartDate, x.EndDate }).ToListAsync(ct))
            .Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).ToList();
        var ids = offices.Select(x => x.Id).ToList();
        var links = await db.RegionalDelegateDelegations.AsNoTracking().Where(x => ids.Contains(x.OfficeAssignmentId)).Select(x => new { x.OfficeAssignmentId, x.DelegationId }).ToListAsync(ct);
        return Results.Ok(new { items = offices.Select(x => new { officeAssignmentId = x.Id, x.MemberId, x.member, delegationIds = links.Where(l => l.OfficeAssignmentId == x.Id).Select(l => l.DelegationId).ToArray() }) });
    }

    private static async Task<IResult> SetDelegationsAsync(Guid officeAssignmentId, SetDelegationsRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Denied(RegionalDelegateRules.Forbidden);
        var office = await db.OfficeAssignments.AsNoTracking().Where(x => x.Id == officeAssignmentId)
            .Select(x => new { x.OfficeType, x.OrganizationId, OrganizationType = x.Organization.Type, x.StartDate, x.EndDate }).FirstOrDefaultAsync(ct);
        if (office is null || office.OfficeType != RegionalDelegateRules.OfficeCode || office.OrganizationType != BootstrapCodes.GrandLodgeType) return Bad(RegionalDelegateRules.NotARegionalDelegate);
        if (!RegionalDelegateRules.IsCurrent(office.StartDate, office.EndDate, DateOnly.FromDateTime(DateTime.UtcNow))) return Bad(RegionalDelegateRules.OfficeClosed);
        var wanted = (request.DelegationIds ?? []).Distinct().ToList();
        if (await db.RegionalDelegations.CountAsync(x => wanted.Contains(x.Id) && x.Status == "active", ct) != wanted.Count) return Bad(RegionalDelegateRules.UnknownDelegation);
        var current = await db.RegionalDelegateDelegations.Where(x => x.OfficeAssignmentId == officeAssignmentId).ToListAsync(ct);
        db.RegionalDelegateDelegations.RemoveRange(current.Where(x => !wanted.Contains(x.DelegationId)));
        var subject = DynamicTreasuryAccess.Subject(http.User);
        foreach (var d in wanted.Where(w => current.All(c => c.DelegationId != w)))
            db.RegionalDelegateDelegations.Add(new RegionalDelegateDelegation { OfficeAssignmentId = officeAssignmentId, DelegationId = d, AssignedBySubject = subject });
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.delegado_regional.delegaciones", nameof(RegionalDelegateDelegation), officeAssignmentId.ToString(), office.OrganizationId, AuditResults.Success, new { delegationIds = wanted }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { delegationIds = wanted });
    }

    /// <summary>Talleres vigentes de las ciudades de las Delegaciones del Delegado que consulta. Solo lectura y sin datos personales de los Hermanos.</summary>
    private static async Task<IResult> MyWorkshopsAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.HasRole(http.User, InstitutionalRoles.DelegadoRegional)) return Denied("Esta consulta es solo para Delegados Regionales.");
        http.Response.Headers.CacheControl = "private, no-store";
        var subject = DynamicTreasuryAccess.Subject(http.User);
        var memberId = await db.Database.SqlQuery<Guid>(
            $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
        var empty = Results.Ok(new { delegations = Array.Empty<string>(), cities = Array.Empty<string>(), workshops = Array.Empty<object>() });
        if (memberId == Guid.Empty) return empty;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var offices = (await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.OfficeType == RegionalDelegateRules.OfficeCode && x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .Select(x => new { x.Id, x.StartDate, x.EndDate }).ToListAsync(ct)).Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).Select(x => x.Id).ToList();
        var delegationIds = await db.RegionalDelegateDelegations.AsNoTracking().Where(x => offices.Contains(x.OfficeAssignmentId)).Select(x => x.DelegationId).Distinct().ToListAsync(ct);
        var delegationNames = await db.RegionalDelegations.AsNoTracking().Where(x => delegationIds.Contains(x.Id) && x.Status == "active").Select(x => x.Name).OrderBy(x => x).ToListAsync(ct);
        var cities = await db.RegionalDelegationCities.AsNoTracking().Where(x => delegationIds.Contains(x.DelegationId) && db.RegionalDelegations.Any(d => d.Id == x.DelegationId && d.Status == "active")).Select(x => new { x.City, x.CityKey }).ToListAsync(ct);
        var keys = cities.Select(x => x.CityKey).ToHashSet(StringComparer.Ordinal);
        var workshops = (await db.Organizations.AsNoTracking().Where(x => x.Type == "workshop" && x.Status == "active" && x.City != null)
            .Select(x => new { x.Id, x.Number, x.Name, x.OrienteCode, x.City, x.EstablishedOn }).ToListAsync(ct))
            .Where(x => keys.Contains(RegionalDelegateRules.Key(x.City))).ToList();
        var ids = workshops.Select(x => x.Id).ToList();
        var officers = (await db.OfficeAssignments.AsNoTracking().Where(x => ids.Contains(x.OrganizationId))
            .Select(x => new { x.OrganizationId, x.OfficeType, x.StartDate, x.EndDate, name = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames }).ToListAsync(ct))
            .Where(x => RegionalDelegateRules.IsCurrent(x.StartDate, x.EndDate, today)).ToList();
        var members = await db.Memberships.AsNoTracking().Where(m => ids.Contains(m.OrganizationId) && m.Status == "active" && (m.EndDate == null || m.EndDate >= today))
            .GroupBy(m => m.OrganizationId).Select(g => new { Id = g.Key, Count = g.Select(m => m.MemberId).Distinct().Count() }).ToListAsync(ct);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "delegado_regional.talleres.consultado", "RegionalDelegateView", memberId.ToString(), null, AuditResults.Success, new { workshops = workshops.Count }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new
        {
            delegations = delegationNames,
            cities = cities.Select(x => x.City).Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            workshops = workshops.OrderBy(x => x.City).ThenBy(x => x.Name).Select(x => new
            {
                x.Id, x.Number, x.Name, x.OrienteCode, x.City, x.EstablishedOn,
                brothers = members.FirstOrDefault(m => m.Id == x.Id)?.Count ?? 0,
                officers = officers.Where(o => o.OrganizationId == x.Id).OrderBy(o => o.OfficeType).Select(o => new { office = o.OfficeType, o.name })
            })
        });
    }
}
