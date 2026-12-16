using System.Security.Claims;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.SecretariatOperations.Entities;

namespace PMGM.Api.Modules.SecretariatOperations;

/// <summary>
/// Historia del hermano: la Secretaría del Taller propone (o corrige) cargos y fechas de iniciación, aumento de
/// salario y exaltación; Régimen Interior aprueba, observa o rechaza. Solo la aprobación modifica el historial
/// oficial. Una corrección reemplaza el registro vigente con motivo y auditoría (valor anterior y nuevo).
/// </summary>
public static class MemberHistoryEndpoints
{
    public static class Status
    {
        public const string Submitted = "submitted";
        public const string Approved = "approved";
        public const string Observed = "observed";
        public const string Rejected = "rejected";
    }

    private static readonly string[] DegreeEventTypes =
        [MembershipCodes.DegreeEvent.Initiation, MembershipCodes.DegreeEvent.WageIncrease, MembershipCodes.DegreeEvent.Exaltation];

    private static readonly HashSet<string> DefaultOfficeCodes =
        BootstrapCodes.WorkshopOffices.SelectMany(x => OfficeCodeCatalog.AcceptedCodes(x.Code))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private const int MaxItems = 40;

    public static IEndpointRouteBuilder MapMemberHistoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var lodge = endpoints.MapGroup("/api/secretaria/talleres/{organizationId:guid}/hermanos/{memberId:guid}/historia")
            .WithTags("Secretaría")
            .RequireAuthorization();
        lodge.MapGet("", GetForLodgeAsync);
        lodge.MapPost("", ProposeAsync);
        // Cargos del Taller: registro directo por la Secretaría; edición por la Secretaría o el Venerable (sin aprobación).
        lodge.MapPost("/cargos", RegisterOfficeAsync);
        lodge.MapPut("/cargos/{officeId:guid}", UpdateOfficeAsync);

        var ri = endpoints.MapGroup("/api/regimen-interior/historia-hermanos")
            .WithTags("Régimen Interior")
            .RequireAuthorization();
        ri.MapGet("", ListPendingAsync);
        ri.MapPost("/{proposalId:guid}/resolver", ResolveAsync);
        return endpoints;
    }

    // ---------------------------------------------------------------- Secretaría del Taller

    private static async Task<IResult> GetForLodgeAsync(
        Guid organizationId, Guid memberId, HttpContext http, PmgmDbContext db,
        BootstrapDbContext bootstrapDb, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanEditLodgeOffices(http.User, organizationId)) return Results.Forbid();
        if (!await IsLodgeMemberAsync(db, organizationId, memberId, ct)) return Results.NotFound();
        http.Response.Headers.CacheControl = "private, no-store";

        var offices = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.OrganizationId == organizationId)
            .OrderByDescending(x => x.StartDate).ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new OfficeDto(x.Id, x.OfficeType, x.Period, x.StartDate, x.EndDate, x.EvidenceReference))
            .ToListAsync(ct);
        // Cargos de la Orden del Hermano (Gran Logia): solo lectura aquí; se registran en «Cargos de la Orden».
        var orderOffices = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.Organization.Type == BootstrapCodes.GrandLodgeType)
            .OrderByDescending(x => x.StartDate).ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new OfficeDto(x.Id, x.OfficeType, x.Period, x.StartDate, x.EndDate, null))
            .ToListAsync(ct);
        var degrees = await db.DegreeEvents.AsNoTracking()
            .Where(x => x.MemberId == memberId && DegreeEventTypes.Contains(x.EventType))
            .OrderBy(x => x.EffectiveDate)
            .Select(x => new DegreeDto(x.Id, x.EventType, x.EffectiveDate, x.EvidenceReference))
            .ToListAsync(ct);
        var proposals = await db.MemberHistoryProposals.AsNoTracking().Include(x => x.Items)
            .Where(x => x.MemberId == memberId && x.OrganizationId == organizationId)
            .OrderByDescending(x => x.CreatedAtUtc).Take(20)
            .ToListAsync(ct);

        var officeOptions = await LoadOfficeOptionsAsync(bootstrapDb, ct);
        return Results.Ok(new
        {
            offices,
            orderOffices,
            degreeEvents = degrees,
            officeOptions,
            proposals = proposals.Select(ToProposalDto),
        });
    }

    private static async Task<IResult> ProposeAsync(
        Guid organizationId, Guid memberId, MemberHistoryProposalRequest request, HttpContext http,
        PmgmDbContext db, BootstrapDbContext bootstrapDb, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanManageLodgeSecretariat(http.User, organizationId)) return Results.Forbid();
        if (!await IsLodgeMemberAsync(db, organizationId, memberId, ct))
            return Results.NotFound(new { message = "El hermano no pertenece a este Taller." });

        if (await db.MemberHistoryProposals.AnyAsync(x => x.MemberId == memberId && x.Status == Status.Submitted, ct))
            return Results.Conflict(new { message = "Este hermano ya tiene una propuesta pendiente en Régimen Interior. Espere su resolución." });

        var existingOffices = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.OrganizationId == organizationId).ToListAsync(ct);
        var existingDegrees = await db.DegreeEvents.AsNoTracking()
            .Where(x => x.MemberId == memberId && DegreeEventTypes.Contains(x.EventType)).ToListAsync(ct);

        var officeCodes = await LoadActiveOfficeCodesAsync(bootstrapDb, ct);
        var loadedDegree = await db.Members.AsNoTracking().Where(x => x.Id == memberId).Select(x => x.CurrentDegree).SingleOrDefaultAsync(ct);
        var error = Validate(request, existingOffices, existingDegrees, officeCodes, loadedDegree);
        if (error is not null) return Results.BadRequest(new { message = error });

        var proposal = new MemberHistoryProposal
        {
            OrganizationId = organizationId,
            MemberId = memberId,
            Status = Status.Submitted,
            EvidenceReference = request.EvidenceReference.Trim(),
            Reason = request.Reason.Trim(),
            CreatedBySubject = Subject(http.User),
            Items = request.Items.Select(x => new MemberHistoryProposalItem
            {
                Kind = x.Kind,
                Action = x.Action,
                TargetRecordId = x.TargetRecordId,
                OfficeType = x.Kind == "office" ? x.OfficeType?.Trim() : null,
                Period = x.Kind == "office" ? x.Period?.Trim() : null,
                StartDate = x.Kind == "office" ? x.StartDate : null,
                EndDate = x.Kind == "office" ? x.EndDate : null,
                EventType = x.Kind == "degree" ? x.EventType : null,
                EventDate = x.Kind == "degree" ? x.EventDate : null,
            }).ToList(),
        };
        db.MemberHistoryProposals.Add(proposal);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "secretariat.member_history.proposed", nameof(MemberHistoryProposal),
            proposal.Id.ToString(), organizationId, AuditResults.Success,
            new { itemCount = proposal.Items.Count, replacements = proposal.Items.Count(x => x.Action == "replace") }));
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/secretaria/talleres/{organizationId}/hermanos/{memberId}/historia", ToProposalDto(proposal));
    }

    public sealed record OfficeRequest(string? OfficeType, string? Period, DateOnly? StartDate, DateOnly? EndDate, string? EvidenceReference);

    private static string? ValidateOffice(OfficeRequest r, IReadOnlySet<string> officeCodes)
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var minDate = new DateOnly(1900, 1, 1);
        if (string.IsNullOrWhiteSpace(r.OfficeType) || !officeCodes.Contains(r.OfficeType.Trim())) return "Elija un cargo de la lista.";
        if (string.IsNullOrWhiteSpace(r.Period) || r.Period.Trim().Length > 80) return "Indique el período del cargo (por ejemplo 2026-2028).";
        if (r.StartDate is not { } s || s < minDate) return "Indique la fecha de inicio del cargo.";
        if (r.EndDate is { } e && e < minDate) return "La fecha de término del cargo no es válida.";
        if (r.EndDate is { } e2 && e2 < s) return "El término del cargo no puede ser anterior a su inicio.";
        if (s > tomorrow.AddYears(1)) return "La fecha de inicio del cargo no es válida.";
        if (r.EvidenceReference?.Trim().Length > 500) return "La evidencia admite hasta 500 caracteres.";
        return null;
    }

    private static async Task<IResult> RegisterOfficeAsync(
        Guid organizationId, Guid memberId, OfficeRequest request, HttpContext http, PmgmDbContext db,
        BootstrapDbContext bootstrapDb, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanManageLodgeSecretariat(http.User, organizationId)) return Results.Forbid();
        if (!await IsLodgeMemberAsync(db, organizationId, memberId, ct))
            return Results.NotFound(new { message = "El hermano no pertenece a este Taller." });
        var error = ValidateOffice(request, await LoadActiveOfficeCodesAsync(bootstrapDb, ct));
        if (error is not null) return Results.BadRequest(new { message = error });

        var type = OfficeCodeCatalog.Canonicalize(request.OfficeType!); var period = request.Period!.Trim();
        var accepted = OfficeCodeCatalog.AcceptedCodes(type);
        if (await db.OfficeAssignments.AnyAsync(x => x.MemberId == memberId && x.OrganizationId == organizationId && accepted.Contains(x.OfficeType) && x.Period == period, ct))
            return Results.Conflict(new { message = $"Ya existe el cargo «{type}» en el período {period}. Edítelo en lugar de registrarlo de nuevo." });

        var office = new OfficeAssignment
        {
            MemberId = memberId, OrganizationId = organizationId, OfficeType = type, Period = period,
            StartDate = request.StartDate, EndDate = request.EndDate ?? OfficeTerm.DefaultEnd(request.StartDate, type),
            EvidenceReference = string.IsNullOrWhiteSpace(request.EvidenceReference) ? null : request.EvidenceReference.Trim(),
        };
        db.OfficeAssignments.Add(office);
        db.AuditEvents.Add(AuditEventFactory.Create(http, "secretariat.office.registered", nameof(OfficeAssignment),
            office.Id.ToString(), organizationId, AuditResults.Success, new { office = type, period, office.StartDate, office.EndDate }));
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/secretaria/talleres/{organizationId}/hermanos/{memberId}/historia",
            new OfficeDto(office.Id, office.OfficeType, office.Period, office.StartDate, office.EndDate, office.EvidenceReference));
    }

    private static async Task<IResult> UpdateOfficeAsync(
        Guid organizationId, Guid memberId, Guid officeId, OfficeRequest request, HttpContext http, PmgmDbContext db,
        BootstrapDbContext bootstrapDb, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanEditLodgeOffices(http.User, organizationId)) return Results.Forbid();
        var office = await db.OfficeAssignments.SingleOrDefaultAsync(x => x.Id == officeId && x.MemberId == memberId && x.OrganizationId == organizationId, ct);
        if (office is null) return Results.NotFound(new { message = "El cargo no existe en este Taller." });
        var error = ValidateOffice(request, await LoadActiveOfficeCodesAsync(bootstrapDb, ct));
        if (error is not null) return Results.BadRequest(new { message = error });

        var type = OfficeCodeCatalog.Canonicalize(request.OfficeType!); var period = request.Period!.Trim();
        var accepted = OfficeCodeCatalog.AcceptedCodes(type);
        if (await db.OfficeAssignments.AnyAsync(x => x.Id != officeId && x.MemberId == memberId && x.OrganizationId == organizationId && accepted.Contains(x.OfficeType) && x.Period == period, ct))
            return Results.Conflict(new { message = $"Ya existe el cargo «{type}» en el período {period}." });

        var before = new { office = office.OfficeType, office.Period, office.StartDate, office.EndDate };
        office.OfficeType = type; office.Period = period; office.StartDate = request.StartDate; office.EndDate = request.EndDate;
        if (!string.IsNullOrWhiteSpace(request.EvidenceReference)) office.EvidenceReference = request.EvidenceReference.Trim();
        db.AuditEvents.Add(AuditEventFactory.Create(http, "secretariat.office.updated", nameof(OfficeAssignment),
            office.Id.ToString(), organizationId, AuditResults.Success, new { before, after = new { office = type, period, office.StartDate, office.EndDate } }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new OfficeDto(office.Id, office.OfficeType, office.Period, office.StartDate, office.EndDate, office.EvidenceReference));
    }

    // ---------------------------------------------------------------- Régimen Interior

    private static async Task<IResult> ListPendingAsync(
        Guid? organizationId, HttpContext http, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanReviewHistoricalMemberIntake(http.User)) return Results.Forbid();
        http.Response.Headers.CacheControl = "private, no-store";

        var query = db.MemberHistoryProposals.AsNoTracking().Include(x => x.Items)
            .Where(x => x.Status == Status.Submitted);
        if (organizationId is not null) query = query.Where(x => x.OrganizationId == organizationId);
        var proposals = await query.OrderBy(x => x.CreatedAtUtc).Take(500).ToListAsync(ct);

        var memberIds = proposals.Select(x => x.MemberId).Distinct().ToList();
        var orgIds = proposals.Select(x => x.OrganizationId).Distinct().ToList();
        var people = await db.Members.AsNoTracking().Where(x => memberIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Person.FirstNames, x.Person.LastNames, x.InstitutionalNumber }).ToListAsync(ct);
        var orgs = await db.Organizations.AsNoTracking().Where(x => orgIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Name }).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var offices = await db.OfficeAssignments.AsNoTracking().Where(x => memberIds.Contains(x.MemberId)).ToListAsync(ct);
        var degrees = await db.DegreeEvents.AsNoTracking().Where(x => memberIds.Contains(x.MemberId) && DegreeEventTypes.Contains(x.EventType)).ToListAsync(ct);

        var items = proposals.Select(p =>
        {
            var person = people.SingleOrDefault(x => x.Id == p.MemberId);
            return new
            {
                p.Id,
                p.OrganizationId,
                organizationName = orgs.GetValueOrDefault(p.OrganizationId),
                p.MemberId,
                memberName = person is null ? null : $"{person.FirstNames} {person.LastNames}".Trim(),
                institutionalNumber = person?.InstitutionalNumber,
                p.EvidenceReference,
                p.Reason,
                p.CreatedAtUtc,
                items = p.Items.Select(i => new
                {
                    i.Id, i.Kind, i.Action, i.TargetRecordId, i.OfficeType, i.Period, i.StartDate, i.EndDate, i.EventType, i.EventDate,
                    before = i.Action != "replace" ? null : i.Kind == "office"
                        ? offices.Where(o => o.Id == i.TargetRecordId)
                            .Select(o => (object)new { o.OfficeType, o.Period, o.StartDate, o.EndDate }).FirstOrDefault()
                        : degrees.Where(d => d.Id == i.TargetRecordId)
                            .Select(d => (object)new { eventType = d.EventType, eventDate = d.EffectiveDate }).FirstOrDefault(),
                }),
            };
        });
        return Results.Ok(new { total = proposals.Count, items });
    }

    private static async Task<IResult> ResolveAsync(
        Guid proposalId, MemberHistoryResolveRequest request, HttpContext http, PmgmDbContext db,
        BootstrapDbContext bootstrapDb, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.CanReviewHistoricalMemberIntake(http.User)) return Results.Forbid();
        if (request.Decision is not ("approve" or "observe" or "reject"))
            return Results.BadRequest(new { message = "La decisión debe ser approve, observe o reject." });
        if (request.Decision != "approve" && string.IsNullOrWhiteSpace(request.Notes))
            return Results.BadRequest(new { message = "La observación o el rechazo debe indicar el motivo." });

        var proposal = await db.MemberHistoryProposals.Include(x => x.Items).SingleOrDefaultAsync(x => x.Id == proposalId, ct);
        if (proposal is null) return Results.NotFound();
        if (proposal.Status != Status.Submitted)
            return Results.Conflict(new { message = "Solo una propuesta pendiente puede resolverse." });

        proposal.ReviewedBySubject = Subject(http.User);
        proposal.ReviewedAtUtc = DateTimeOffset.UtcNow;
        proposal.ReviewNotes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        if (request.Decision != "approve")
        {
            proposal.Status = request.Decision == "observe" ? Status.Observed : Status.Rejected;
            db.AuditEvents.Add(AuditEventFactory.Create(http, $"regimen_interior.member_history.{(request.Decision == "observe" ? "observed" : "rejected")}",
                nameof(MemberHistoryProposal), proposal.Id.ToString(), proposal.OrganizationId, AuditResults.Success, new { proposal.Id }));
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToProposalDto(proposal));
        }

        var offices = await db.OfficeAssignments
            .Where(x => x.MemberId == proposal.MemberId && x.OrganizationId == proposal.OrganizationId).ToListAsync(ct);
        var degrees = await db.DegreeEvents
            .Where(x => x.MemberId == proposal.MemberId && DegreeEventTypes.Contains(x.EventType)).ToListAsync(ct);

        var officeCodes = await LoadActiveOfficeCodesAsync(bootstrapDb, ct);
        var loadedDegree = await db.Members.AsNoTracking().Where(x => x.Id == proposal.MemberId).Select(x => x.CurrentDegree).SingleOrDefaultAsync(ct);
        var recheck = Validate(ToRequest(proposal), offices, degrees, officeCodes, loadedDegree);
        if (recheck is not null)
            return Results.Conflict(new { message = $"El historial cambió desde la propuesta: {recheck} Pida a la Secretaría que la presente de nuevo." });

        var changes = new List<object>();
        foreach (var item in proposal.Items)
        {
            if (item.Kind == "office")
            {
                if (item.Action == "add")
                {
                    db.OfficeAssignments.Add(new OfficeAssignment
                    {
                        MemberId = proposal.MemberId, OrganizationId = proposal.OrganizationId,
                        OfficeType = OfficeCodeCatalog.Canonicalize(item.OfficeType!), Period = item.Period!, StartDate = item.StartDate, EndDate = item.EndDate ?? OfficeTerm.DefaultEnd(item.StartDate, OfficeCodeCatalog.Canonicalize(item.OfficeType!)),
                        EvidenceReference = proposal.EvidenceReference,
                    });
                    changes.Add(new { kind = "office", action = "add", office = OfficeCodeCatalog.Canonicalize(item.OfficeType!), item.Period });
                }
                else
                {
                    var target = offices.Single(x => x.Id == item.TargetRecordId);
                    changes.Add(new
                    {
                        kind = "office", action = "replace", target.Id,
                        before = new { office = target.OfficeType, target.Period, target.StartDate, target.EndDate },
                        after = new { office = item.OfficeType, item.Period, item.StartDate, item.EndDate },
                    });
                    target.OfficeType = OfficeCodeCatalog.Canonicalize(item.OfficeType!); target.Period = item.Period!;
                    target.StartDate = item.StartDate; target.EndDate = item.EndDate;
                    target.EvidenceReference = proposal.EvidenceReference;
                }
            }
            else if (item.Action == "add")
            {
                db.DegreeEvents.Add(new DegreeEvent
                {
                    MemberId = proposal.MemberId, OrganizationId = proposal.OrganizationId,
                    Degree = DegreeFor(item.EventType!), EventType = item.EventType!, EffectiveDate = item.EventDate!.Value,
                    EvidenceReference = proposal.EvidenceReference,
                });
                changes.Add(new { kind = "degree", action = "add", milestone = item.EventType, item.EventDate });
            }
            else
            {
                var target = degrees.Single(x => x.Id == item.TargetRecordId);
                changes.Add(new { kind = "degree", action = "replace", target.Id, milestone = item.EventType, before = target.EffectiveDate, after = item.EventDate });
                target.EffectiveDate = item.EventDate!.Value;
                target.EvidenceReference = proposal.EvidenceReference;
            }
        }

        proposal.Status = Status.Approved;
        db.AuditEvents.Add(AuditEventFactory.Create(http, "regimen_interior.member_history.approved", nameof(MemberHistoryProposal),
            proposal.Id.ToString(), proposal.OrganizationId, AuditResults.Success,
            new { proposal.Reason, proposal.EvidenceReference, changes }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToProposalDto(proposal));
    }

    // ---------------------------------------------------------------- Validación

    public static string? Validate(
        MemberHistoryProposalRequest request,
        IReadOnlyCollection<OfficeAssignment> offices,
        IReadOnlyCollection<DegreeEvent> degrees,
        IReadOnlySet<string>? officeCodes = null,
        string? loadedDegree = null)
    {
        if (request.Items is null || request.Items.Count == 0) return "Agregue al menos un cambio.";
        if (request.Items.Count > MaxItems) return $"Una propuesta admite hasta {MaxItems} cambios.";
        if (string.IsNullOrWhiteSpace(request.EvidenceReference)) return "Indique la fuente o evidencia (acta, plancha, certificado).";
        if (request.EvidenceReference.Trim().Length > 500) return "La evidencia admite hasta 500 caracteres.";
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 10) return "Indique el motivo (al menos 10 caracteres).";
        if (request.Reason.Trim().Length > 1000) return "El motivo admite hasta 1000 caracteres.";

        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var minDate = new DateOnly(1900, 1, 1);
        var touched = new HashSet<Guid>();
        var newOffices = new HashSet<string>(StringComparer.Ordinal);
        var newEvents = new HashSet<string>(StringComparer.Ordinal);
        var resulting = DegreeEventTypes.ToDictionary(t => t, t => degrees.Where(d => d.EventType == t).Select(d => (DateOnly?)d.EffectiveDate).Min());

        foreach (var item in request.Items)
        {
            if (item.Action is not ("add" or "replace")) return "La acción de cada cambio debe ser agregar o corregir.";
            if (item.Action == "replace" && item.TargetRecordId is null) return "Un cambio de corrección debe indicar qué registro reemplaza.";
            if (item.Action == "replace" && !touched.Add(item.TargetRecordId!.Value)) return "No puede corregir dos veces el mismo registro en una propuesta.";

            if (item.Kind == "office")
            {
                if (string.IsNullOrWhiteSpace(item.OfficeType) || !(officeCodes ?? DefaultOfficeCodes).Contains(item.OfficeType.Trim())) return "Elija un cargo de la lista.";
                if (string.IsNullOrWhiteSpace(item.Period) || item.Period.Trim().Length > 80) return "Indique el período del cargo (por ejemplo 2019-2020).";
                if (item.StartDate is { } s && (s < minDate || s > tomorrow)) return "La fecha de inicio del cargo no es válida.";
                if (item.EndDate is { } e && (e < minDate || e > tomorrow)) return "La fecha de término del cargo no es válida.";
                if (item.StartDate is not null && item.EndDate is not null && item.EndDate < item.StartDate) return "El término del cargo no puede ser anterior a su inicio.";
                var type = item.OfficeType.Trim(); var period = item.Period.Trim();
                if (item.Action == "replace")
                {
                    if (!offices.Any(o => o.Id == item.TargetRecordId)) return "El cargo que intenta corregir no existe en este Taller.";
                    if (offices.Any(o => o.Id != item.TargetRecordId && o.OfficeType == type && o.Period == period)) return $"Ya existe el cargo «{type}» en el período {period}.";
                }
                else if (offices.Any(o => o.OfficeType == type && o.Period == period)) return $"Ya existe el cargo «{type}» en el período {period}. Use «Corregir» si hay un error.";
                if (!newOffices.Add($"{type}|{period}")) return $"El cargo «{type}» del período {period} está repetido en la propuesta.";
            }
            else if (item.Kind == "degree")
            {
                if (item.EventType is null || !DegreeEventTypes.Contains(item.EventType)) return "Elija iniciación, aumento de salario o exaltación.";
                if (item.EventDate is not { } d || d < minDate || d > tomorrow) return "Indique una fecha válida (no futura) para el hito.";
                if (!newEvents.Add(item.EventType)) return "Cada hito (iniciación, aumento, exaltación) puede aparecer una sola vez por propuesta.";
                if (item.Action == "replace")
                {
                    var target = degrees.FirstOrDefault(x => x.Id == item.TargetRecordId);
                    if (target is null || target.EventType != item.EventType) return "El hito que intenta corregir no existe.";
                }
                else if (degrees.Any(x => x.EventType == item.EventType)) return "Ese hito ya tiene fecha. Use «Corregir» si hay un error.";
                resulting[item.EventType] = d;
            }
            else return "Cada cambio debe ser un cargo o un hito de grado.";
        }

        if (!SecretariatOperationsPolicy.HasChronologicalMilestones(
                resulting[MembershipCodes.DegreeEvent.Initiation], resulting[MembershipCodes.DegreeEvent.WageIncrease], resulting[MembershipCodes.DegreeEvent.Exaltation]))
            return "Las fechas de iniciación, aumento de salario y exaltación no son cronológicamente consistentes.";

        // Historia parcial: el grado de la ficha viene de la carga inicial. Un historial que termina en un grado
        // menor lo rebajaría (el grado vigente sale de los hitos); hay que registrar también los hitos siguientes.
        if (InstitutionalDegree.TryParse(loadedDegree, out var loaded) &&
            resulting.Values.Any(x => x is not null) &&
            HighestMilestoneDegree(resulting) is var reached && reached < loaded)
            return $"El grado cargado del hermano es {DegreeName(loaded)}, pero este historial termina en {DegreeName(reached)}. Registre también los hitos siguientes (aumento de salario o exaltación) con su fecha.";
        return null;
    }

    private static int HighestMilestoneDegree(IReadOnlyDictionary<string, DateOnly?> resulting) =>
        resulting[MembershipCodes.DegreeEvent.Exaltation] is not null ? 3
        : resulting[MembershipCodes.DegreeEvent.WageIncrease] is not null ? 2
        : resulting[MembershipCodes.DegreeEvent.Initiation] is not null ? 1 : 0;

    private static string DegreeName(int degree) => degree switch { 3 => "Maestro", 2 => "Compañero", 1 => "Aprendiz", _ => "sin grado" };

    private static string DegreeFor(string eventType) => eventType switch
    {
        MembershipCodes.DegreeEvent.Initiation => SecretariatOperationsCodes.CurrentDegree.Apprentice,
        MembershipCodes.DegreeEvent.WageIncrease => SecretariatOperationsCodes.CurrentDegree.Fellowcraft,
        _ => SecretariatOperationsCodes.CurrentDegree.Master,
    };

    private static Task<bool> IsLodgeMemberAsync(PmgmDbContext db, Guid organizationId, Guid memberId, CancellationToken ct)
        => db.Memberships.AsNoTracking().AnyAsync(x => x.MemberId == memberId && x.OrganizationId == organizationId, ct);

    private static string Subject(ClaimsPrincipal user)
        => user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";

    private static async Task<HashSet<string>> LoadActiveOfficeCodesAsync(BootstrapDbContext db, CancellationToken ct)
    {
        try
        {
            var canonical = await db.OfficeDefinitions.AsNoTracking()
                .Where(x => x.IsActive && x.OrganizationType == BootstrapCodes.WorkshopType)
                .Select(x => x.Code).ToListAsync(ct);
            return canonical.SelectMany(OfficeCodeCatalog.AcceptedCodes)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (DbException)
        {
            return new HashSet<string>(DefaultOfficeCodes, StringComparer.Ordinal);
        }
    }

    private static async Task<IReadOnlyList<object>> LoadOfficeOptionsAsync(BootstrapDbContext db, CancellationToken ct)
    {
        try
        {
            var rows = await db.OfficeDefinitions.AsNoTracking()
                .Where(x => x.IsActive && x.OrganizationType == BootstrapCodes.WorkshopType)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
                .Select(x => new OfficeOptionDto(x.Code, x.Name, x.IsAdjunct))
                .ToListAsync(ct);
            return rows.Cast<object>().ToArray();
        }
        catch (DbException)
        {
            return BootstrapCodes.WorkshopOffices.OrderBy(x => x.SortOrder)
                .Select(x => (object)new OfficeOptionDto(x.Code, x.Name, x.IsAdjunct))
                .ToArray();
        }
    }

    private static MemberHistoryProposalRequest ToRequest(MemberHistoryProposal p) => new(
        p.EvidenceReference, p.Reason,
        p.Items.Select(i => new MemberHistoryItemRequest(i.Kind, i.Action, i.TargetRecordId, i.OfficeType, i.Period, i.StartDate, i.EndDate, i.EventType, i.EventDate)).ToList());

    private static object ToProposalDto(MemberHistoryProposal p) => new
    {
        p.Id, p.OrganizationId, p.MemberId, p.Status, p.EvidenceReference, p.Reason, p.CreatedAtUtc, p.ReviewedAtUtc, p.ReviewNotes,
        items = p.Items.Select(i => new { i.Id, i.Kind, i.Action, i.TargetRecordId, i.OfficeType, i.Period, i.StartDate, i.EndDate, i.EventType, i.EventDate }),
    };
}

public sealed record OfficeDto(Guid Id, string OfficeType, string Period, DateOnly? StartDate, DateOnly? EndDate, string? EvidenceReference);
public sealed record OfficeOptionDto(string code, string name, bool isAdjunct);
public sealed record DegreeDto(Guid Id, string EventType, DateOnly EffectiveDate, string? EvidenceReference);

public sealed record MemberHistoryItemRequest(
    string Kind, string Action, Guid? TargetRecordId,
    string? OfficeType, string? Period, DateOnly? StartDate, DateOnly? EndDate,
    string? EventType, DateOnly? EventDate);

public sealed record MemberHistoryProposalRequest(
    string EvidenceReference, string Reason, IReadOnlyList<MemberHistoryItemRequest> Items);

public sealed record MemberHistoryResolveRequest(string Decision, string? Notes);
