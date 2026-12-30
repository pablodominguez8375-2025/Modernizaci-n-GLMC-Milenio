using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core;

namespace PMGM.Api.Modules.Membership;

public static class MembershipEndpoints
{
    public static IEndpointRouteBuilder MapMembershipEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/members")
            .WithTags("Membership")
            .RequireAuthorization();

        group.MapGet("", GetMembersAsync);
        group.MapGet("/{id:guid}/profile", GetMemberProfileAsync);
        group.MapGet("/{id:guid}/history", GetMemberHistoryAsync);
        group.MapPost("/{id:guid}/rut/reveal", RevealMemberRutAsync);
        return endpoints;
    }

    public static readonly string[] RutRevealReasons =
        ["identity_verification", "authorized_procedure", "support_with_consent"];
    private const int RutRevealSeconds = 15;

    /// <summary>
    /// «Ver completo» del RUT de un tercero (#609): solo para quien ya puede leer los datos de contacto
    /// del hermano, con motivo de catálogo. La auditoría se guarda ANTES de responder: si falla, no se revela.
    /// </summary>
    private static async Task<IResult> RevealMemberRutAsync(
        Guid id,
        RevealMemberRutRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store, private";
        if (await HasSupportMembershipAsync(db, id, cancellationToken)) return Results.NotFound();
        var reason = request?.Reason?.Trim();
        if (reason is null || !RutRevealReasons.Contains(reason))
            return Results.BadRequest(new { message = "Seleccione un motivo válido para ver el RUT completo." });

        var member = await db.Members.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.Id, x.Person.Rut }).SingleOrDefaultAsync(cancellationToken);
        if (member is null) return Results.NotFound();

        var memberOrganizationIds = await db.Memberships.AsNoTracking()
            .Where(x => x.MemberId == id).Select(x => x.OrganizationId).Distinct().ToListAsync(cancellationToken);
        var hasOrderAccess = HasOrderHistoryAccess(access, httpContext.User);
        var allowedOrganizationIds = hasOrderAccess
            ? memberOrganizationIds
            : memberOrganizationIds.Where(x => access.CanReadOrganization(httpContext.User, x)).ToList();
        var allowed = (hasOrderAccess || allowedOrganizationIds.Count > 0) &&
            MemberProfilePrivacy.CanRevealRut(access, httpContext.User, allowedOrganizationIds);
        var organizationId = allowedOrganizationIds.Count == 1 ? allowedOrganizationIds[0] : (Guid?)null;
        if (!allowed)
        {
            audit.Add(httpContext, "member.rut.reveal_denied", "Member", id.ToString(), organizationId,
                AuditResults.Rejected, new { reason });
            try { await db.SaveChangesAsync(cancellationToken); } catch (DbUpdateException) { db.ChangeTracker.Clear(); }
            return Results.Json(new { message = "Su cargo no puede ver el RUT completo de este hermano. Lo ven la Gran Secretaría, la Gran Maestría, Régimen Interior, la Gran Tesorería y la Gran Hospitalaria, y en el Taller la Tesorería, la Secretaría, el Venerable y la Hospitalaria." }, statusCode: StatusCodes.Status403Forbidden);
        }

        if (!ChileanRut.TryNormalize(member.Rut, out _, out var formatted))
            return Results.Conflict(new { message = "La ficha no tiene un RUT chileno válido para mostrar." });

        audit.Add(httpContext, "member.rut.revealed", "Member", id.ToString(), organizationId,
            AuditResults.Success, new { reason });
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return Results.Problem("No fue posible registrar la auditoría; el RUT no se muestra.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        return Results.Ok(new { rut = formatted, expiresInSeconds = RutRevealSeconds });
    }

    private static async Task<IResult> GetMembersAsync(
        Guid organizationId,
        string? query,
        string? status,
        int? limit,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (organizationId == Guid.Empty)
        {
            return Results.BadRequest(new { message = "Debe indicar el Taller u organización." });
        }

        var organization = await db.Organizations
            .AsNoTracking()
            .Where(x => x.Id == organizationId)
            .Select(x => new { x.Id, x.Name, x.Number, x.Type })
            .SingleOrDefaultAsync(cancellationToken);

        if (organization is null || SupportWorkshopPolicy.IsSupportOrganization(organization.Type))
        {
            // Soporte sintético nunca se consulta mediante el padrón institucional.
            return Results.NotFound();
        }

        if (!access.CanReadOrganization(httpContext.User, organizationId))
        {
            return Results.Forbid();
        }

        if (!string.IsNullOrWhiteSpace(status) &&
            status is not MembershipCodes.MembershipStatus.Active and
            not MembershipCodes.MembershipStatus.Transferred and
            not MembershipCodes.MembershipStatus.Closed)
        {
            return Results.BadRequest(new { message = "Estado de membresía no válido." });
        }

        var take = Math.Clamp(limit ?? 100, 1, 250);
        var normalizedQuery = query?.Trim();

        // Mantener la consulta completamente traducible a SQL. El patrón anterior
        // GroupBy(...).First() impedía a EF Core navegar luego hacia Member.Person.
        var latestMemberships = db.Memberships
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId &&
                        // Aunque alguien vincule por error un miembro ficticio
                        // al Taller real, no entra al Cuadro ni a los conteos.
                        !db.Memberships.Any(support =>
                            support.MemberId == x.MemberId &&
                            EF.Functions.ILike(support.Organization.Type, SupportWorkshopPolicy.OrganizationType)) &&
                        !db.Memberships.Any(other =>
                            other.OrganizationId == organizationId &&
                            other.MemberId == x.MemberId &&
                            ((other.StartDate ?? DateOnly.MinValue) > (x.StartDate ?? DateOnly.MinValue) ||
                             (other.StartDate == x.StartDate && other.CreatedAtUtc > x.CreatedAtUtc))));

        if (!string.IsNullOrWhiteSpace(status))
        {
            latestMemberships = latestMemberships.Where(x => x.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(normalizedQuery))
        {
            var pattern = $"%{normalizedQuery}%";
            latestMemberships = latestMemberships.Where(x =>
                EF.Functions.ILike(x.Member.Person.FirstNames, pattern) ||
                EF.Functions.ILike(x.Member.Person.LastNames, pattern) ||
                EF.Functions.ILike(x.Member.Person.FirstNames + " " + x.Member.Person.LastNames, pattern) ||
                (x.Member.InstitutionalNumber != null && EF.Functions.ILike(x.Member.InstitutionalNumber, pattern)));
        }

        var total = await latestMemberships.CountAsync(cancellationToken);
        var items = await latestMemberships
            .OrderBy(x => x.Member.Person.LastNames)
            .ThenBy(x => x.Member.Person.FirstNames)
            .Take(take)
            .Select(x => new
            {
                x.MemberId,
                DisplayName = x.Member.Person.FirstNames + " " + x.Member.Person.LastNames,
                x.Member.InstitutionalNumber,
                HasPhoto = db.MemberPhotos.Any(photo => photo.MemberId == x.MemberId && photo.VisibleToMembers),
                MembershipStatus = x.Status,
                x.MembershipType,
                x.StartDate,
                x.EndDate,
                CurrentDegree = db.DegreeEvents
                    .Where(degree => degree.MemberId == x.MemberId)
                    .OrderByDescending(degree => degree.EffectiveDate)
                    .ThenByDescending(degree => degree.RecordedAtUtc)
                    .Select(degree => degree.Degree)
                    .FirstOrDefault()
                    // La carga inicial guarda el grado en la ficha sin eventos de grado (no trae fechas):
                    // sin eventos, se muestra el grado cargado.
                    ?? x.Member.CurrentDegree,
                InstitutionalStatus = db.InstitutionalStatusEvents
                    .Where(statusEvent => statusEvent.MemberId == x.MemberId)
                    .OrderByDescending(statusEvent => statusEvent.EffectiveDate)
                    .ThenByDescending(statusEvent => statusEvent.RecordedAtUtc)
                    .Select(statusEvent => statusEvent.EventType)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return Results.Ok(new
        {
            organization,
            total,
            returned = items.Count,
            items
        });
    }

    /// <summary>
    /// El soporte sintético tendrá un circuito dedicado en fases posteriores.
    /// Un miembro mixto support/workshop se bloquea por precaución, antes
    /// de revelar nombres, RUT, ficha o historia institucional.
    /// </summary>
    private static Task<bool> HasSupportMembershipAsync(
        PmgmDbContext db, Guid memberId, CancellationToken ct)
        => db.Memberships.AsNoTracking().AnyAsync(m =>
            m.MemberId == memberId &&
            EF.Functions.ILike(m.Organization.Type, SupportWorkshopPolicy.OrganizationType), ct);

    private static async Task<IResult> GetMemberProfileAsync(
        Guid id,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (await HasSupportMembershipAsync(db, id, cancellationToken))
            return Results.NotFound();

        var member = await db.Members
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.PersonId,
                x.CurrentDegree,
                x.InstitutionalNumber,
                x.Person.Rut,
                x.Person.FirstNames,
                x.Person.LastNames,
                x.CreatedAtUtc
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (member is null)
        {
            return Results.NotFound();
        }

        var memberOrganizationIds = await db.Memberships
            .AsNoTracking()
            .Where(x => x.MemberId == id)
            .Select(x => x.OrganizationId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var hasOrderHistoryAccess = HasOrderHistoryAccess(access, httpContext.User);
        var allowedOrganizationIds = hasOrderHistoryAccess
            ? memberOrganizationIds
            : memberOrganizationIds
                .Where(x => access.CanReadOrganization(httpContext.User, x))
                .ToList();

        if (!hasOrderHistoryAccess && allowedOrganizationIds.Count == 0)
        {
            return Results.Forbid();
        }

        var canReadContact = MemberProfilePrivacy.CanReadContact(access, httpContext.User, allowedOrganizationIds);
        var emailOnly = !canReadContact && MemberProfilePrivacy.CanReadEmailOnly(access, httpContext.User);
        object? contact = null;
        if (canReadContact)
        {
            contact = await db.People
                .AsNoTracking()
                .Where(x => x.Id == member.PersonId)
                .Select(x => new { x.Email, x.Phone, x.Address })
                .SingleAsync(cancellationToken);
        }
        else if (emailOnly)
        {
            contact = await db.People
                .AsNoTracking()
                .Where(x => x.Id == member.PersonId)
                .Select(x => new { x.Email, Phone = (string?)null, Address = (string?)null })
                .SingleAsync(cancellationToken);
        }

        var memberships = await db.Memberships
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess || allowedOrganizationIds.Contains(x.OrganizationId)))
            .OrderByDescending(x => x.StartDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new
            {
                x.Id,
                x.OrganizationId,
                Organization = x.Organization.Name,
                OrganizationNumber = x.Organization.Number,
                OrganizationType = x.Organization.Type,
                x.MembershipType,
                x.StartDate,
                x.EndDate,
                x.Status,
                x.EndReason,
                x.EvidenceReference
            })
            .ToListAsync(cancellationToken);

        var degreeEvents = await db.DegreeEvents
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess || allowedOrganizationIds.Contains(x.OrganizationId)))
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new
            {
                x.Id,
                x.Degree,
                x.EventType,
                x.EffectiveDate,
                x.OrganizationId,
                Organization = x.Organization.Name,
                x.EvidenceReference
            })
            .ToListAsync(cancellationToken);

        var offices = await db.OfficeAssignments
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess || allowedOrganizationIds.Contains(x.OrganizationId)))
            .OrderByDescending(x => x.StartDate)
            .Select(x => new
            {
                x.Id,
                x.OfficeType,
                x.Period,
                x.OrganizationId,
                Organization = x.Organization.Name,
                x.StartDate,
                x.EndDate,
                x.EvidenceReference
            })
            .ToListAsync(cancellationToken);

        var statusEvents = await db.InstitutionalStatusEvents
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess ||
                         x.OrganizationId == null ||
                         allowedOrganizationIds.Contains(x.OrganizationId.Value)))
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Take(30)
            .Select(x => new
            {
                x.Id,
                x.EventType,
                x.EffectiveDate,
                x.RecordedAtUtc,
                x.Reason,
                x.OrganizationId,
                Organization = x.Organization == null ? null : x.Organization.Name,
                x.EvidenceReference,
                x.Notes
            })
            .ToListAsync(cancellationToken);

        var transfers = await db.MemberTransfers
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess ||
                         allowedOrganizationIds.Contains(x.SourceOrganizationId) ||
                         allowedOrganizationIds.Contains(x.TargetOrganizationId)))
            .OrderByDescending(x => x.RequestedDate)
            .Take(20)
            .Select(x => new
            {
                x.Id,
                x.SourceOrganizationId,
                SourceOrganization = x.SourceOrganization.Name,
                x.TargetOrganizationId,
                TargetOrganization = x.TargetOrganization.Name,
                x.RequestedDate,
                x.ProposedEffectiveDate,
                x.ApprovedEffectiveDate,
                x.Status,
                x.Reason,
                x.Resolution,
                x.EvidenceReference,
                x.ExecutedAtUtc
            })
            .ToListAsync(cancellationToken);

        var currentMembership = memberships
            .FirstOrDefault(x => x.Status == MembershipCodes.MembershipStatus.Active && x.EndDate == null)
            ?? memberships.FirstOrDefault();
        // Sin eventos de grado (carga inicial), se usa el grado cargado en la ficha.
        var latestDegreeEvent = degreeEvents.FirstOrDefault();
        object? currentDegree = latestDegreeEvent is not null ? latestDegreeEvent
            : member.CurrentDegree is null ? null : new { Degree = member.CurrentDegree };
        var currentStatus = statusEvents.FirstOrDefault();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentOffices = offices
            .Where(x => (x.StartDate == null || x.StartDate <= today) && (x.EndDate == null || x.EndDate >= today))
            .ToList();

        object? regularity = null;
        if (access.CanReadInstitutionalRegularity(httpContext.User))
        {
            var financial = await db.FinancialRegularitySnapshots
                .AsNoTracking()
                .Where(x => x.MemberId == id)
                .OrderByDescending(x => x.AsOfDate)
                .ThenByDescending(x => x.RecordedAtUtc)
                .Select(x => new { x.Status, x.AsOfDate, x.Scope, x.SourceReference })
                .FirstOrDefaultAsync(cancellationToken);

            var hospitalaria = currentMembership is null
                ? null
                : await db.HospitalariaRegularitySnapshots
                    .AsNoTracking()
                    .Where(x => x.OrganizationId == currentMembership.OrganizationId)
                    .OrderByDescending(x => x.AsOfDate)
                    .ThenByDescending(x => x.RecordedAtUtc)
                    .Select(x => new { x.Status, x.AsOfDate, x.SourceReference })
                    .FirstOrDefaultAsync(cancellationToken);

            regularity = new { financial, hospitalaria };
        }

        // La proyección contiene información de identificación del miembro,
        // aunque se envíe con máscara: no permitir caché compartida.
        httpContext.Response.Headers.CacheControl = "private, no-store";
        var hasPhoto = await db.MemberPhotos.AnyAsync(photo => photo.MemberId == id && photo.VisibleToMembers, cancellationToken);
        return Results.Ok(new
        {
            member = new
            {
                member.Id, member.PersonId, member.InstitutionalNumber,
                member.FirstNames, member.LastNames, member.CreatedAtUtc, HasPhoto = hasPhoto,
                RutMasked = MemberProfilePrivacy.MaskRutForThirdParty(member.Rut)
            },
            contactVisible = canReadContact || emailOnly,
            contactEmailOnly = emailOnly,
            contact,
            scope = hasOrderHistoryAccess ? "order" : "authorized_organizations",
            current = new
            {
                membership = currentMembership,
                degree = currentDegree,
                institutionalStatus = currentStatus,
                offices = currentOffices
            },
            memberships,
            degreeEvents,
            offices,
            statusEvents,
            transfers,
            regularity
        });
    }

    private static async Task<IResult> GetMemberHistoryAsync(
        Guid id,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (await HasSupportMembershipAsync(db, id, cancellationToken))
            return Results.NotFound();

        var member = await db.Members
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.PersonId,
                x.InstitutionalNumber,
                x.Person.Rut,
                x.Person.FirstNames,
                x.Person.LastNames,
                x.CreatedAtUtc
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (member is null)
        {
            return Results.NotFound();
        }

        var memberOrganizationIds = await db.Memberships
            .AsNoTracking()
            .Where(x => x.MemberId == id)
            .Select(x => x.OrganizationId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var hasOrderHistoryAccess = HasOrderHistoryAccess(access, httpContext.User);
        var allowedOrganizationIds = hasOrderHistoryAccess
            ? memberOrganizationIds
            : memberOrganizationIds
                .Where(x => access.CanReadOrganization(httpContext.User, x))
                .ToList();

        if (!hasOrderHistoryAccess && allowedOrganizationIds.Count == 0)
        {
            return Results.Forbid();
        }

        var canReadContact = MemberProfilePrivacy.CanReadContact(access, httpContext.User, allowedOrganizationIds);
        var emailOnly = !canReadContact && MemberProfilePrivacy.CanReadEmailOnly(access, httpContext.User);
        object? contact = null;
        if (canReadContact)
        {
            contact = await db.People
                .AsNoTracking()
                .Where(x => x.Id == member.PersonId)
                .Select(x => new { x.Email, x.Phone, x.Address })
                .SingleAsync(cancellationToken);
        }
        else if (emailOnly)
        {
            contact = await db.People
                .AsNoTracking()
                .Where(x => x.Id == member.PersonId)
                .Select(x => new { x.Email, Phone = (string?)null, Address = (string?)null })
                .SingleAsync(cancellationToken);
        }

        var memberships = await db.Memberships
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess || allowedOrganizationIds.Contains(x.OrganizationId)))
            .OrderByDescending(x => x.StartDate)
            .Select(x => new
            {
                x.Id,
                x.OrganizationId,
                Organization = x.Organization.Name,
                x.MembershipType,
                x.StartDate,
                x.EndDate,
                x.Status,
                x.EndReason,
                x.EvidenceReference
            })
            .ToListAsync(cancellationToken);

        var transfers = await db.MemberTransfers
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess ||
                         allowedOrganizationIds.Contains(x.SourceOrganizationId) ||
                         allowedOrganizationIds.Contains(x.TargetOrganizationId)))
            .OrderByDescending(x => x.RequestedDate)
            .Select(x => new
            {
                x.Id,
                x.SourceMembershipId,
                x.SourceOrganizationId,
                SourceOrganization = x.SourceOrganization.Name,
                x.TargetOrganizationId,
                TargetOrganization = x.TargetOrganization.Name,
                x.TargetMembershipId,
                x.RequestedDate,
                x.ProposedEffectiveDate,
                x.ApprovedEffectiveDate,
                x.Status,
                x.Reason,
                x.Resolution,
                x.EvidenceReference,
                x.ExecutedAtUtc
            })
            .ToListAsync(cancellationToken);

        var statusEvents = await db.InstitutionalStatusEvents
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess ||
                         x.OrganizationId == null ||
                         allowedOrganizationIds.Contains(x.OrganizationId.Value)))
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new
            {
                x.Id,
                x.EventType,
                x.EffectiveDate,
                x.RecordedAtUtc,
                x.Reason,
                x.OrganizationId,
                Organization = x.Organization == null ? null : x.Organization.Name,
                x.EvidenceReference,
                x.Notes
            })
            .ToListAsync(cancellationToken);

        var degreeEvents = await db.DegreeEvents
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess || allowedOrganizationIds.Contains(x.OrganizationId)))
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new
            {
                x.Id,
                x.Degree,
                x.EventType,
                x.EffectiveDate,
                x.OrganizationId,
                Organization = x.Organization.Name,
                x.EvidenceReference
            })
            .ToListAsync(cancellationToken);

        var offices = await db.OfficeAssignments
            .AsNoTracking()
            .Where(x => x.MemberId == id &&
                        (hasOrderHistoryAccess || allowedOrganizationIds.Contains(x.OrganizationId)))
            .OrderByDescending(x => x.StartDate)
            .Select(x => new
            {
                x.Id,
                x.OfficeType,
                x.Period,
                x.OrganizationId,
                Organization = x.Organization.Name,
                x.StartDate,
                x.EndDate,
                x.EvidenceReference
            })
            .ToListAsync(cancellationToken);

        // La proyección contiene información de identificación del miembro,
        // aunque se envíe con máscara: no permitir caché compartida.
        httpContext.Response.Headers.CacheControl = "private, no-store";
        var hasPhoto = await db.MemberPhotos.AnyAsync(photo => photo.MemberId == id && photo.VisibleToMembers, cancellationToken);
        return Results.Ok(new
        {
            member = new
            {
                member.Id, member.PersonId, member.InstitutionalNumber,
                member.FirstNames, member.LastNames, member.CreatedAtUtc, HasPhoto = hasPhoto,
                RutMasked = MemberProfilePrivacy.MaskRutForThirdParty(member.Rut)
            },
            contactVisible = canReadContact || emailOnly,
            contactEmailOnly = emailOnly,
            contact,
            scope = hasOrderHistoryAccess ? "order" : "authorized_organizations",
            memberships,
            transfers,
            statusEvents,
            degreeEvents,
            offices
        });
    }

    private static bool HasOrderHistoryAccess(IInstitutionalAccessService access, System.Security.Claims.ClaimsPrincipal user)
        => access.HasOrderScope(user) &&
           access.HasRole(
               user,
               InstitutionalRoles.GranLogiaAdmin,
               InstitutionalRoles.RegimenInterior);
}

public sealed record RevealMemberRutRequest(string? Reason);
