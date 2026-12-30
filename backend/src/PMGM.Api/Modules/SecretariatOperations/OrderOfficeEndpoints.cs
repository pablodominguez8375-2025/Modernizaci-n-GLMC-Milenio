using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;

namespace PMGM.Api.Modules.SecretariatOperations;

/// <summary>
/// Registro de cargos de la Orden (Gran Logia). Lo operan solo el Máster, Régimen Interior y la Gran Secretaría.
/// Cada cargo exige motivo y respaldo documental, queda auditado y confiere su rol vía OfficeRoleConferral.
/// </summary>
public static class OrderOfficeEndpoints
{
    private static readonly HashSet<string> SupportTypes = new(StringComparer.OrdinalIgnoreCase)
        { "decreto", "resolucion", "acta", "autorizacion" };

    /// <summary>Cargos de la Orden que admiten varios titulares a la vez; el resto tiene un solo titular vigente.</summary>
    public static readonly IReadOnlySet<string> MultiHolderOffices = new HashSet<string>(StringComparer.Ordinal)
        { "delegado_regional" };

    public static IEndpointRouteBuilder MapOrderOfficeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/orden/cargos").WithTags("Cargos de la Orden").RequireAuthorization();
        group.MapGet("", ListAsync);
        group.MapGet("/hermanos", SearchMembersAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPost("/{id:guid}/cerrar", CloseAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanReadOrderOffices(http.User)) return Results.Json(new { message = "Su cargo no puede consultar los cargos de la Orden." }, statusCode: StatusCodes.Status403Forbidden);
        http.Response.Headers.CacheControl = "private, no-store";
        var rows = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .OrderByDescending(x => x.StartDate).ThenBy(x => x.OfficeType)
            .Select(x => new { x.Id, x.MemberId, member = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames,
                x.OfficeType, x.Period, x.StartDate, x.EndDate, x.Reason, x.SupportType,
                x.SupportReference, x.SupportDate, x.SupportAuthority })
            .ToListAsync(ct);
        var options = BootstrapCodes.OrderOffices.Select(x => new { code = x.Code, name = x.Name, category = x.Category, x.IsAdjunct, multiHolder = MultiHolderOffices.Contains(x.Code) });
        return Results.Ok(new { offices = rows, officeOptions = options });
    }

    /// <summary>Busca Hermanos por nombre para elegir al titular. Solo devuelve identificador y nombre (sin RUT ni contacto).</summary>
    private static async Task<IResult> SearchMembersAsync(string? q, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var term = (q ?? string.Empty).Trim();
        if (term.Length < 2) return Results.Ok(new { items = Array.Empty<object>() });
        http.Response.Headers.CacheControl = "private, no-store";
        var pattern = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        var items = await db.Members.AsNoTracking()
            .Where(m => EF.Functions.ILike(m.Person.FirstNames + " " + m.Person.LastNames, pattern))
            .OrderBy(m => m.Person.LastNames).ThenBy(m => m.Person.FirstNames)
            .Take(20)
            .Select(m => new { id = m.Id, name = m.Person.FirstNames + " " + m.Person.LastNames, m.InstitutionalNumber, degree = m.CurrentDegree })
            .ToListAsync(ct);
        return Results.Ok(new { items });
    }

    private static async Task<IResult> CreateAsync(OrderOfficeRequest request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var validation = await ValidateAsync(request, db, null, ct);
        if (validation.Failure is not null) return validation.Failure;
        if (await IsSelfAsync(db, http, request.MemberId, ct)) return SelfAssignment();
        var office = ToEntity(request, validation.Organization!.Id, validation.Canonical!);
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
        if (validation.Failure is not null) return validation.Failure;
        if (await IsSelfAsync(db, http, request.MemberId, ct)) return SelfAssignment();
        var before = new { office.MemberId, office.OfficeType, office.StartDate, office.EndDate };
        office.MemberId = request.MemberId; office.OfficeType = validation.Canonical!; office.Period = Period(request);
        office.StartDate = request.StartDate; office.EndDate = request.EndDate; ApplyEvidence(office, request);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.cargo.editado", nameof(OfficeAssignment), id.ToString(), office.OrganizationId, AuditResults.Success, new { before, after = ToDto(office) }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(office));
    }

    private static async Task<IResult> CloseAsync(Guid id, CloseOrderOfficeRequest? request, PmgmDbContext db, IInstitutionalAccessService access, HttpContext http, CancellationToken ct)
    {
        if (!access.CanEditOrderOffices(http.User)) return Forbidden();
        var office = await db.OfficeAssignments.Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == id && x.Organization.Type == BootstrapCodes.GrandLodgeType, ct);
        if (office is null) return Results.NotFound(new { message = "El cargo de la Orden no existe." });
        var today = DynamicAccessEndpoints.Today();
        if (office.EndDate is DateOnly closed && closed <= today)
            return Results.Conflict(new { message = "El cargo ya está cerrado." });
        var end = request?.EndDate ?? today;
        if (office.StartDate is DateOnly start && end < start)
            return Results.BadRequest(new { message = "La fecha de término no puede ser anterior al inicio del cargo." });
        if (request?.Reason is { } r && r.Trim().Length > 500)
            return Results.BadRequest(new { message = "El motivo del cierre admite hasta 500 caracteres." });
        office.EndDate = end;
        db.AuditEvents.Add(AuditEventFactory.Create(http, "orden.cargo.cerrado", nameof(OfficeAssignment), id.ToString(), office.OrganizationId, AuditResults.Success, new { office.EndDate, Reason = request?.Reason?.Trim() }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(office));
    }

    private sealed record Validation(IResult? Failure, string? Canonical, Organization? Organization);

    private static async Task<Validation> ValidateAsync(OrderOfficeRequest r, PmgmDbContext db, Guid? id, CancellationToken ct)
    {
        static Validation Bad(string message) => new(Results.BadRequest(new { message }), null, null);
        var canonical = OfficeCodeCatalog.Canonicalize(r.OfficeCode ?? string.Empty);
        if (string.IsNullOrWhiteSpace(canonical) || !BootstrapCodes.OrderOffices.Any(x => x.Code == canonical)) return Bad("Elija un cargo vigente del catálogo de la Orden.");
        var reasonLength = r.Reason?.Trim().Length ?? 0;
        if (reasonLength < 10 || reasonLength > 500) return Bad("El motivo debe tener entre 10 y 500 caracteres.");
        if (!SupportTypes.Contains(r.SupportType ?? "") || string.IsNullOrWhiteSpace(r.SupportReference) || r.SupportReference.Trim().Length > 160
            || r.SupportDate is null || string.IsNullOrWhiteSpace(r.SupportAuthority) || r.SupportAuthority.Trim().Length > 200)
            return Bad("El respaldo es obligatorio: tipo, referencia, fecha y autoridad, además del motivo.");
        if (r.StartDate is null || (r.EndDate is not null && r.EndDate < r.StartDate)) return Bad("Indique una fecha de inicio válida; el término no puede ser anterior al inicio.");
        var org = await db.Organizations.Where(x => x.Type == BootstrapCodes.GrandLodgeType && x.Status == "active").OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (org is null) return Bad("No existe una organización Gran Logia activa.");
        if (!await db.Members.AnyAsync(x => x.Id == r.MemberId, ct)) return Bad("El hermano indicado no existe.");
        if (!MultiHolderOffices.Contains(canonical))
        {
            // Titular único: no puede solaparse otro período del mismo cargo (por cualquier alias), vigente o programado.
            var accepted = OfficeCodeCatalog.AcceptedCodes(canonical);
            var start = r.StartDate.Value; var end = r.EndDate ?? DateOnly.MaxValue;
            var overlap = await db.OfficeAssignments.AnyAsync(x => x.Id != id && x.OrganizationId == org.Id && accepted.Contains(x.OfficeType)
                && (x.StartDate == null || x.StartDate <= end) && (x.EndDate == null || x.EndDate >= start), ct);
            if (overlap) return new Validation(Results.Conflict(new { message = "Ya existe un titular de ese cargo en ese período. Ciérrelo antes de registrar otro." }), null, null);
        }
        else if (await db.OfficeAssignments.AnyAsync(x => x.Id != id && x.OrganizationId == org.Id && x.MemberId == r.MemberId
                     && OfficeCodeCatalog.AcceptedCodes(canonical).Contains(x.OfficeType)
                     && (x.StartDate == null || x.StartDate <= (r.EndDate ?? DateOnly.MaxValue)) && (x.EndDate == null || x.EndDate >= r.StartDate.Value), ct))
            return new Validation(Results.Conflict(new { message = "Ese Hermano ya tiene este cargo en ese período." }), null, null);
        return new Validation(null, canonical, org);
    }

    private static OfficeAssignment ToEntity(OrderOfficeRequest r, Guid org, string code)
    { var x = new OfficeAssignment { MemberId = r.MemberId, OrganizationId = org, OfficeType = code, Period = Period(r), StartDate = r.StartDate, EndDate = r.EndDate }; ApplyEvidence(x, r); return x; }
    private static void ApplyEvidence(OfficeAssignment x, OrderOfficeRequest r)
    { x.Reason = r.Reason?.Trim(); x.SupportType = r.SupportType?.Trim().ToLowerInvariant(); x.SupportReference = r.SupportReference?.Trim(); x.SupportDate = r.SupportDate; x.SupportAuthority = r.SupportAuthority?.Trim(); x.EvidenceReference = x.SupportReference; }
    private static string Period(OrderOfficeRequest r) => string.IsNullOrWhiteSpace(r.Period) ? "Orden" : r.Period.Trim();
    private static object ToDto(OfficeAssignment x) => new { x.Id, x.MemberId, x.OfficeType, x.Period, x.StartDate, x.EndDate, x.Reason, x.SupportType, x.SupportReference, x.SupportDate, x.SupportAuthority };
    private static IResult Forbidden() => Results.Json(new { message = "Solo el Máster, Régimen Interior, la Gran Secretaría y la Gran Maestría pueden registrar cargos de la Orden." }, statusCode: StatusCodes.Status403Forbidden);
    private static IResult SelfAssignment() => Results.BadRequest(new { message = "No puede asignarse un cargo a sí mismo." });

    /// <summary>La cuenta que registra no puede ser la del propio Hermano: se compara con el vínculo de identidad vigente del sujeto OIDC.</summary>
    private static async Task<bool> IsSelfAsync(PmgmDbContext db, HttpContext http, Guid memberId, CancellationToken ct)
    {
        var subject = DynamicTreasuryAccess.Subject(http.User);
        if (string.IsNullOrWhiteSpace(subject)) return false;
        var actor = await db.Database.SqlQuery<Guid?>(
            $"SELECT \"MemberId\" AS \"Value\" FROM core.member_identity_links WHERE \"Subject\" = {subject} AND \"RevokedAtUtc\" IS NULL LIMIT 1").FirstOrDefaultAsync(ct);
        return actor == memberId;
    }
}

public sealed record OrderOfficeRequest(Guid MemberId, string OfficeCode, DateOnly? StartDate, DateOnly? EndDate, string? Period, string? Reason, string? SupportType, string? SupportReference, DateOnly? SupportDate, string? SupportAuthority);
public sealed record CloseOrderOfficeRequest(DateOnly? EndDate, string? Reason);
