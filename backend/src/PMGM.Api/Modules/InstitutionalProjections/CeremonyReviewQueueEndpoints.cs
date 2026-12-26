using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Hospitalaria.Entities;
using PMGM.Api.Modules.Treasury;
using PMGM.Api.Modules.Treasury.Entities;

namespace PMGM.Api.Modules.InstitutionalProjections;

public static class CeremonyReviewQueueEndpoints
{
    public static IEndpointRouteBuilder MapCeremonyReviewQueueEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/institutional/ceremonias/bandeja", GetQueueAsync)
            .WithTags("Proyecciones institucionales")
            .RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> GetQueueAsync(
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var user = httpContext.User;
        // El Gran Tesorero revisa ceremonias (la sesión le abre el menú «Ceremonias»); la bandeja debe aceptarlo igual (16-dic-2026).
        var orderReviewer = access.CanEvaluateCeremonies(user) || access.CanReviewCeremoniesAsGrandTreasury(user);
        var workshopReviewer = access.HasRole(user, InstitutionalRoles.TallerAdmin, InstitutionalRoles.TallerSecretaria);

        if (!orderReviewer && !workshopReviewer)
        {
            return Results.Forbid();
        }

        var scopedOrganizationIds = user.Claims
            .Where(x => x.Type == InstitutionalClaims.Organization)
            .Select(x => Guid.TryParse(x.Value, out var id) ? id : Guid.Empty)
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToArray();

        if (!orderReviewer && scopedOrganizationIds.Length == 0)
        {
            return Results.Forbid();
        }

        // Los borradores de la Secretaría del Taller no llegan a Gran Secretaría hasta que se envían.
        var ceremonyQuery = db.CeremonyRequests.AsNoTracking()
            .Where(x => x.Status != CeremonyCodes.RequestStatus.Draft || scopedOrganizationIds.Contains(x.OrganizationId));
        if (!orderReviewer)
        {
            ceremonyQuery = ceremonyQuery.Where(x => scopedOrganizationIds.Contains(x.OrganizationId));
        }

        var ceremonies = await ceremonyQuery
            .OrderBy(x => x.ProposedDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new CeremonyQueueRow(
                x.Id,
                x.OrganizationId,
                x.Organization.Name,
                x.Organization.Number,
                x.CeremonyType,
                x.ProposedDate,
                x.Status,
                x.CandidatePerson != null
                    ? (x.CandidatePerson.FirstNames + " " + x.CandidatePerson.LastNames).Trim()
                    : x.Member != null
                        ? (x.Member.Person.FirstNames + " " + x.Member.Person.LastNames).Trim()
                        : "Persona no asociada",
                x.CreatedAtUtc,
                x.MemberId))
            .Take(500)
            .ToListAsync(cancellationToken);

        ceremonies = ceremonies
            .Where(x => access.CanReviewCeremonies(user, x.OrganizationId))
            .ToList();

        if (ceremonies.Count == 0)
        {
            httpContext.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(new CeremonyReviewQueueResponse(0, []));
        }

        var requestIds = ceremonies.Select(x => x.Id).ToArray();
        var organizationIds = ceremonies.Select(x => x.OrganizationId).Distinct().ToArray();
        var today = ChileToday();
        var now = DateTimeOffset.UtcNow;

        var internalAffairsRows = await db.CeremonyValidations
            .AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId) &&
                        x.ValidationType == CeremonyCodes.ValidationType.InternalAffairs)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.Status, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);

        var internalAffairsByRequest = internalAffairsRows
            .GroupBy(x => x.CeremonyRequestId)
            .ToDictionary(x => x.Key, x => x.First().Status);

        var grandMasterRows = await db.CeremonyValidations
            .AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId) &&
                        x.ValidationType == CeremonyCodes.ValidationType.GrandMaster)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.Status, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);

        var grandMasterByRequest = grandMasterRows
            .GroupBy(x => x.CeremonyRequestId)
            .ToDictionary(x => x.Key, x => x.First().Status);

        // Última decisión por expediente: misma fuente que la consulta de elegibilidad
        // y el autorizador (evita mostrar un botón habilitado antes del balotaje).
        var finalBallotRows = await db.CeremonyValidations
            .AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId) &&
                        x.ValidationType == CeremonyCodes.ValidationType.CandidateFinalBallot)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.Status, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);

        var finalBallotByRequest = finalBallotRows
            .GroupBy(x => x.CeremonyRequestId)
            .ToDictionary(x => x.Key, x => x.First().Status);

        var rePresentationRows = await db.CeremonyValidations.AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId) &&
                        x.ValidationType == CeremonyCodes.ValidationType.CandidateRepresentationReview)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.Status, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);
        var rePresentationByRequest = rePresentationRows
            .GroupBy(x => x.CeremonyRequestId)
            .ToDictionary(x => x.Key, x => x.First().Status);

        // Decisión humana de Tesorería/Hospitalaria (última por expediente) y anexos de iniciación: misma fuente que /autorizar.
        var reviewRows = await db.CeremonyValidations.AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId) &&
                        (x.ValidationType == CeremonyCodes.ValidationType.TreasuryReview ||
                         x.ValidationType == CeremonyCodes.ValidationType.HospitalariaReview))
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.ValidationType, x.Status })
            .ToListAsync(cancellationToken);
        var reviewByRequest = reviewRows
            .GroupBy(x => (x.CeremonyRequestId, x.ValidationType))
            .ToDictionary(x => x.Key, x => x.First().Status);

        var initiationIds = ceremonies.Where(x => x.CeremonyType is CeremonyCodes.Type.Initiation or CeremonyCodes.Type.Affiliation or CeremonyCodes.Type.Incorporation).Select(x => x.Id).ToArray();
        var annexNoteRows = await db.CeremonyValidations.AsNoTracking()
            .Where(x => initiationIds.Contains(x.CeremonyRequestId) &&
                        x.ValidationType == PMGM.Api.Modules.GrandSecretariat.CeremonyProtocolPolicy.AnnexValidationType)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.CeremonyRequestId, x.Notes }).ToListAsync(cancellationToken);
        var annexNotesByRequest = annexNoteRows.GroupBy(x => x.CeremonyRequestId).ToDictionary(x => x.Key, x => x.First().Notes);
        var annexFileRows = await db.CeremonyAnnexDocuments.AsNoTracking()
            .Where(x => initiationIds.Contains(x.CeremonyRequestId))
            .Select(x => new { x.CeremonyRequestId, x.AnnexCode }).ToListAsync(cancellationToken);
        var annexFilesByRequest = annexFileRows.GroupBy(x => x.CeremonyRequestId)
            .ToDictionary(x => x.Key, x => (IReadOnlyCollection<string>)x.Select(y => y.AnnexCode).ToList());
        var orgLocations = await db.Organizations.AsNoTracking().Where(x => organizationIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Country, x.OrienteCode }).ToListAsync(cancellationToken);
        var orgLocationById = orgLocations.ToDictionary(x => x.Id);

        var treasuryRows = await db.FinancialRegularitySnapshots
            .AsNoTracking()
            .Where(x => organizationIds.Contains(x.OrganizationId) &&
                        x.MemberId == null &&
                        x.Scope == TreasuryCodes.RegularityScope.Organization &&
                        x.AsOfDate <= today)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.OrganizationId, x.Status, x.AsOfDate, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);

        var treasuryByOrganization = treasuryRows
            .GroupBy(x => x.OrganizationId)
            .ToDictionary(x => x.Key, x => x.First().Status);

        var hospitalariaRows = await db.HospitalariaRegularitySnapshots
            .AsNoTracking()
            .Where(x => organizationIds.Contains(x.OrganizationId) && x.AsOfDate <= today)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.OrganizationId, x.Status, x.AsOfDate, x.RecordedAtUtc })
            .ToListAsync(cancellationToken);

        var hospitalariaByOrganization = hospitalariaRows
            .GroupBy(x => x.OrganizationId)
            .ToDictionary(x => x.Key, x => x.First().Status);

        var publicationRows = await db.CandidatePublications
            .AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId))
            .OrderByDescending(x => x.PublishedFromUtc)
            .Select(x => new CandidatePublicationRow(
                x.CeremonyRequestId,
                x.Status,
                x.RequiredDays,
                x.RuleCode,
                x.PublishedFromUtc,
                x.PublishedUntilUtc))
            .ToListAsync(cancellationToken);

        var publicationByRequest = publicationRows
            .GroupBy(x => x.CeremonyRequestId)
            .ToDictionary(x => x.Key, x => x.First());

        var rightPaymentRows = await db.CeremonyRightPayments.AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId) && x.PaymentDate <= today)
            .GroupBy(x => x.CeremonyRequestId)
            .Select(x => new { CeremonyRequestId = x.Key, Paid = x.Sum(y => y.Amount) })
            .ToListAsync(cancellationToken);
        var rightPaidByRequest = rightPaymentRows.ToDictionary(x => x.CeremonyRequestId, x => x.Paid);

        var rights = new Dictionary<Guid, TariffResolution?>();
        foreach (var ceremony in ceremonies)
            rights[ceremony.Id] = await GrandTreasuryTariff.ResolveCeremonyAsync(db, ceremony.Id, ceremony.OrganizationId, ceremony.CeremonyType, today, cancellationToken);

        // Reglamento Art. 3.2 a: en Aumento y Exaltación el graduante debe estar a plomo con el Tesoro del Taller (misma regla que /autorizar).
        var duesByRequest = new Dictionary<Guid, GraduateDuesStanding>();
        foreach (var ceremony in ceremonies.Where(x => x.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation))
            duesByRequest[ceremony.Id] = await GraduateDuesStandingReader.ReadAsync(db, ceremony.OrganizationId, ceremony.MemberId, today, cancellationToken);

        var items = ceremonies.Select(ceremony =>
        {
            internalAffairsByRequest.TryGetValue(ceremony.Id, out var regimenStatus);
            grandMasterByRequest.TryGetValue(ceremony.Id, out var grandMasterStatus);
            finalBallotByRequest.TryGetValue(ceremony.Id, out var finalBallotStatus);
            rePresentationByRequest.TryGetValue(ceremony.Id, out var rePresentationStatus);
            treasuryByOrganization.TryGetValue(ceremony.OrganizationId, out var treasuryStatus);
            hospitalariaByOrganization.TryGetValue(ceremony.OrganizationId, out var hospitalariaStatus);
            publicationByRequest.TryGetValue(ceremony.Id, out var publication);
            rightPaidByRequest.TryGetValue(ceremony.Id, out var rightPaid);
            var right = rights[ceremony.Id];
            var rightBalance = right is null ? 0m : Math.Max(0m, right.Value.Amount - rightPaid);

            CandidatePublicationEvidence? publicationEvidence = null;
            CeremonyQueuePublicationDto? publicationProjection = null;
            if (ceremony.CeremonyType == CeremonyCodes.Type.Initiation && publication is not null)
            {
                var effectiveEnd = publication.PublishedUntilUtc is null || publication.PublishedUntilUtc > now
                    ? now
                    : publication.PublishedUntilUtc.Value;
                var completedDays = effectiveEnd < publication.PublishedFromUtc
                    ? 0
                    : Math.Max(0, (int)Math.Floor((effectiveEnd - publication.PublishedFromUtc).TotalDays));

                publicationEvidence = new CandidatePublicationEvidence(
                    Guid.Empty,
                    publication.Status,
                    publication.RequiredDays,
                    completedDays,
                    publication.RuleCode);

                publicationProjection = new CeremonyQueuePublicationDto(
                    publication.Status,
                    publication.RequiredDays,
                    completedDays,
                    publication.PublishedFromUtc,
                    publication.PublishedUntilUtc);
            }

            var decision = CeremonyEligibilityPolicy.Evaluate(
                ceremony.CeremonyType,
                regimenStatus,
                treasuryStatus,
                hospitalariaStatus,
                grandMasterStatus,
                publicationEvidence,
                ceremonyRightPaid: !GrandTreasuryFeeSchedule.IsChargedCeremony(ceremony.CeremonyType) || (right is not null && rightBalance == 0m),
                candidateFinalBallotStatus: finalBallotStatus,
                candidateRePresentationReviewStatus: rePresentationStatus,
                requestStatus: ceremony.Status,
                missingAnnexes: CeremonyRequiredAnnexes.MissingLabels(
                    ceremony.CeremonyType,
                    orgLocationById.GetValueOrDefault(ceremony.OrganizationId)?.Country,
                    orgLocationById.GetValueOrDefault(ceremony.OrganizationId)?.OrienteCode,
                    annexNotesByRequest.GetValueOrDefault(ceremony.Id),
                    annexFilesByRequest.GetValueOrDefault(ceremony.Id) ?? []),
                treasuryReviewStatus: reviewByRequest.GetValueOrDefault((ceremony.Id, CeremonyCodes.ValidationType.TreasuryReview)),
                hospitalariaReviewStatus: reviewByRequest.GetValueOrDefault((ceremony.Id, CeremonyCodes.ValidationType.HospitalariaReview)),
                requireDepartmentReviews: true,
                graduateDues: duesByRequest.GetValueOrDefault(ceremony.Id));

            var isFinal = !CeremonyAuthorizationStatePolicy.CanAttemptAuthorization(ceremony.Status);
            var activePublication = publication is not null &&
                                    publication.Status == CeremonyCodes.PublicationStatus.Published &&
                                    publication.PublishedFromUtc <= now &&
                                    (publication.PublishedUntilUtc == null || publication.PublishedUntilUtc >= now);

            var actions = new CeremonyQueueActionsDto(
                CanValidateInternalAffairs: !isFinal && access.CanValidateCeremonyInternalAffairs(user),
                CanReviewTreasury: !isFinal && access.HasOrderScope(user) &&
                    access.HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranTesoreria),
                CanReviewHospitalaria: !isFinal && access.HasOrderScope(user) &&
                    access.HasRole(user, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranHospitalaria),
                CanPublishCandidate: !isFinal &&
                                     ceremony.CeremonyType == CeremonyCodes.Type.Initiation &&
                                     !activePublication &&
                                     access.CanManageCandidatePublications(user, ceremony.OrganizationId),
                // La capacidad depende del rol; la elegibilidad real se revalida en POST /autorizar.
                // El botón sigue deshabilitado en UI mientras canAuthorize sea false.
                CanAuthorize: !isFinal && decision.CanAuthorize && access.CanAuthorizeCeremonies(user),
                CanAuthorizeAfterLiveReview: !isFinal &&
                    ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation &&
                    access.CanAuthorizeCeremonies(user),
                CanSubmitAdvancementEvidence: !isFinal &&
                    ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation &&
                    access.CanManageLodgeSecretariat(user, ceremony.OrganizationId),
                CanReviewAdvancementEvidence: !isFinal &&
                    ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation &&
                    access.CanValidateCeremonyInternalAffairs(user));

            var eligibility = new CeremonyQueueEligibilityDto(
                decision.Status,
                decision.CanAuthorize,
                decision.Requirements
                    .Select(x => new CeremonyQueueRequirementDto(x.Code, x.Name, x.Status, x.Reason))
                    .ToList(),
                publicationProjection,
                right is null ? null : new CeremonyRightDto(right.Value.Amount, right.Value.Currency, rightPaid, rightBalance,
                    right.Value.SourceReference));

            return new CeremonyReviewQueueItemDto(
                ceremony.Id,
                ceremony.OrganizationId,
                ceremony.OrganizationName,
                ceremony.OrganizationNumber,
                ceremony.CeremonyType,
                ceremony.SubjectDisplayName,
                ceremony.ProposedDate,
                ceremony.Status,
                eligibility,
                actions,
                ceremony.CreatedAtUtc);
        }).ToList();

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new CeremonyReviewQueueResponse(items.Count, items));
    }

    private static DateOnly ChileToday()
    {
        var chileNow = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago");
        return DateOnly.FromDateTime(chileNow.DateTime);
    }

    private sealed record CeremonyQueueRow(
        Guid Id,
        Guid OrganizationId,
        string OrganizationName,
        string? OrganizationNumber,
        string CeremonyType,
        DateOnly? ProposedDate,
        string Status,
        string SubjectDisplayName,
        DateTimeOffset CreatedAtUtc,
        Guid? MemberId);

    private sealed record CandidatePublicationRow(
        Guid CeremonyRequestId,
        string Status,
        int RequiredDays,
        string RuleCode,
        DateTimeOffset PublishedFromUtc,
        DateTimeOffset? PublishedUntilUtc);
}

public sealed record CeremonyReviewQueueItemDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    string? OrganizationNumber,
    string CeremonyType,
    string SubjectDisplayName,
    DateOnly? ProposedDate,
    string Status,
    CeremonyQueueEligibilityDto Eligibility,
    CeremonyQueueActionsDto Actions,
    DateTimeOffset CreatedAtUtc);

public sealed record CeremonyQueueEligibilityDto(
    string Status,
    bool CanAuthorize,
    IReadOnlyList<CeremonyQueueRequirementDto> Requirements,
    CeremonyQueuePublicationDto? Publication,
    CeremonyRightDto? CeremonyRight);

public sealed record CeremonyRightDto(decimal Amount, string Currency, decimal Paid, decimal Balance, string Source);

public sealed record CeremonyQueueRequirementDto(
    string Code,
    string Name,
    string Status,
    string Reason);

public sealed record CeremonyQueuePublicationDto(
    string Status,
    int RequiredDays,
    int CompletedDays,
    DateTimeOffset PublishedFromUtc,
    DateTimeOffset? PublishedUntilUtc);

public sealed record CeremonyQueueActionsDto(
    bool CanValidateInternalAffairs,
    bool CanPublishCandidate,
    bool CanAuthorize,
    bool CanAuthorizeAfterLiveReview = false,
    bool CanSubmitAdvancementEvidence = false,
    bool CanReviewAdvancementEvidence = false,
    bool CanReviewTreasury = false,
    bool CanReviewHospitalaria = false);

public sealed record CeremonyReviewQueueResponse(
    int Total,
    IReadOnlyList<CeremonyReviewQueueItemDto> Items);
