using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;

namespace PMGM.Api.Modules.SecretariatOperations;

public static class OrderOfficeEndpoints
{
    private static readonly HashSet<string> SupportTypes = new(StringComparer.OrdinalIgnoreCase)
        { "decreto", "resolucion", "acta", "autorizacion" };

    public static IEndpointRouteBuilder MapOrderOfficeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/orden/cargos").WithTags("Cargos de la Orden").RequireAuthorization();
        group.MapGet("", ListAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPost("/{id:guid}/cerrar", CloseAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var rows = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .OrderByDescending(x => x.StartDate).ThenBy(x => x.OfficeType)
            .Select(x => new { x.Id, x.MemberId, member = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames,
                x.OfficeType, x.Period, x.StartDate, x.EndDate, x.EvidenceReference, x.Reason, x.SupportType,
                x.SupportReference, x.SupportDate, x.SupportAuthority })
            .ToListAsync(ct);
        var options = BootstrapCodes.OrderOffices.Select(x => new { code = x.Code, name = x.Name, category = x.Category, x.IsAdjunct });
        return Results.Ok(new { offices = rows, officeOptions = options });
    }

    private static async Task<IResult> CreateAsync(OrderOfficeRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var validation = await ValidateAsync(request, db, null, ct);
        if (validation.Error is not null) return Results.BadRequest(new { message = validation.Error });
        if (validation.Canonical is null || validation.Organization is null) return Results.BadRequest(new { message = "El catálogo de cargos de la Orden no está disponible." });
        var actorMember = await ActorMemberIdAsync(db, http, ct);
        if (actorMember == request.MemberId) return Results.BadRequest(new { message = "No puede asignarse un cargo a sí mismo." });
        var acceptedCodes = OfficeCodeCatalog.AcceptedCodes(validation.Canonical);
        if (await db.OfficeAssignments.AnyAsync(x => x.OrganizationId == validation.Organization.Id && acceptedCodes.Contains(x.OfficeType) && x.EndDate == null, ct))
            return Results.Conflict(new { message = "Ya existe un cargo vigente con ese código." });
        var office = ToEntity(request, validation.Organization.Id, validation.Canonical);
        db.OfficeAssignments.Add(office);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.cargo.registrado", nameof(OfficeAssignment), office.Id.ToString(), validation.Organization.Id, AuditResults.Success,
            new { office.OfficeType, office.MemberId, office.StartDate, office.EndDate, office.SupportType, office.SupportReference }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(office));
    }

    private static async Task<IResult> UpdateAsync(Guid id, OrderOfficeRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var office = await db.OfficeAssignments.Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == id && x.Organization.Type == BootstrapCodes.GrandLodgeType, ct);
        if (office is null) return Results.NotFound(new { message = "El cargo de la Orden no existe." });
        var validation = await ValidateAsync(request, db, id, ct);
        if (validation.Error is not null) return Results.BadRequest(new { message = validation.Error });
        if (validation.Canonical is null) return Results.BadRequest(new { message = "Cargo inválido." });
        if (await ActorMemberIdAsync(db, http, ct) == request.MemberId) return Results.BadRequest(new { message = "No puede asignarse un cargo a sí mismo." });
        var before = new { office.MemberId, office.OfficeType, office.StartDate, office.EndDate };
        office.MemberId = request.MemberId; office.OfficeType = validation.Canonical; office.Period = Period(request);
        office.StartDate = request.StartDate; office.EndDate = request.EndDate; ApplyEvidence(office, request);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.cargo.editado", nameof(OfficeAssignment), id.ToString(), office.OrganizationId, AuditResults.Success, new { before, after = ToDto(office) }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(office));
    }

    private static async Task<IResult> CloseAsync(Guid id, CloseOrderOfficeRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var office = await db.OfficeAssignments.Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == id && x.Organization.Type == BootstrapCodes.GrandLodgeType, ct);
        if (office is null) return Results.NotFound(new { message = "El cargo de la Orden no existe." });
        office.EndDate = request.EndDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.cargo.cerrado", nameof(OfficeAssignment), id.ToString(), office.OrganizationId, AuditResults.Success, new { office.EndDate, request.Reason }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(office));
    }

    private static async Task<(string? Error, string? Canonical, Organization? Organization)> ValidateAsync(OrderOfficeRequest r, PmgmDbContext db, Guid? id, CancellationToken ct)
    {
        var canonical = OfficeCodeCatalog.Canonicalize(r.OfficeCode ?? string.Empty);
        if (canonical is null || !BootstrapCodes.OrderOffices.Any(x => x.Code == canonical)) return ("Elija un cargo vigente del catálogo de la Orden.", null, null);
        var reasonLength = r.Reason?.Trim().Length ?? 0;
        if (reasonLength < 10 || reasonLength > 500) return ("El motivo debe tener entre 10 y 500 caracteres.", null, null);
        if (!SupportTypes.Contains(r.SupportType ?? "") || string.IsNullOrWhiteSpace(r.SupportReference) || r.SupportReference.Trim().Length > 160 || r.SupportDate is null || string.IsNullOrWhiteSpace(r.SupportAuthority) || r.SupportAuthority.Trim().Length > 200)
            return ("El respaldo es obligatorio: tipo, referencia, fecha y autoridad, además del motivo.", null, null);
        if (r.StartDate is null || (r.EndDate is not null && r.EndDate < r.StartDate)) return ("Indique una fecha de inicio válida.", null, null);
        var org = await db.Organizations.SingleOrDefaultAsync(x => x.Type == BootstrapCodes.GrandLodgeType && x.Status == "active", ct);
        if (org is null) return ("No existe una organización Gran Logia activa.", null, null);
        var memberExists = await db.Members.AnyAsync(x => x.Id == r.MemberId, ct);
        if (!memberExists) return ("El hermano indicado no existe.", null, null);
        var acceptedCodes = OfficeCodeCatalog.AcceptedCodes(canonical);
        var duplicate = await db.OfficeAssignments.AnyAsync(x => x.Id != id && x.OrganizationId == org.Id && acceptedCodes.Contains(x.OfficeType) && x.EndDate == null, ct);
        return duplicate ? ("Ya existe un cargo vigente con ese código.", null, null) : (null, canonical, org);
    }

    private static OfficeAssignment ToEntity(OrderOfficeRequest r, Guid org, string code)
    { var x = new OfficeAssignment { MemberId = r.MemberId, OrganizationId = org, OfficeType = code, Period = Period(r), StartDate = r.StartDate, EndDate = r.EndDate }; ApplyEvidence(x, r); return x; }
    private static void ApplyEvidence(OfficeAssignment x, OrderOfficeRequest r) { x.Reason = r.Reason?.Trim(); x.SupportType = r.SupportType?.Trim().ToLowerInvariant(); x.SupportReference = r.SupportReference?.Trim(); x.SupportDate = r.SupportDate; x.SupportAuthority = r.SupportAuthority?.Trim(); x.EvidenceReference = x.SupportReference; }
    private static string Period(OrderOfficeRequest r) => r.Period?.Trim() ?? "Orden";
    private static object ToDto(OfficeAssignment x) => new { x.Id, x.MemberId, x.OfficeType, x.Period, x.StartDate, x.EndDate, x.Reason, x.SupportType, x.SupportReference, x.SupportDate, x.SupportAuthority };
    private static IResult Forbidden() => Results.Json(new { message = "Solo el Máster, Régimen Interior y la Gran Secretaría pueden registrar cargos de la Orden." }, statusCode: StatusCodes.Status403Forbidden);
    private static async Task<Guid?> ActorMemberIdAsync(PmgmDbContext db, HttpContext http, CancellationToken ct)
    { var subject = http.User.FindFirst("sub")?.Value; if (string.IsNullOrWhiteSpace(subject)) return null; return await db.Database.SqlQuery<Guid?>($"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct); }
}

public sealed record OrderOfficeRequest(Guid MemberId, string OfficeCode, DateOnly? StartDate, DateOnly? EndDate, string? Period, string? Reason, string? SupportType, string? SupportReference, DateOnly? SupportDate, string? SupportAuthority);
public sealed record CloseOrderOfficeRequest(DateOnly? EndDate, string? Reason);
