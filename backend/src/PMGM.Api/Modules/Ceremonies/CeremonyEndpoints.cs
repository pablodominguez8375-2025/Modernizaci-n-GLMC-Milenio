using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.CandidateIntake;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Hospitalaria.Entities;
using PMGM.Api.Modules.GrandSecretariat;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.Notifications;
using PMGM.Api.Modules.Treasury;
using PMGM.Api.Modules.Treasury.Entities;

namespace PMGM.Api.Modules.Ceremonies;

public static class CeremonyEndpoints
{
    private const int DefaultInitiationPublicationDays = 20;

    public static IEndpointRouteBuilder MapCeremonyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/ceremonias")
            .WithTags("Ceremonias")
            .RequireAuthorization();

        group.MapPost("/solicitudes", CreateRequestAsync);
        group.MapPost("/solicitudes/{requestId:guid}/confirmacion-venerable", ConfirmLodgeAgreementAsync);
        group.MapPost("/solicitudes/{requestId:guid}/enviar", SubmitAdvancementRequestAsync);
        group.MapGet("/talleres/{organizationId:guid}/solicitudes-ascenso", ListAdvancementRequestsAsync);
        group.MapPost("/solicitudes/{requestId:guid}/validaciones/regimen-interior", SetInternalAffairsValidationAsync);
        CeremonyDepartmentReviewEndpoints.Map(group);
        group.MapPost("/solicitudes/{requestId:guid}/revision-publicacion-insinuado", ReviewCandidatePublicationAsync);
        group.MapPost("/solicitudes/{requestId:guid}/aprobar-publicacion-insinuado", PublishCandidateAsync);
        group.MapPost("/solicitudes/{requestId:guid}/publicacion-insinuado", PublishCandidateAsync);
        group.MapGet("/solicitudes/{requestId:guid}/elegibilidad", GetEligibilityAsync);
        group.MapPost("/solicitudes/{requestId:guid}/derecho/pagos", RecordCeremonyRightPaymentAsync);
        group.MapPost("/solicitudes/{requestId:guid}/autorizar", AuthorizeAsync);
        group.MapPost("/solicitudes/{requestId:guid}/registrar-iniciacion", RegisterInitiationAsync);
        group.MapGet("/portal-insinuados", GetCandidatePortalAsync);
        group.MapPost("/reglas/publicacion-iniciacion", SetInitiationPublicationRuleAsync);
        group.MapGet("/reglas/publicacion-iniciacion", GetInitiationPublicationRuleAsync);
        AdvancementRuleEndpoints.Map(group);
        AdvancementSeniorityRuleEndpoints.Map(group);
        AdvancementRuleSettingsEndpoints.Map(group);
        AdvancementAttendanceEndpoints.Map(group);
        AdvancementWorkPaperEndpoints.Map(group);
        AdvancementCertificationEndpoints.Map(group);
        AdvancementReviewEndpoints.Map(group);
        AdvancementDispensationEndpoints.Map(group);

        return endpoints;
    }

    private static async Task<IResult> RegisterInitiationAsync(
        Guid requestId,
        RegisterInitiationRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        GrandSecretariatDbContext secretariatDb,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests.Include(x => x.CandidatePerson)
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (!access.CanManageOrganization(httpContext.User, ceremony.OrganizationId)) return Results.Forbid();
        if (ceremony.CeremonyType != CeremonyCodes.Type.Initiation || ceremony.CandidatePersonId is null)
            return Results.BadRequest(new { message = "La operación sólo corresponde a una ceremonia de Iniciación." });
        if (ceremony.Status == CeremonyCodes.RequestStatus.Completed)
            return Results.Conflict(new { message = "La Iniciación ya fue registrada y el Aprendiz ya está activado." });
        if (ceremony.Status != CeremonyCodes.RequestStatus.Authorized)
            return Results.Conflict(new { message = "La ceremonia debe estar autorizada antes de registrar su realización." });
        if (request.CeremonyDate > ChileToday() || string.IsNullOrWhiteSpace(request.MinuteReference))
            return Results.BadRequest(new { message = "La fecha no puede ser futura y la referencia del acta es obligatoria." });

        var authorization = await secretariatDb.SecretariatDocuments.AsNoTracking()
            .Where(x => x.RelatedCeremonyRequestId == requestId &&
                        ((x.DocumentType == GrandSecretariatCodes.DocumentType.Plancha &&
                          x.PlanchaKind == GrandSecretariatCodes.PlanchaKind.CeremonyAuthorization) ||
                         x.DocumentType == GrandSecretariatCodes.DocumentType.CeremonyAuthorizationLegacy ||
                         x.DocumentType == GrandSecretariatCodes.DocumentType.CeremonyAuthorizationPlanchaLegacy) &&
                        x.Status == GrandSecretariatCodes.DocumentStatus.Issued)
            .OrderByDescending(x => x.IssuedAtUtc)
            .Select(x => new { x.DocumentCode })
            .FirstOrDefaultAsync(cancellationToken);
        if (authorization is null)
            return Results.Conflict(new { message = "No puede registrarse la Iniciación sin una Plancha de autorización vigente emitida por Gran Secretaría." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await db.Members.AnyAsync(x => x.PersonId == ceremony.CandidatePersonId.Value, cancellationToken))
            return Results.Conflict(new { message = "La persona ya se encuentra activada como miembro." });

        var evidence = $"{authorization.DocumentCode}; {request.MinuteReference.Trim()}";
        var member = new Member { PersonId = ceremony.CandidatePersonId.Value };
        db.Members.Add(member);
        db.Memberships.Add(new PMGM.Api.Modules.Membership.Entities.Membership { Member = member, OrganizationId = ceremony.OrganizationId, MembershipType = "regular", StartDate = request.CeremonyDate, Status = MembershipCodes.MembershipStatus.Active, EvidenceReference = evidence });
        db.InstitutionalStatusEvents.Add(new InstitutionalStatusEvent { Member = member, OrganizationId = ceremony.OrganizationId, EventType = MembershipCodes.InstitutionalStatus.Active, EffectiveDate = request.CeremonyDate, EvidenceReference = evidence, Reason = "Activación por ceremonia de Iniciación realizada." });
        db.DegreeEvents.Add(new DegreeEvent { Member = member, OrganizationId = ceremony.OrganizationId, Degree = "apprentice", EventType = MembershipCodes.DegreeEvent.Initiation, EffectiveDate = request.CeremonyDate, EvidenceReference = evidence });
        ceremony.Member = member;
        ceremony.Status = CeremonyCodes.RequestStatus.Completed;

        audit.Add(httpContext, "ceremony.initiation.completed", nameof(CeremonyRequest), ceremony.Id.ToString(), ceremony.OrganizationId, AuditResults.Success,
            new { member.Id, ceremony.CandidatePersonId, request.CeremonyDate, request.MinuteReference, authorization.DocumentCode, degree = "apprentice", membershipStatus = "active" });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new { ceremony.Id, ceremony.Status, memberId = member.Id, membershipStatus = "active", degree = "apprentice", effectiveDate = request.CeremonyDate, authorization.DocumentCode });
    }

    /// <summary>Solicitudes de Aumento de Salario y Exaltación del Taller (borradores incluidos) para la Secretaría y el Venerable.</summary>
    private static async Task<IResult> ListAdvancementRequestsAsync(
        Guid organizationId, HttpContext httpContext, PmgmDbContext db, IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.CanManageLodgeSecretariat(httpContext.User, organizationId) &&
            !access.CanConfirmLodgeCeremonyAgreement(httpContext.User, organizationId)) return Results.Forbid();
        var rows = await db.CeremonyRequests.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId &&
                        (x.CeremonyType == CeremonyCodes.Type.WageIncrease || x.CeremonyType == CeremonyCodes.Type.Exaltation))
            .OrderByDescending(x => x.CreatedAtUtc).Take(200)
            .Select(x => new
            {
                x.Id, x.CeremonyType, x.MemberId, x.ProposedDate, x.Status, x.Notes, x.CreatedAtUtc,
                MemberName = x.Member != null ? (x.Member.Person.FirstNames + " " + x.Member.Person.LastNames).Trim() : "Hermano no asociado"
            }).ToListAsync(cancellationToken);
        var ids = rows.Select(x => x.Id).ToArray();
        var agreements = await db.CeremonyValidations.AsNoTracking()
            .Where(x => ids.Contains(x.CeremonyRequestId) && x.ValidationType == CeremonyCodes.ValidationType.LodgeAgreement)
            .Select(x => new { x.CeremonyRequestId, x.Status, x.SourceReference, x.RecordedAtUtc, x.AsOfDate, x.PresentVoters, x.VotesInFavor, x.VotesAgainst }).ToListAsync(cancellationToken);
        // La dispensa real vive en AdvancementDispensationCases (Cámara de Maestros + Régimen Interior).
        var dispensations = await db.AdvancementDispensationCases.AsNoTracking()
            .Where(x => ids.Contains(x.CeremonyRequestId))
            .Select(x => new { x.CeremonyRequestId, x.Status }).ToListAsync(cancellationToken);
        var idTexts = ids.Select(x => x.ToString()).ToArray();
        var reviews = await db.CeremonyValidations.AsNoTracking()
            .Where(x => ids.Contains(x.CeremonyRequestId) && x.ValidationType == GrandSecretariat.CeremonyReviewDecisionPolicy.ReviewNoteValidationType)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.SourceReference, x.Notes }).ToListAsync(cancellationToken);
        var annexRows = await db.CeremonyValidations.AsNoTracking()
            .Where(x => ids.Contains(x.CeremonyRequestId) && x.ValidationType == GrandSecretariat.CeremonyProtocolPolicy.AnnexValidationType)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.Status, x.Notes, x.RecordedAtUtc }).ToListAsync(cancellationToken);
        var organization = await db.Organizations.AsNoTracking().Where(x => x.Id == organizationId)
            .Select(x => new { x.Country, x.OrienteCode }).SingleOrDefaultAsync(cancellationToken);
        var requiredAnnexes = GrandSecretariat.CeremonyProtocolPolicy.RequiredAnnexes(organization?.Country, organization?.OrienteCode);
        var items = rows.Select(x =>
        {
            var mine = agreements.Where(a => a.CeremonyRequestId == x.Id).OrderByDescending(a => a.RecordedAtUtc).ToList();
            var lastReview = reviews.FirstOrDefault(r => r.CeremonyRequestId == x.Id);
            var annexState = annexRows.FirstOrDefault(a => a.CeremonyRequestId == x.Id);
            var supplied = GrandSecretariat.CeremonyProtocolPolicy.Parse(annexState?.Notes);
            return new
            {
                reviewNote = x.Status is CeremonyCodes.RequestStatus.Observed or CeremonyCodes.RequestStatus.Rejected ? lastReview?.Notes : null,
                reviewAction = x.Status is CeremonyCodes.RequestStatus.Observed or CeremonyCodes.RequestStatus.Rejected ? lastReview?.SourceReference : null,
                annexesStatus = annexState?.Status ?? "not_registered",
                annexes = requiredAnnexes.Select(a => new
                {
                    a.Code, a.Label, a.Required, a.Condition,
                    present = supplied.TryGetValue(a.Code, out var st) && st.Present,
                    reference = supplied.TryGetValue(a.Code, out st) ? st.Reference : null
                }).ToList(),
                x.Id, x.CeremonyType, x.MemberId, x.MemberName, x.ProposedDate, x.Status, x.Notes, x.CreatedAtUtc,
                agreementReference = mine.FirstOrDefault()?.SourceReference,
                chamberApprovalDate = mine.OrderBy(a => a.RecordedAtUtc).FirstOrDefault()?.AsOfDate,
                chamberVote = mine.OrderBy(a => a.RecordedAtUtc).FirstOrDefault(a => a.PresentVoters != null) is { } vote
                    ? new { presentMasters = vote.PresentVoters, votesInFavor = vote.VotesInFavor, votesAgainst = vote.VotesAgainst } : null,
                dispensationStatus = dispensations.FirstOrDefault(d => d.CeremonyRequestId == x.Id)?.Status ?? "not_requested",
                venerableConfirmed = mine.Any(a => a.Status == CeremonyCodes.ValidationStatus.Approved)
            };
        }).ToList();
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { total = items.Count, items });
    }

    private static async Task<int> CurrentDegreeAsync(PmgmDbContext db, Guid memberId, CancellationToken ct)
    {
        var latest = await db.DegreeEvents.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.EffectiveDate <= DateOnly.FromDateTime(DateTime.UtcNow))
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => x.Degree).FirstOrDefaultAsync(ct);
        if (latest is null)
        {
            var fallback = await LoadedDegreeFallback.LoadAsync(db, new[] { memberId }, ct);
            latest = fallback.GetValueOrDefault(memberId);
        }
        return InstitutionalDegree.TryParse(latest, out var degree) ? degree : 0;
    }

    /// <summary>El Venerable Maestro confirma el acuerdo del Taller para pedir la ceremonia de ascenso (separación de funciones).</summary>
    private static async Task<IResult> ConfirmLodgeAgreementAsync(
        Guid requestId, HttpContext httpContext, PmgmDbContext db, IInstitutionalAccessService access,
        IAuditService audit, CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (ceremony.CeremonyType is not (CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation))
            return Results.BadRequest(new { message = "Solo aplica a Aumento de Salario y Exaltación." });
        if (!access.CanConfirmLodgeCeremonyAgreement(httpContext.User, ceremony.OrganizationId)) return Results.Forbid();
        if (ceremony.Status != CeremonyCodes.RequestStatus.Draft)
            return Results.Conflict(new { message = "La confirmación solo se registra mientras la solicitud es un borrador." });
        var pending = await db.CeremonyValidations
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyCodes.ValidationType.LodgeAgreement)
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (pending is null) return Results.Conflict(new { message = "La solicitud no registra el acta o acuerdo del Taller." });
        if (pending.Status == CeremonyCodes.ValidationStatus.Approved)
            return Results.Conflict(new { message = "El Venerable Maestro ya confirmó esta solicitud." });
        db.CeremonyValidations.Add(new CeremonyValidation
        {
            CeremonyRequestId = requestId, ValidationType = CeremonyCodes.ValidationType.LodgeAgreement,
            Status = CeremonyCodes.ValidationStatus.Approved, AsOfDate = ChileToday(),
            SourceReference = pending.SourceReference, Notes = "Confirmado por el Venerable Maestro del Taller."
        });
        audit.Add(httpContext, "ceremony.request.venerable_confirmed", nameof(CeremonyRequest), requestId.ToString(),
            ceremony.OrganizationId, AuditResults.Success, new { ceremony.CeremonyType });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { ceremony.Id, ceremony.Status, venerableConfirmed = true });
    }

    /// <summary>La Secretaría envía a Gran Secretaría una solicitud en borrador, con acuerdo confirmado y requisitos del Taller cumplidos.</summary>
    private static async Task<IResult> SubmitAdvancementRequestAsync(
        Guid requestId, HttpContext httpContext, PmgmDbContext db, LodgeManagementDbContext lodgeDb,
        DocumentManagementDbContext documentsDb, IInstitutionalAccessService access, IAuditService audit,
        IInstitutionalNotificationService notifications, CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (ceremony.CeremonyType is not (CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation))
            return Results.BadRequest(new { message = "Solo aplica a Aumento de Salario y Exaltación." });
        if (!access.CanManageLodgeSecretariat(httpContext.User, ceremony.OrganizationId)) return Results.Forbid();
        var resubmitting = ceremony.Status == CeremonyCodes.RequestStatus.Observed;
        if (ceremony.Status != CeremonyCodes.RequestStatus.Draft && !resubmitting)
            return Results.Conflict(new { message = "Solo se envía una solicitud en borrador u observada." });

        var confirmed = await db.CeremonyValidations.AnyAsync(x =>
            x.CeremonyRequestId == requestId && x.ValidationType == CeremonyCodes.ValidationType.LodgeAgreement &&
            x.Status == CeremonyCodes.ValidationStatus.Approved, cancellationToken);
        if (!confirmed)
            return Results.Conflict(new { code = "lodge_agreement_pending", message = "Falta la confirmación del Venerable Maestro." });

        var context = await BuildEligibilityContextAsync(requestId, db, lodgeDb, documentsDb, cancellationToken);
        var advancement = context?.Decision.Requirements.FirstOrDefault(x => x.Code == CeremonyCodes.ValidationType.AdvancementEligibility);
        // Con una dispensa declarada en la solicitud (texto del Formulario oficial: instancia, acta, requisito y reducción) o con un
        // expediente de dispensa del trámite anterior, el Taller puede enviar: Régimen Interior resuelve la dispensa en la revisión.
        var hasDispensation = await db.AdvancementDispensationCases.AnyAsync(x =>
            x.CeremonyRequestId == requestId && (x.Status == AdvancementDispensationCaseStatuses.CouncilApproved ||
                x.Status == AdvancementDispensationCaseStatuses.Approved), cancellationToken);
        if (!hasDispensation && (advancement is null || advancement.Status != CeremonyCodes.ValidationStatus.Approved))
            return Results.Conflict(new { code = "advancement_requirements_pending",
                message = "Faltan requisitos del Taller (asistencia, instrucciones o planchas). Puede conservar el borrador y completarlos.",
                requirement = advancement });

        ceremony.Status = CeremonyCodes.RequestStatus.UnderReview;
        audit.Add(httpContext, resubmitting ? "ceremony.request.resubmitted" : "ceremony.request.submitted", nameof(CeremonyRequest), requestId.ToString(),
            ceremony.OrganizationId, AuditResults.Success, new { ceremony.CeremonyType, ceremony.ProposedDate, previousStatus = resubmitting ? CeremonyCodes.RequestStatus.Observed : CeremonyCodes.RequestStatus.Draft });
        await db.SaveChangesAsync(cancellationToken);
        var workshopName = await db.Organizations.AsNoTracking().Where(x => x.Id == ceremony.OrganizationId)
            .Select(x => x.Name).SingleOrDefaultAsync(cancellationToken) ?? "Taller";
        var reviewInfo = new CeremonyDepartmentNotices.CeremonyRequestInfo(
            ceremony.Id, ceremony.OrganizationId, ceremony.CeremonyType, workshopName, Guid.NewGuid().ToString("N"));
        var noticesCreated = await CeremonyDepartmentNotices.TryAsync(httpContext, "solicitud enviada a revisión", () =>
            CeremonyDepartmentNotices.NotifyReviewRequestedAsync(db, notifications, reviewInfo, httpContext.TraceIdentifier, cancellationToken));
        return Results.Ok(new { ceremony.Id, ceremony.Status, noticesCreated });
    }

    private static async Task<IResult> CreateRequestAsync(
        CreateCeremonyRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        if (!IsCeremonyTypeValid(request.CeremonyType))
        {
            return Results.BadRequest(new { message = "El tipo de ceremonia indicado no es válido." });
        }

        if (!access.CanManageOrganization(httpContext.User, request.OrganizationId) &&
            !access.CanEvaluateCeremonies(httpContext.User))
        {
            return Results.Forbid();
        }

        var organizationExists = await db.Organizations.AnyAsync(x => x.Id == request.OrganizationId, cancellationToken);
        if (!organizationExists)
        {
            return Results.NotFound(new { message = "El Taller u organización no existe." });
        }

        CandidateRePresentationGate.Decision? rePresentation = null;
        Admissions.AdmissionVotePolicy.Result? chamberVote = null;
        var presentationDate = ChileToday();
        if (request.CeremonyType == CeremonyCodes.Type.Initiation)
        {
            if (request.CandidatePersonId is null || request.MemberId is not null)
            {
                return Results.BadRequest(new { message = "Una iniciación requiere una persona insinuada y no debe vincularse todavía a un Miembro." });
            }

            var candidateExists = await db.People.AnyAsync(x => x.Id == request.CandidatePersonId.Value, cancellationToken);
            if (!candidateExists)
            {
                return Results.NotFound(new { message = "La persona insinuada no existe en la base maestra." });
            }
            var activeRequest = await db.CeremonyRequests.AnyAsync(x =>
                x.CandidatePersonId == request.CandidatePersonId.Value &&
                x.CeremonyType == CeremonyCodes.Type.Initiation &&
                x.Status != CeremonyCodes.RequestStatus.Completed &&
                x.Status != CeremonyCodes.RequestStatus.Rejected, cancellationToken);
            if (activeRequest)
                return Results.Conflict(new { message = "Ya existe un expediente de iniciación activo. Continúe el existente." });

            var priorRejection = await CandidateRePresentationGate.FindLatestAsync(
                db, request.CandidatePersonId.Value, cancellationToken);
            rePresentation = CandidateRePresentationGate.Evaluate(
                priorRejection, presentationDate, request.RejectionCausesRemedied,
                request.RePresentationSourceReference);
            if (!rePresentation.CanProceed)
                return Results.Conflict(new { code = rePresentation.Code, message = rePresentation.Reason });
        }
        else
        {
            if (request.MemberId is null || request.CandidatePersonId is not null)
            {
                return Results.BadRequest(new { message = "Aumento de salario y exaltación requieren un hermano registrado." });
            }

            var memberBelongsToWorkshop = await db.Memberships.AnyAsync(
                x => x.MemberId == request.MemberId.Value &&
                     x.OrganizationId == request.OrganizationId &&
                     x.EndDate == null,
                cancellationToken);

            if (!memberBelongsToWorkshop)
            {
                return Results.BadRequest(new { message = "El hermano no registra una pertenencia vigente al Taller solicitante." });
            }

            if (request.Draft)
            {
                // Solicitud de la Secretaría (borrador): grado, secuencia, duplicados y acuerdo del Taller.
                var agreement = request.LodgeAgreementReference?.Trim();
                if (string.IsNullOrWhiteSpace(agreement) || agreement.Length is < 3 or > 500)
                    return Results.BadRequest(new { message = "Indique la referencia del acta o acuerdo del Taller (3 a 500 caracteres)." });
                if (request.ChamberApprovalDate is null || request.ChamberApprovalDate > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3)))
                    return Results.BadRequest(new { message = "Indique la fecha de aprobación en Cámara del Medio (no puede ser futura)." });
                // Reglamento 3.3: aprobado en Cámara del Medio con 2/3 de los Maestros asistentes (votación a mano alzada; el resultado lo calcula el servidor).
                if (request.PresentMasters is null || request.VotesInFavor is null || request.VotesAgainst is null)
                    return Results.BadRequest(new { message = "Indique los Maestros presentes y los votos a favor y en contra de la Cámara del Medio." });
                chamberVote = Admissions.AdmissionVotePolicy.EvaluateThirdDegreeOpenVote(request.PresentMasters.Value, request.VotesInFavor.Value, request.VotesAgainst.Value);
                if (!chamberVote.IsValid) return Results.BadRequest(new { message = chamberVote.Reason });
                if (!chamberVote.Approved)
                    return Results.Conflict(new { code = "chamber_two_thirds_not_reached", message = "La Cámara del Medio no reunió los dos tercios de los Maestros asistentes (Reglamento 3.3); la solicitud no puede crearse." });
                var degree = await CurrentDegreeAsync(db, request.MemberId.Value, cancellationToken);
                var required = request.CeremonyType == CeremonyCodes.Type.WageIncrease ? 1 : 2;
                if (degree != required)
                    return Results.BadRequest(new { message = request.CeremonyType == CeremonyCodes.Type.WageIncrease
                        ? "El Aumento de Salario corresponde a un Aprendiz."
                        : "La Exaltación corresponde a un Compañero que ya tenga su Aumento de Salario." });
                var activeAdvancement = await db.CeremonyRequests.AnyAsync(x =>
                    x.MemberId == request.MemberId.Value && x.CeremonyType == request.CeremonyType &&
                    x.Status != CeremonyCodes.RequestStatus.Completed && x.Status != CeremonyCodes.RequestStatus.Rejected, cancellationToken);
                if (activeAdvancement)
                    return Results.Conflict(new { message = "Ya existe una solicitud activa de esta ceremonia para el hermano. Continúe la existente." });
            }
        }

        if (await CeremonyCapacityPolicy.WouldExceedAsync(db, request.OrganizationId, request.CeremonyType, request.ProposedDate, null, cancellationToken))
            return Results.Conflict(new { code = CeremonyCapacityPolicy.ErrorCode, message = CeremonyCapacityPolicy.Message(request.CeremonyType) });

        var entity = new CeremonyRequest
        {
            OrganizationId = request.OrganizationId,
            CeremonyType = request.CeremonyType,
            RequiresFormalInterviewAssignments = request.CeremonyType == CeremonyCodes.Type.Initiation,
            MemberId = request.MemberId,
            CandidatePersonId = request.CandidatePersonId,
            ProposedDate = request.ProposedDate,
            Status = request.Draft && request.CeremonyType != CeremonyCodes.Type.Initiation
                ? CeremonyCodes.RequestStatus.Draft : CeremonyCodes.RequestStatus.UnderReview,
            Notes = request.Notes
        };

        db.CeremonyRequests.Add(entity);
        if (request.Draft && request.CeremonyType != CeremonyCodes.Type.Initiation)
            db.CeremonyValidations.Add(new CeremonyValidation
            {
                CeremonyRequestId = entity.Id, ValidationType = CeremonyCodes.ValidationType.LodgeAgreement,
                Status = CeremonyCodes.ValidationStatus.Pending, AsOfDate = request.ChamberApprovalDate ?? presentationDate,
                SourceReference = request.LodgeAgreementReference!.Trim(),
                Notes = "Pendiente de confirmación del Venerable Maestro. " + chamberVote?.Reason,
                PresentVoters = request.PresentMasters, VotesInFavor = request.VotesInFavor, VotesAgainst = request.VotesAgainst
            });
        if (rePresentation is not null)
        {
            var validation = CandidateRePresentationGate.AddEvidence(
                db, entity.Id, presentationDate, rePresentation);
            if (validation is not null)
                audit.Add(httpContext, "candidate.representation.evidence_recorded",
                    nameof(CeremonyValidation), validation.Id.ToString(), entity.OrganizationId,
                    AuditResults.Success, new
                    {
                        previousRejectionValidationId = rePresentation.PriorRejection!.ValidationId,
                        previousRequestId = rePresentation.PriorRejection.CeremonyRequestId,
                        rePresentation.PriorRejection.RejectionDate,
                        newRequestId = entity.Id, referenceRecorded = true
                    });
        }
        audit.Add(
            httpContext,
            "ceremony.request.created",
            nameof(CeremonyRequest),
            entity.Id.ToString(),
            entity.OrganizationId,
            AuditResults.Success,
            new
            {
                entity.CeremonyType,
                entity.ProposedDate,
                entity.Status
            });

        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/ceremonias/solicitudes/{entity.Id}", new
        {
            entity.Id,
            entity.OrganizationId,
            entity.CeremonyType,
            entity.MemberId,
            entity.CandidatePersonId,
            entity.ProposedDate,
            entity.Status
        });
    }

    private static async Task<IResult> RecordCeremonyRightPaymentAsync(
        Guid requestId,
        RecordCeremonyRightPaymentRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (!access.CanManageTreasuryRegularity(httpContext.User)) return Results.Forbid();
        if (!await DynamicGrandTreasuryAccess.AllowsAsync(db, httpContext.User, "write", cancellationToken)) return Results.Forbid();

        var key = request.IdempotencyKey?.Trim();
        var reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();
        if (string.IsNullOrWhiteSpace(key) || key.Length > 100 || request.Amount <= 0 ||
            decimal.Round(request.Amount, 2) != request.Amount || reference?.Length > 500 ||
            !TreasuryCodes.LodgePaymentMethod.IsValid(request.PaymentMethod) || request.PaymentDate > ChileToday())
            return Results.BadRequest(new { message = "Indique monto positivo, medio y fecha válidos e identificador de reintento." });

        var prior = await db.CeremonyRightPayments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId && x.IdempotencyKey == key, cancellationToken);
        if (prior is not null)
        {
            if (prior.Amount != request.Amount || prior.PaymentMethod != request.PaymentMethod ||
                prior.PaymentDate != request.PaymentDate || !string.Equals(prior.Reference, reference, StringComparison.Ordinal))
                return Results.Conflict(new { message = "El identificador de reintento ya se usó con datos distintos." });
            var priorTotal = await db.CeremonyRightPayments.Where(x => x.CeremonyRequestId == requestId)
                .SumAsync(x => x.Amount, cancellationToken);
            var priorDue = await GrandTreasuryTariff.ResolveCeremonyAsync(db, requestId, ceremony.OrganizationId, ceremony.CeremonyType, request.PaymentDate, cancellationToken);
            return Results.Ok(new { prior.Id, prior.ReceiptNumber, prior.Amount, prior.Currency, prior.PaymentMethod,
                prior.PaymentDate, prior.Reference, paidTotal = priorTotal, balance = Math.Max(0m, (priorDue?.Amount ?? 0m) - priorTotal), replayed = true });
        }

        if (reference is not null && await db.CeremonyRightPayments.AnyAsync(x => x.CeremonyRequestId == requestId &&
                x.Amount == request.Amount && x.PaymentMethod == request.PaymentMethod && x.PaymentDate == request.PaymentDate &&
                x.Reference != null && x.Reference.ToUpper() == reference.ToUpper(), cancellationToken))
            return Results.Conflict(new { message = "Este pago ya existe con el mismo monto, medio, fecha y referencia." });

        var right = await GrandTreasuryTariff.ResolveCeremonyAsync(db, requestId, ceremony.OrganizationId, ceremony.CeremonyType, request.PaymentDate, cancellationToken);
        if (right is null) return Results.Conflict(new { message = "No existe un derecho de ceremonia vigente para esta fecha." });
        if (decimal.Round(request.Amount, right.Value.Currency == "CLP" ? 0 : 2) != request.Amount)
            return Results.BadRequest(new { message = "El monto no respeta la precisión de la moneda del derecho." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var paid = await db.CeremonyRightPayments.Where(x => x.CeremonyRequestId == requestId)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        if (request.Amount > right.Value.Amount - paid)
            return Results.Conflict(new { message = "El pago excede el saldo del derecho de ceremonia.", balance = Math.Max(0m, right.Value.Amount - paid) });

        var payment = new CeremonyRightPayment
        {
            CeremonyRequestId = requestId,
            Amount = request.Amount,
            Currency = right.Value.Currency, TariffVersionId = right.Value.TariffVersionId, RightAmount = right.Value.Amount,
            PaymentMethod = request.PaymentMethod,
            PaymentDate = request.PaymentDate,
            ReceiptNumber = $"CER-{request.PaymentDate:yyyy}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            IdempotencyKey = key,
            Reference = reference,
            RecordedBySubject = httpContext.User.FindFirst("sub")?.Value ?? "unknown"
        };
        db.CeremonyRightPayments.Add(payment);
        audit.Add(httpContext, "treasury.ceremony_right.payment_recorded", nameof(CeremonyRightPayment), payment.Id.ToString(),
            ceremony.OrganizationId, AuditResults.Success, new { requestId, payment.Amount, payment.Currency, payment.PaymentMethod, payment.ReceiptNumber });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var paidTotal = paid + payment.Amount;
        return Results.Created($"/api/ceremonias/solicitudes/{requestId}/derecho/pagos/{payment.Id}", new
        {
            payment.Id, payment.ReceiptNumber, payment.Amount, payment.Currency, payment.PaymentMethod,
            payment.PaymentDate, payment.Reference, paidTotal, balance = right.Value.Amount - paidTotal, replayed = false
        });
    }

    private static async Task<IResult> SetInternalAffairsValidationAsync(
        Guid requestId,
        CeremonyValidationRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        IInstitutionalNotificationService notifications,
        CancellationToken cancellationToken)
    {
        var canValidate = access.HasOrderScope(httpContext.User) &&
                          access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.RegimenInterior);

        if (!canValidate)
        {
            return Results.Forbid();
        }

        if (!IsDecisionStatusValid(request.Status))
        {
            return Results.BadRequest(new { message = "El estado de validación indicado no es válido." });
        }

        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null)
        {
            return Results.NotFound();
        }

        if (!CeremonyAuthorizationStatePolicy.CanAttemptAuthorization(ceremony.Status))
            return Results.Conflict(new { code = CeremonyAuthorizationStatePolicy.RequirementCode,
                message = "No se pueden agregar vistos buenos de Régimen Interior a un expediente cerrado.",
                requestStatus = ceremony.Status });

        if (ceremony.CeremonyType == CeremonyCodes.Type.Initiation)
        {
            var finalBallotApproved = await db.CeremonyValidations.AsNoTracking().AnyAsync(
                x => x.CeremonyRequestId == requestId &&
                     x.ValidationType == CeremonyCodes.ValidationType.CandidateFinalBallot &&
                     x.Status == CeremonyCodes.ValidationStatus.Approved, cancellationToken);
            var formalRequestSubmitted = await db.CeremonyValidations.AsNoTracking().AnyAsync(
                x => x.CeremonyRequestId == requestId &&
                     x.ValidationType == CeremonyCodes.ValidationType.CandidateCeremonySubmission &&
                     x.Status == CeremonyCodes.ValidationStatus.Approved, cancellationToken);
            if (!finalBallotApproved || !formalRequestSubmitted)
                return Results.Conflict(new { message = "Régimen Interior sólo puede resolver después del balotaje aprobado y de la solicitud formal de Iniciación." });
            if (string.IsNullOrWhiteSpace(request.SourceReference))
                return Results.BadRequest(new { message = "La aprobación de Régimen Interior requiere referencia documental." });
        }

        var validation = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyCodes.ValidationType.InternalAffairs,
            Status = request.Status,
            AsOfDate = ChileToday(),
            SourceReference = request.SourceReference,
            Notes = request.Notes
        };

        db.CeremonyValidations.Add(validation);
        // Observar o rechazar devuelve la solicitud al Taller; solo Gran Secretaría rechaza de forma definitiva.
        var returned = request.Status is CeremonyCodes.ValidationStatus.Observed or CeremonyCodes.ValidationStatus.Rejected;
        if (returned) ceremony.Status = CeremonyAuthorizationStatePolicy.AfterUnmetRequirements(ceremony.Status);
        audit.Add(
            httpContext,
            "ceremony.internal_affairs_validation.recorded",
            nameof(CeremonyValidation),
            validation.Id.ToString(),
            ceremony.OrganizationId,
            AuditResults.Success,
            new
            {
                validation.ValidationType,
                validation.Status,
                validation.AsOfDate
            });

        await db.SaveChangesAsync(cancellationToken);
        var noticesCreated = returned
            ? await CeremonyDepartmentNotices.NotifyLodgeOfReturnAsync(httpContext, db, notifications,
                new(ceremony.Id, ceremony.OrganizationId, ceremony.CeremonyType), "Régimen Interior",
                request.Notes ?? request.SourceReference, validation.Id.ToString("N"), cancellationToken)
            : 0;

        return Results.Ok(new
        {
            validation.Id,
            validation.CeremonyRequestId,
            validation.ValidationType,
            validation.Status,
            validation.AsOfDate,
            validation.SourceReference,
            requestStatus = ceremony.Status,
            returnedToLodge = returned,
            noticesCreated
        });
    }

    private static async Task<IResult> ReviewCandidatePublicationAsync(
        Guid requestId,
        CandidatePublicationReviewRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        if (!access.HasOrderScope(httpContext.User) ||
            !access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria))
        {
            return Results.Forbid();
        }

        if (request.Decision is not CeremonyCodes.ValidationStatus.Observed and not CeremonyCodes.ValidationStatus.Rejected)
        {
            return Results.BadRequest(new { message = "La revisión de publicación sólo admite observar o rechazar. Para aprobar utilice la acción de aprobación de Gran Secretaría." });
        }

        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null)
        {
            return Results.NotFound();
        }

        if (ceremony.CeremonyType != CeremonyCodes.Type.Initiation || ceremony.CandidatePersonId is null)
        {
            return Results.BadRequest(new { message = "La revisión de publicación sólo aplica a fichas de insinuados para iniciación." });
        }

        var alreadyPublished = await db.CandidatePublications.AnyAsync(
            x => x.CeremonyRequestId == requestId && x.Status == CeremonyCodes.PublicationStatus.Published,
            cancellationToken);
        if (alreadyPublished)
        {
            return Results.Conflict(new { message = "La ficha ya fue aprobada y publicada; no puede observarse o rechazarse por este flujo." });
        }

        var review = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyCodes.ValidationType.CandidatePublicationReview,
            Status = request.Decision,
            AsOfDate = ChileToday(),
            SourceReference = request.SourceReference,
            Notes = request.Notes
        };

        ceremony.Status = request.Decision == CeremonyCodes.ValidationStatus.Observed
            ? CeremonyCodes.RequestStatus.Observed
            : CeremonyCodes.RequestStatus.Rejected;

        db.CeremonyValidations.Add(review);
        audit.Add(
            httpContext,
            "ceremony.candidate_publication.reviewed",
            nameof(CeremonyRequest),
            ceremony.Id.ToString(),
            ceremony.OrganizationId,
            AuditResults.Success,
            new
            {
                decision = review.Status,
                ceremony.Status,
                review.AsOfDate
            });

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new
        {
            ceremony.Id,
            ceremony.Status,
            reviewId = review.Id,
            decision = review.Status,
            review.AsOfDate
        });
    }

    private static async Task<IResult> PublishCandidateAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext db,
        CandidateIntakeDbContext intakeDb,
        IInstitutionalAccessService access,
        IAuditService audit,
        IInstitutionalNotificationService notifications,
        CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests
            .Include(x => x.CandidatePerson)
            .Include(x => x.Organization)
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);

        if (ceremony is null)
        {
            return Results.NotFound();
        }

        if (ceremony.CeremonyType != CeremonyCodes.Type.Initiation || ceremony.CandidatePersonId is null || ceremony.CandidatePerson is null)
        {
            return Results.BadRequest(new { message = "La publicación de insinuado sólo aplica a solicitudes de iniciación." });
        }

        if (!access.CanManageCandidatePublications(httpContext.User, ceremony.OrganizationId))
        {
            return Results.Forbid();
        }

        var candidateName = string.Join(' ', new[] { ceremony.CandidatePerson.FirstNames, ceremony.CandidatePerson.LastNames }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        var workshopName = ceremony.Organization.Name;

        var existingPublication = await db.CandidatePublications
            .AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.Status == CeremonyCodes.PublicationStatus.Published)
            .OrderByDescending(x => x.PublishedFromUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingPublication is not null)
        {
            var reconciled = await QueueCandidatePublicationNotificationsAsync(
                existingPublication,
                candidateName,
                workshopName,
                httpContext,
                db,
                notifications,
                cancellationToken);

            return Results.Ok(new
            {
                existingPublication.Id,
                existingPublication.CeremonyRequestId,
                existingPublication.PersonId,
                existingPublication.OrganizationId,
                existingPublication.PublishedFromUtc,
                existingPublication.RequiredDays,
                existingPublication.RuleCode,
                existingPublication.Status,
                alreadyPublished = true,
                notificationRecipients = reconciled.Recipients,
                notificationsCreated = reconciled.Created
            });
        }

        // Una aprobación nueva debe comprobar nuevamente al Maestro/a
        // patrocinante. La idempotencia de una publicación ya realizada se
        // resuelve antes de este gate; no reescribir aprobaciones históricas.
        var sponsorDecision = await CandidateFormalSponsorGate.EvaluateAsync(
            db, ceremony, ChileToday(), cancellationToken);
        if (!sponsorDecision.CanProceed)
            return CandidateFormalSponsorGate.Conflict(sponsorDecision);

        var initialDeliberationApproved = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                        x.ValidationType == CeremonyCodes.ValidationType.CandidateInitialDeliberation)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => x.Status == CeremonyCodes.ValidationStatus.Approved)
            .FirstOrDefaultAsync(cancellationToken);
        if (!initialDeliberationApproved)
        {
            return Results.Conflict(new { message = "La deliberación inicial debe estar aprobada antes de publicar al insinuado." });
        }

        var intakeProfile = await intakeDb.CandidateIntakeProfiles.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId, cancellationToken);
        if (intakeProfile is null) return Results.Conflict(new { message = "Debe completar la ficha privada del insinuado antes de aprobar su publicación." });
        var completeness = CandidateIntakeCompletenessPolicy.Evaluate(
            intakeProfile,
            ceremony.CandidatePerson.FirstNames,
            ceremony.CandidatePerson.Phone,
            ceremony.CandidatePerson.Email,
            ceremony.CandidatePerson.Address);
        if (!completeness.IsComplete)
            return Results.Conflict(new { message = "La ficha no está completa para publicación.", missingRequirements = completeness.MissingRequirements });

        var today = ChileToday();
        var requiredDays = await GetMinimumPublicationDaysAsync(db, today, cancellationToken);
        CandidatePublicationFieldPolicy fieldPolicy;
        try { fieldPolicy = await CandidatePublicationEvidenceStore.ResolvePolicyAsync(db, today, cancellationToken); }
        catch (InvalidOperationException exception) { return Results.Conflict(new { message = exception.Message }); }
        var publicationEvidence = new CandidatePublicationFrozenEvidence(1, intakeProfile.PhotoVersionId, fieldPolicy);

        var publication = new CandidatePublication
        {
            CeremonyRequestId = requestId,
            PersonId = ceremony.CandidatePersonId.Value,
            OrganizationId = ceremony.OrganizationId,
            PublishedFromUtc = DateTimeOffset.UtcNow,
            RequiredDays = requiredDays,
            RuleCode = CeremonyCodes.Rules.InitiationPublicationMinimumDays,
            Status = CeremonyCodes.PublicationStatus.Published
        };

        var review = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyCodes.ValidationType.CandidatePublicationReview,
            Status = CeremonyCodes.ValidationStatus.Approved,
            AsOfDate = today,
            SourceReference = publication.Id.ToString(),
            Notes = "Ficha aprobada por Gran Secretaría para publicación institucional."
        };

        ceremony.Status = CeremonyCodes.RequestStatus.UnderReview;
        db.CandidatePublications.Add(publication);
        db.CeremonyValidations.Add(review);
        audit.Add(
            httpContext,
            "ceremony.candidate_publication.approved_by_grand_secretariat",
            nameof(CandidatePublication),
            publication.Id.ToString(),
            publication.OrganizationId,
            AuditResults.Success,
            new
            {
                publication.PublishedFromUtc,
                publication.RequiredDays,
                publication.RuleCode,
                publication.Status,
                reviewId = review.Id,
                publicationEvidence
            });

        await db.SaveChangesAsync(cancellationToken);

        var dispatch = await QueueCandidatePublicationNotificationsAsync(
            publication,
            candidateName,
            workshopName,
            httpContext,
            db,
            notifications,
            cancellationToken);

        audit.Add(
            httpContext,
            "ceremony.candidate_publication.notifications_queued",
            nameof(CandidatePublication),
            publication.Id.ToString(),
            publication.OrganizationId,
            AuditResults.Success,
            new
            {
                dispatch.Recipients,
                dispatch.Created,
                channel = NotificationCodes.Channel.Internal
            });
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/ceremonias/solicitudes/{requestId}/aprobar-publicacion-insinuado", new
        {
            publication.Id,
            publication.CeremonyRequestId,
            publication.PersonId,
            publication.OrganizationId,
            publication.PublishedFromUtc,
            publication.RequiredDays,
            publication.RuleCode,
            publication.Status,
            alreadyPublished = false,
            notificationRecipients = dispatch.Recipients,
            notificationsCreated = dispatch.Created
        });
    }

    private static async Task<NotificationDispatchResult> QueueCandidatePublicationNotificationsAsync(
        CandidatePublication publication,
        string candidateName,
        string workshopName,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalNotificationService notifications,
        CancellationToken cancellationToken)
    {
        var subjects = await GetActiveMemberNotificationSubjectsAsync(db, cancellationToken);
        var correlationId = httpContext.Request.Headers["X-Correlation-ID"].FirstOrDefault()
                            ?? httpContext.TraceIdentifier;
        var created = 0;

        foreach (var subject in subjects)
        {
            var result = await notifications.QueueAsync(new QueueNotificationCommand(
                NotificationCodes.Template.CandidatePublicationApproved,
                1,
                NotificationCodes.Type.CandidatePublicationApproved,
                subject,
                null,
                new[] { NotificationCodes.Channel.Internal },
                new Dictionary<string, string?>
                {
                    ["candidateName"] = candidateName,
                    ["workshopName"] = workshopName
                },
                $"candidate-publication:{publication.Id}:subject:{subject}",
                correlationId,
                publication.Id.ToString(),
                "/candidates",
                false,
                null), cancellationToken);

            if (result.Created) created++;
        }

        return new NotificationDispatchResult(subjects.Count, created);
    }

    private static async Task<IReadOnlyList<string>> GetActiveMemberNotificationSubjectsAsync(
        PmgmDbContext db,
        CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync(cancellationToken);

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT DISTINCT mil."Subject"
                FROM core.member_identity_links AS mil
                WHERE mil."RevokedAtUtc" IS NULL
                  AND EXISTS (
                      SELECT 1
                      FROM core.memberships AS ms
                      WHERE ms."MemberId" = mil."MemberId"
                        AND ms."EndDate" IS NULL
                        AND lower(ms."Status") = 'active'
                  )
                ORDER BY mil."Subject";
                """;

            var subjects = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0)) subjects.Add(reader.GetString(0));
            }

            return subjects;
        }
        finally
        {
            if (shouldClose) await connection.CloseAsync();
        }
    }

    private static async Task<IResult> GetEligibilityAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext db,
        LodgeManagementDbContext lodgeDb,
        DocumentManagementDbContext documentsDb,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var context = await BuildEligibilityContextAsync(requestId, db, lodgeDb, documentsDb, cancellationToken);
        if (context is null)
        {
            return Results.NotFound();
        }

        if (!access.CanEvaluateCeremonies(httpContext.User) &&
            !(context.Request.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation
                ? access.CanManageLodgeSecretariat(httpContext.User, context.Request.OrganizationId)
                : access.CanReadOrganization(httpContext.User, context.Request.OrganizationId)))
        {
            return Results.Forbid();
        }

        return Results.Ok(ToEligibilityResponse(context));
    }

    private static async Task<IResult> AuthorizeAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext db,
        LodgeManagementDbContext lodgeDb,
        DocumentManagementDbContext documentsDb,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        var canAuthorize = access.HasOrderScope(httpContext.User) &&
                           access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria);

        if (!canAuthorize)
        {
            return Results.Forbid();
        }

        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null)
        {
            return Results.NotFound();
        }

        if (!CeremonyAuthorizationStatePolicy.CanAttemptAuthorization(ceremony.Status))
        {
            return Results.Conflict(new { code = CeremonyAuthorizationStatePolicy.RequirementCode,
                message = "El expediente está cerrado o tiene un estado incompatible con una nueva autorización.",
                requestStatus = ceremony.Status });
        }

        var context = await BuildEligibilityContextAsync(requestId, db, lodgeDb, documentsDb, cancellationToken);
        if (context is null)
        {
            return Results.NotFound();
        }

        if (!context.Decision.CanAuthorize)
        {
            // La falta de un visto bueno es corregible en el mismo expediente.
            // Sólo el procedimiento formal de rechazo puede cerrar un expediente.
            ceremony.Status = CeremonyAuthorizationStatePolicy.AfterUnmetRequirements(ceremony.Status);

            audit.Add(
                httpContext,
                "ceremony.authorization.blocked",
                nameof(CeremonyRequest),
                ceremony.Id.ToString(),
                ceremony.OrganizationId,
                AuditResults.Observed,
                new
                {
                    ceremony.CeremonyType,
                    ceremony.Status,
                    evaluatedAsOf = context.AsOfDate,
                    blockingRequirements = context.Decision.Requirements
                        .Where(x => x.Status != CeremonyCodes.ValidationStatus.Approved)
                        .Select(x => x.Code)
                        .ToArray()
                });

            await db.SaveChangesAsync(cancellationToken);
            return Results.Conflict(new
            {
                message = "La ceremonia no cumple todos los requisitos obligatorios para ser autorizada.",
                eligibility = ToEligibilityResponse(context)
            });
        }

        var today = ChileToday();
        AddFrozenValidation(db, requestId, CeremonyCodes.ValidationType.Treasury, context.Treasury!.Id, today, "Regularidad del Taller validada por Gran Tesorería.");
        AddFrozenValidation(db, requestId, CeremonyCodes.ValidationType.Hospitalaria, context.Hospitalaria!.Id, today, "Reposiciones y obligaciones validadas por Gran Hospitalaria.");

        if (context.Publication is not null)
        {
            AddFrozenValidation(db, requestId, CeremonyCodes.ValidationType.CandidatePublication, context.Publication.Id, today,
                $"Publicación del insinuado: {context.Publication.CompletedDays} días válidos de {context.Publication.RequiredDays} requeridos.");
        }

        if (context.Advancement is not null)
        {
            var advancement = context.Advancement;
            AddFrozenValidation(db, requestId, CeremonyCodes.ValidationType.AdvancementEligibility,
                advancement.RuleId, today,
                $"Evaluación de ascenso {today:yyyy-MM-dd}; regla {advancement.RuleVersion}: " +
                $"Tenidas {advancement.MeetingAttendance}/{advancement.Minimums.MinimumMeetingAttendance}, " +
                $"instrucciones {advancement.InstructionAttendance}/{advancement.Minimums.MinimumInstructionAttendance}, " +
                $"planchas certificadas {advancement.CertifiedPaperCount}/{advancement.Minimums.MinimumWorkPapers}; " +
                $"continuidad acreditada: {advancement.InstitutionalContinuityCertified}.");
        }

        ceremony.Status = CeremonyCodes.RequestStatus.Authorized;
        var authorizedAtUtc = DateTimeOffset.UtcNow;
        var frozenReferences = await CandidatePublicationEvidenceStore.ReadAsync(db,
            context.Publication is null ? Array.Empty<Guid>() : new[] { context.Publication.Id }, cancellationToken);
        var publicationEvidence = context.Publication is not null && frozenReferences.TryGetValue(context.Publication.Id, out var frozen)
            ? frozen : null;

        audit.Add(
            httpContext,
            "ceremony.authorization.approved",
            nameof(CeremonyRequest),
            ceremony.Id.ToString(),
            ceremony.OrganizationId,
            AuditResults.Success,
            new
            {
                ceremony.CeremonyType,
                ceremony.Status,
                authorizedAtUtc,
                evaluatedAsOf = context.AsOfDate,
                // Referencias estables a los vistos buenos evaluados durante esta autorización.
                // Se conservan en auditoría para que la plancha cite el snapshot histórico,
                // sin volver a evaluar saldos o resoluciones posteriores.
                internalAffairsValidationId = context.InternalAffairs?.Id,
                internalAffairsStatus = context.InternalAffairs?.Status,
                granMaestriaValidationId = context.GrandMaster?.Id,
                granMaestriaStatus = context.GrandMaster?.Status,
                granTesoreriaSnapshotId = context.Treasury?.Id,
                granTesoreriaStatus = context.Treasury?.Status,
                granHospitalariaSnapshotId = context.Hospitalaria?.Id,
                granHospitalariaStatus = context.Hospitalaria?.Status,
                ceremonyRightAmount = context.CeremonyRightAmount,
                ceremonyRightPaid = context.CeremonyRightPaid,
                ceremonyRightBalance = context.CeremonyRightBalance,
                advancementRuleId = context.Advancement?.RuleId,
                advancementRuleVersion = context.Advancement?.RuleVersion,
                advancementSeniorityRuleId = context.Advancement?.SeniorityRuleId,
                advancementRequiredMeetingAttendance = context.Advancement?.Minimums.MinimumMeetingAttendance,
                advancementRequiredInstructionAttendance = context.Advancement?.Minimums.MinimumInstructionAttendance,
                advancementRequiredWorkPapers = context.Advancement?.Minimums.MinimumWorkPapers,
                advancementMeetingAttendance = context.Advancement?.MeetingAttendance,
                advancementInstructionAttendance = context.Advancement?.InstructionAttendance,
                advancementCertifiedPaperCount = context.Advancement?.CertifiedPaperCount,
                advancementMeetingEvidenceIds = context.Advancement?.VerifiedMeetingAttendanceIds,
                advancementInstructionEvidenceIds = context.Advancement?.VerifiedInstructionAttendanceIds,
                advancementCertifiedPaperDocumentIds = context.Advancement?.CertifiedPaperDocumentIds,
                advancementGradeStart = context.Advancement?.GradeStart,
                advancementContinuityCertified = context.Advancement?.InstitutionalContinuityCertified,
                publicationRequiredDays = context.Publication?.RequiredDays,
                publicationCompletedDays = context.Publication?.CompletedDays,
                publicationId = context.Publication?.Id,
                publicationEvidence,
                publicationEvidenceStatus = context.Publication is null ? "not_applicable" :
                    publicationEvidence is null ? "legacy_not_recorded" :
                    publicationEvidence.SchemaVersion == 1 ? "frozen" : "invalid"
            });

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new
        {
            ceremony.Id,
            ceremony.Status,
            authorizedAtUtc,
            eligibility = ToEligibilityResponse(context)
        });
    }

    private static async Task<IResult> GetCandidatePortalAsync(
        PmgmDbContext db,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = await db.CandidatePublications
            .AsNoTracking()
            .Where(x =>
                x.Status == CeremonyCodes.PublicationStatus.Published &&
                x.PublishedFromUtc <= now &&
                (x.PublishedUntilUtc == null || x.PublishedUntilUtc >= now) &&
                x.CeremonyRequest.Status != CeremonyCodes.RequestStatus.Authorized &&
                x.CeremonyRequest.Status != CeremonyCodes.RequestStatus.Completed &&
                x.CeremonyRequest.Status != CeremonyCodes.RequestStatus.Rejected)
            .OrderBy(x => x.PublishedFromUtc)
            .Select(x => new
            {
                x.OrganizationId,
                x.Person.FirstNames,
                x.Person.LastNames,
                WorkshopName = x.Organization.Name,
                WorkshopNumber = x.Organization.Number,
                x.PublishedFromUtc,
                x.PublishedUntilUtc,
                x.RequiredDays,
                x.RuleCode,
                x.Status
            })
            .ToListAsync(cancellationToken);

        var visible = rows
            .Select(x => new CandidatePublicationPublicDto(
                DisplayName: $"{x.FirstNames} {x.LastNames}".Trim(),
                WorkshopName: x.WorkshopName,
                WorkshopNumber: x.WorkshopNumber,
                PublishedFromUtc: x.PublishedFromUtc,
                PublishedUntilUtc: x.PublishedUntilUtc,
                RequiredDays: x.RequiredDays,
                ElapsedDays: Math.Max(0, (int)Math.Floor((now - x.PublishedFromUtc).TotalDays)),
                ComplianceDateUtc: x.PublishedFromUtc.AddDays(x.RequiredDays),
                RuleCode: x.RuleCode,
                Status: x.Status))
            .ToList();

        return Results.Ok(new
        {
            culture = "es-CL",
            portal = "Insinuados en período de publicación",
            total = visible.Count,
            items = visible
        });
    }

    private static async Task<IResult> SetInitiationPublicationRuleAsync(
        InitiationPublicationRuleRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        CancellationToken cancellationToken)
    {
        var canManageRule = access.HasOrderScope(httpContext.User) &&
                            access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin);

        if (!canManageRule)
        {
            return Results.Forbid();
        }

        if (request.MinimumDays is < 1 or > 365)
        {
            return Results.BadRequest(new { message = "El plazo mínimo debe estar entre 1 y 365 días." });
        }

        var duplicate = await db.InstitutionalRuleSettings.AnyAsync(
            x => x.Code == CeremonyCodes.Rules.InitiationPublicationMinimumDays &&
                 x.EffectiveFrom == request.EffectiveFrom,
            cancellationToken);

        if (duplicate)
        {
            return Results.Conflict(new { message = "Ya existe una configuración con la misma fecha de vigencia." });
        }

        var previousOpenRule = await db.InstitutionalRuleSettings
            .Where(x => x.Code == CeremonyCodes.Rules.InitiationPublicationMinimumDays &&
                        x.Status == "active" &&
                        x.EffectiveFrom < request.EffectiveFrom &&
                        x.EffectiveTo == null)
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (previousOpenRule is not null)
        {
            previousOpenRule.EffectiveTo = request.EffectiveFrom.AddDays(-1);
        }

        var rule = new InstitutionalRuleSetting
        {
            Code = CeremonyCodes.Rules.InitiationPublicationMinimumDays,
            Value = request.MinimumDays.ToString(CultureInfo.InvariantCulture),
            EffectiveFrom = request.EffectiveFrom,
            Status = "active",
            SourceReference = request.SourceReference
        };

        db.InstitutionalRuleSettings.Add(rule);
        audit.Add(
            httpContext,
            "ceremony.rule.initiation_publication.versioned",
            nameof(InstitutionalRuleSetting),
            rule.Id.ToString(),
            null,
            AuditResults.Success,
            new
            {
                rule.Code,
                minimumDays = request.MinimumDays,
                rule.EffectiveFrom,
                rule.Status
            });

        await db.SaveChangesAsync(cancellationToken);

        return Results.Created("/api/ceremonias/reglas/publicacion-iniciacion", new
        {
            rule.Id,
            rule.Code,
            minimumDays = request.MinimumDays,
            rule.EffectiveFrom,
            rule.EffectiveTo,
            rule.Status,
            rule.SourceReference
        });
    }

    private static async Task<IResult> GetInitiationPublicationRuleAsync(
        DateOnly? asOf,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.HasOrderScope(httpContext.User) &&
            !access.HasRole(httpContext.User, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria))
        {
            return Results.Forbid();
        }

        var cutoff = asOf ?? ChileToday();
        var days = await GetMinimumPublicationDaysAsync(db, cutoff, cancellationToken);

        return Results.Ok(new
        {
            code = CeremonyCodes.Rules.InitiationPublicationMinimumDays,
            minimumDays = days,
            asOf = cutoff,
            defaultAppliedWhenNoRuleExists = DefaultInitiationPublicationDays
        });
    }

    private static async Task<EligibilityContext?> BuildEligibilityContextAsync(
        Guid requestId,
        PmgmDbContext db,
        LodgeManagementDbContext lodgeDb,
        DocumentManagementDbContext documentsDb,
        CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);

        if (ceremony is null)
        {
            return null;
        }

        var today = ChileToday();
        var now = DateTimeOffset.UtcNow;

        var internalAffairs = await db.CeremonyValidations
            .AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                        x.ValidationType == CeremonyCodes.ValidationType.InternalAffairs)
            .OrderByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var grandMaster = await db.CeremonyValidations
            .AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                        x.ValidationType == CeremonyCodes.ValidationType.GrandMaster)
            .OrderByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        // La consulta de elegibilidad y POST /autorizar deben compartir el último
        // resultado del balotaje; nunca asumir aprobación cuando no existe.
        var finalBallotStatus = ceremony.CeremonyType == CeremonyCodes.Type.Initiation
            ? await db.CeremonyValidations.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId &&
                            x.ValidationType == CeremonyCodes.ValidationType.CandidateFinalBallot)
                .OrderByDescending(x => x.RecordedAtUtc)
                .Select(x => x.Status)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var rePresentationReviewStatus = ceremony.CeremonyType == CeremonyCodes.Type.Initiation
            ? await db.CeremonyValidations.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId &&
                            x.ValidationType == CeremonyCodes.ValidationType.CandidateRepresentationReview)
                .OrderByDescending(x => x.RecordedAtUtc)
                .Select(x => x.Status).FirstOrDefaultAsync(cancellationToken)
            : null;

        var treasury = await db.FinancialRegularitySnapshots
            .AsNoTracking()
            .Where(x => x.OrganizationId == ceremony.OrganizationId &&
                        x.MemberId == null &&
                        x.Scope == TreasuryCodes.RegularityScope.Organization &&
                        x.AsOfDate <= today)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var hospitalaria = await db.HospitalariaRegularitySnapshots
            .AsNoTracking()
            .Where(x => x.OrganizationId == ceremony.OrganizationId && x.AsOfDate <= today)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var right = await GrandTreasuryTariff.ResolveCeremonyAsync(db, requestId, ceremony.OrganizationId, ceremony.CeremonyType, today, cancellationToken);
        var rightPaid = await db.CeremonyRightPayments.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.PaymentDate <= today)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var rightBalance = right is null ? 0m : Math.Max(0m, right.Value.Amount - rightPaid);

        CandidatePublicationSnapshot? publicationSnapshot = null;
        if (ceremony.CeremonyType == CeremonyCodes.Type.Initiation)
        {
            var publication = await db.CandidatePublications
                .AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId)
                .OrderByDescending(x => x.PublishedFromUtc)
                .FirstOrDefaultAsync(cancellationToken);

            if (publication is not null)
            {
                var validUntil = publication.PublishedUntilUtc is null || publication.PublishedUntilUtc > now
                    ? now
                    : publication.PublishedUntilUtc.Value;

                var completedDays = validUntil < publication.PublishedFromUtc
                    ? 0
                    : Math.Max(0, (int)Math.Floor((validUntil - publication.PublishedFromUtc).TotalDays));

                publicationSnapshot = new CandidatePublicationSnapshot(
                    publication.Id,
                    publication.Status,
                    publication.RequiredDays,
                    completedDays,
                    publication.RuleCode,
                    publication.PublishedFromUtc,
                    publication.PublishedUntilUtc);
            }
        }

        var evidence = publicationSnapshot is null
            ? null
            : new CandidatePublicationEvidence(
                publicationSnapshot.Id,
                publicationSnapshot.Status,
                publicationSnapshot.RequiredDays,
                publicationSnapshot.CompletedDays,
                publicationSnapshot.RuleCode);

        var advancement = ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation
            ? await AdvancementAuthorizationProjection.EvaluateAsync(
                ceremony, today, db, lodgeDb, documentsDb, cancellationToken)
            : null;

        async Task<string?> LatestReviewAsync(string type) => await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == type)
            .OrderByDescending(x => x.RecordedAtUtc).Select(x => x.Status).FirstOrDefaultAsync(cancellationToken);
        var treasuryReview = await LatestReviewAsync(CeremonyCodes.ValidationType.TreasuryReview);
        var hospitalariaReview = await LatestReviewAsync(CeremonyCodes.ValidationType.HospitalariaReview);

        IReadOnlyList<string>? missingAnnexes = null;
        if (ceremony.CeremonyType is CeremonyCodes.Type.Initiation or CeremonyCodes.Type.Affiliation or CeremonyCodes.Type.Incorporation)
        {
            var org = await db.Organizations.AsNoTracking().Where(x => x.Id == ceremony.OrganizationId)
                .Select(x => new { x.Country, x.OrienteCode }).SingleOrDefaultAsync(cancellationToken);
            var annexNotes = await db.CeremonyValidations.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == GrandSecretariat.CeremonyProtocolPolicy.AnnexValidationType)
                .OrderByDescending(x => x.RecordedAtUtc).Select(x => x.Notes).FirstOrDefaultAsync(cancellationToken);
            var uploaded = await db.CeremonyAnnexDocuments.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId).Select(x => x.AnnexCode).ToListAsync(cancellationToken);
            missingAnnexes = CeremonyRequiredAnnexes.MissingLabels(ceremony.CeremonyType, org?.Country, org?.OrienteCode, annexNotes, uploaded);
        }

        var graduateDues = ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation
            ? await GraduateDuesStandingReader.ReadAsync(db, ceremony.OrganizationId, ceremony.MemberId, today, cancellationToken)
            : null;

        var decision = CeremonyEligibilityPolicy.Evaluate(
            ceremony.CeremonyType,
            internalAffairs?.Status,
            treasury?.Status,
            hospitalaria?.Status,
            grandMaster?.Status,
            evidence,
            ceremonyRightPaid: !GrandTreasuryFeeSchedule.IsChargedCeremony(ceremony.CeremonyType) || (right is not null && rightBalance == 0m),
            advancement: advancement?.Decision,
            candidateFinalBallotStatus: finalBallotStatus,
            candidateRePresentationReviewStatus: rePresentationReviewStatus,
            requestStatus: ceremony.Status,
            missingAnnexes: missingAnnexes,
            treasuryReviewStatus: treasuryReview,
            hospitalariaReviewStatus: hospitalariaReview,
            requireDepartmentReviews: true,
            graduateDues: graduateDues);

        return new EligibilityContext(ceremony, internalAffairs, treasury, hospitalaria, grandMaster, publicationSnapshot,
            right?.Amount, right?.Currency, right?.SourceReference, rightPaid, rightBalance, decision, today, advancement);
    }

    private static object ToEligibilityResponse(EligibilityContext context) => new
    {
        requestId = context.Request.Id,
        context.Request.CeremonyType,
        context.Request.OrganizationId,
        requestStatus = context.Request.Status,
        evaluatedAsOf = context.AsOfDate,
        status = context.Decision.Status,
        canAuthorize = context.Decision.CanAuthorize,
        requirements = context.Decision.Requirements,
        advancement = context.Advancement,
        ceremonyRight = context.CeremonyRightAmount is null ? null : new
        {
            amount = context.CeremonyRightAmount,
            currency = context.CeremonyRightCurrency,
            paid = context.CeremonyRightPaid,
            balance = context.CeremonyRightBalance,
            source = context.CeremonyRightSourceReference
        },
        evidence = new
        {
            regimenInteriorValidationId = context.InternalAffairs?.Id,
            treasurySnapshotId = context.Treasury?.Id,
            hospitalariaSnapshotId = context.Hospitalaria?.Id,
            granMaestriaValidationId = context.GrandMaster?.Id,
            publication = context.Publication
        }
    };

    private static void AddFrozenValidation(
        PmgmDbContext db,
        Guid requestId,
        string type,
        Guid sourceId,
        DateOnly asOfDate,
        string notes)
    {
        db.CeremonyValidations.Add(new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = type,
            Status = CeremonyCodes.ValidationStatus.Approved,
            AsOfDate = asOfDate,
            SourceReference = sourceId.ToString(),
            Notes = notes
        });
    }

    private static async Task<int> GetMinimumPublicationDaysAsync(
        PmgmDbContext db,
        DateOnly asOf,
        CancellationToken cancellationToken)
    {
        var rule = await db.InstitutionalRuleSettings
            .AsNoTracking()
            .Where(x => x.Code == CeremonyCodes.Rules.InitiationPublicationMinimumDays &&
                        x.Status == "active" &&
                        x.EffectiveFrom <= asOf &&
                        (x.EffectiveTo == null || x.EffectiveTo >= asOf))
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        return rule is not null &&
               int.TryParse(rule.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var configuredDays) &&
               configuredDays > 0
            ? configuredDays
            : DefaultInitiationPublicationDays;
    }

    private static bool IsCeremonyTypeValid(string value)
        => value is CeremonyCodes.Type.Initiation or CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation;

    private static bool IsDecisionStatusValid(string value)
        => value is CeremonyCodes.ValidationStatus.Approved
            or CeremonyCodes.ValidationStatus.Observed
            or CeremonyCodes.ValidationStatus.Rejected
            or CeremonyCodes.ValidationStatus.ExceptionApproved;

    private static DateOnly ChileToday()
    {
        var chileNow = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago");
        return DateOnly.FromDateTime(chileNow.DateTime);
    }

    private sealed record EligibilityContext(
        CeremonyRequest Request,
        CeremonyValidation? InternalAffairs,
        FinancialRegularitySnapshot? Treasury,
        HospitalariaRegularitySnapshot? Hospitalaria,
        CeremonyValidation? GrandMaster,
        CandidatePublicationSnapshot? Publication,
        decimal? CeremonyRightAmount,
        string? CeremonyRightCurrency,
        string? CeremonyRightSourceReference,
        decimal CeremonyRightPaid,
        decimal CeremonyRightBalance,
        CeremonyEligibilityDecision Decision,
        DateOnly AsOfDate,
        AdvancementAuthorizationSnapshot? Advancement);

    private sealed record CandidatePublicationSnapshot(
        Guid Id,
        string Status,
        int RequiredDays,
        int CompletedDays,
        string RuleCode,
        DateTimeOffset PublishedFromUtc,
        DateTimeOffset? PublishedUntilUtc);

    private sealed record NotificationDispatchResult(int Recipients, int Created);
}

public sealed record CreateCeremonyRequest(
    Guid OrganizationId,
    string CeremonyType,
    Guid? MemberId,
    Guid? CandidatePersonId,
    DateOnly? ProposedDate,
    string? Notes,
    bool RejectionCausesRemedied = false,
    string? RePresentationSourceReference = null,
    bool Draft = false,
    string? LodgeAgreementReference = null,
    DateOnly? ChamberApprovalDate = null,
    int? PresentMasters = null,
    int? VotesInFavor = null,
    int? VotesAgainst = null);

public sealed record RecordCeremonyRightPaymentRequest(
    decimal Amount,
    string PaymentMethod,
    DateOnly PaymentDate,
    string? Reference,
    string? IdempotencyKey);

public sealed record CeremonyValidationRequest(
    string Status,
    string? SourceReference,
    string? Notes);

public sealed record CandidatePublicationReviewRequest(
    string Decision,
    string? SourceReference,
    string? Notes);

public sealed record RegisterInitiationRequest(DateOnly CeremonyDate, string MinuteReference);

public sealed record InitiationPublicationRuleRequest(
    int MinimumDays,
    DateOnly EffectiveFrom,
    string? SourceReference);
