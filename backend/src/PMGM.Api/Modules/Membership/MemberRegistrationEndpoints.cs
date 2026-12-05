using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap.InitialLoadApply;
using PMGM.Api.Modules.Core;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;
using MembershipEntity = PMGM.Api.Modules.Membership.Entities.Membership;

namespace PMGM.Api.Modules.Membership;

/// <summary>
/// Alta de un hermano vigente por la Secretaría del Taller, con aprobación de Régimen Interior.
/// Crear: quien gestiona el Taller. Resolver: Régimen Interior o Gran Secretaría, nunca quien solicitó.
/// No crea cuentas ni perfiles de acceso.
/// </summary>
public static class MemberRegistrationEndpoints
{
    public static IEndpointRouteBuilder MapMemberRegistrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gestion-logial/altas-hermanos")
            .WithTags("Gestión Logial - Altas de hermanos")
            .RequireAuthorization();
        group.MapPost("/", CreateAsync);
        group.MapGet("/", ListAsync);
        group.MapPost("/{requestId:guid}/decision", DecideAsync);
        return endpoints;
    }

    private static async Task<IResult> CreateAsync(CreateMemberRegistrationRequest request, HttpContext httpContext,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanManageOrganization(httpContext.User, request.OrganizationId)) return Results.Forbid();
        var firstNames = request.FirstNames?.Trim() ?? string.Empty;
        var lastNames = request.LastNames?.Trim() ?? string.Empty;
        if (firstNames.Length is < 1 or > 200) return Bad("Los nombres son obligatorios (hasta 200 caracteres).");
        if (lastNames.Length is < 1 or > 200) return Bad("Los apellidos son obligatorios (hasta 200 caracteres).");
        if (!ChileanRut.TryNormalize(request.Rut, out var rut, out _)) return Bad("El RUT no es válido.");
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (email is not null && (email.Length > 320 || !email.Contains('@') || email.Contains(' '))) return Bad("El correo no es válido.");
        if (!InitialLoadMemberRowPolicy.CanonicalGrades.Contains(request.Grade ?? string.Empty)) return Bad("El grado debe ser apprentice, fellowcraft o master.");
        if (!InitialLoadMemberRowPolicy.AdmissibleMembershipTypes.Contains(request.MembershipType ?? string.Empty)) return Bad("El tipo de membresía admitido es regular.");
        var evidence = request.EvidenceReference?.Trim() ?? string.Empty;
        if (evidence.Length is < 3 or > 500) return Bad("Debe indicar la referencia documental del antecedente.");
        if (request.StartDate > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))) return Bad("La fecha de inicio no puede ser futura.");
        if (!await db.Organizations.AnyAsync(x => x.Id == request.OrganizationId, ct)) return Results.NotFound(new { message = "El Taller no existe." });

        var conflict = await ExistingMemberConflictAsync(db, rut, request.OrganizationId, ct);
        if (conflict is not null) return Results.Conflict(new { message = conflict });
        if (await db.MemberRegistrationRequests.AnyAsync(x => x.OrganizationId == request.OrganizationId && x.Rut == rut && x.Status == MembershipCodes.WithdrawalRequestStatus.Pending, ct))
            return Results.Conflict(new { message = "Ya existe una solicitud de alta pendiente para ese RUT en este Taller." });

        var item = new MemberRegistrationRequest
        {
            OrganizationId = request.OrganizationId, FirstNames = firstNames, LastNames = lastNames, Rut = rut, Email = email,
            Grade = request.Grade!, MembershipType = request.MembershipType!, StartDate = request.StartDate, EvidenceReference = evidence,
            Status = MembershipCodes.WithdrawalRequestStatus.Pending, RequestedBySubject = Subject(httpContext.User)
        };
        db.MemberRegistrationRequests.Add(item);
        audit.Add(httpContext, "membership.registration.requested", nameof(MemberRegistrationRequest), item.Id.ToString(), item.OrganizationId,
            AuditResults.Success, new { item.Grade, item.MembershipType, item.StartDate });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { message = "Ya existe una solicitud de alta pendiente para ese RUT en este Taller." });
        }
        return Results.Created($"/api/gestion-logial/altas-hermanos/{item.Id}", ToDto(item));
    }

    private static async Task<IResult> ListAsync(Guid? organizationId, string? status, HttpContext httpContext, PmgmDbContext db,
        IInstitutionalAccessService access, CancellationToken ct)
    {
        var canReviewOrder = access.CanRunRegimenInteriorReports(httpContext.User) || access.CanManageGrandSecretariat(httpContext.User);
        if (organizationId is null && !canReviewOrder) return Results.Forbid();
        if (organizationId is not null && !canReviewOrder && !access.CanManageOrganization(httpContext.User, organizationId.Value)) return Results.Forbid();
        var query = db.MemberRegistrationRequests.AsNoTracking().AsQueryable();
        if (organizationId is not null) query = query.Where(x => x.OrganizationId == organizationId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Take(250).ToListAsync(ct);
        return Results.Ok(new { total = rows.Count, items = rows.Select(ToDto).ToList() });
    }

    private static async Task<IResult> DecideAsync(Guid requestId, MemberRegistrationDecisionRequest request, HttpContext httpContext,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanRunRegimenInteriorReports(httpContext.User) && !access.CanManageGrandSecretariat(httpContext.User)) return Results.Forbid();
        if (request.Decision is not MembershipCodes.WithdrawalRequestStatus.Approved and not MembershipCodes.WithdrawalRequestStatus.Rejected)
            return Bad("La decisión debe ser approved o rejected.");
        var resolution = request.Resolution?.Trim() ?? string.Empty;
        if (resolution.Length is < 10 or > 2000) return Bad("La resolución debe contener entre 10 y 2000 caracteres.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var item = await db.MemberRegistrationRequests.SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (item is null) return Results.NotFound();
        if (item.Status != MembershipCodes.WithdrawalRequestStatus.Pending) return Results.Conflict(new { message = "Esta solicitud ya fue resuelta." });
        var subject = Subject(httpContext.User);
        if (string.Equals(item.RequestedBySubject, subject, StringComparison.Ordinal))
            return Results.Json(new { message = "Quien presentó la solicitud no puede resolverla." }, statusCode: StatusCodes.Status403Forbidden);

        if (request.Decision == MembershipCodes.WithdrawalRequestStatus.Approved)
        {
            var conflict = await ExistingMemberConflictAsync(db, item.Rut, item.OrganizationId, ct);
            if (conflict is not null) return Results.Conflict(new { message = conflict });
            var person = new Person { FirstNames = item.FirstNames, LastNames = item.LastNames, Rut = item.Rut, Email = item.Email };
            var member = new Member { Person = person, CurrentDegree = item.Grade };
            db.People.Add(person);
            db.Members.Add(member);
            db.Memberships.Add(new MembershipEntity
            {
                Member = member, OrganizationId = item.OrganizationId, MembershipType = item.MembershipType, StartDate = item.StartDate,
                Status = MembershipCodes.MembershipStatus.Active, EvidenceReference = item.EvidenceReference
            });
            db.InstitutionalStatusEvents.Add(new InstitutionalStatusEvent
            {
                Member = member, OrganizationId = item.OrganizationId, EventType = MembershipCodes.InstitutionalStatus.Active,
                EffectiveDate = item.StartDate, Reason = "Alta de hermano vigente aprobada por Régimen Interior",
                EvidenceReference = item.EvidenceReference, Notes = resolution
            });
            item.CreatedMemberId = member.Id;
        }
        item.Status = request.Decision;
        item.Resolution = resolution;
        item.DecidedAtUtc = DateTimeOffset.UtcNow;
        item.DecidedBySubject = subject;
        audit.Add(httpContext, $"membership.registration.{request.Decision}", nameof(MemberRegistrationRequest), item.Id.ToString(), item.OrganizationId,
            AuditResults.Success, new { item.Grade, item.MembershipType, item.CreatedMemberId });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Results.Ok(ToDto(item));
    }

    /// <summary>Un RUT ya registrado nunca se vuelve a dar de alta: mismo Taller → duplicado; otro Taller → traslado.</summary>
    private static async Task<string?> ExistingMemberConflictAsync(PmgmDbContext db, string rut, Guid organizationId, CancellationToken ct)
    {
        var memberIds = await db.Members.AsNoTracking().Where(m => m.Person.Rut == rut).Select(m => m.Id).ToListAsync(ct);
        if (memberIds.Count == 0) return null;
        var active = await db.Memberships.AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId) && x.Status == MembershipCodes.MembershipStatus.Active && x.EndDate == null)
            .Select(x => x.OrganizationId).ToListAsync(ct);
        if (active.Contains(organizationId)) return "El hermano ya pertenece a este Taller (duplicado).";
        if (active.Count > 0) return "El hermano ya pertenece a otro Taller: corresponde un traslado, no un alta.";
        return "El RUT ya está registrado sin pertenencia activa: corresponde una reincorporación resuelta por Régimen Interior.";
    }

    private static IResult Bad(string message) => Results.BadRequest(new { message });

    private static object ToDto(MemberRegistrationRequest x) => new
    {
        x.Id, x.OrganizationId, x.FirstNames, x.LastNames, x.Rut, x.Email, x.Grade, x.MembershipType, x.StartDate,
        x.EvidenceReference, x.Status, x.Resolution, x.CreatedMemberId, x.CreatedAtUtc, x.DecidedAtUtc
    };

    private static string Subject(ClaimsPrincipal user) => user.FindFirst("sub")?.Value ?? "unknown";
}

public sealed record CreateMemberRegistrationRequest(Guid OrganizationId, string FirstNames, string LastNames, string Rut, string? Email,
    string Grade, string MembershipType, DateOnly StartDate, string EvidenceReference);
public sealed record MemberRegistrationDecisionRequest(string Decision, string Resolution);
