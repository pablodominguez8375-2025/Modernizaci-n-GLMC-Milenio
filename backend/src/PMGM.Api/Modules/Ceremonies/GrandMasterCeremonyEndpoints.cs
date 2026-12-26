using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Treasury;

namespace PMGM.Api.Modules.Ceremonies;

public static class GrandMasterCeremonyEndpoints
{
    public static IEndpointRouteBuilder MapGrandMasterCeremonyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/ceremonias")
            .WithTags("Ceremonias - Gran Maestría")
            .RequireAuthorization();

        group.MapPost("/solicitudes/{requestId:guid}/validaciones/gran-maestria", SetGrandMasterValidationAsync);
        group.MapGet("/solicitudes/{requestId:guid}/validaciones/gran-maestria", GetGrandMasterValidationAsync);
        group.MapGet("/solicitudes/{requestId:guid}/matriz-habilitacion", GetAuthorizationMatrixAsync);
        return endpoints;
    }

    private static async Task<IResult> SetGrandMasterValidationAsync(
        Guid requestId,
        GrandMasterValidationRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        IAuditService audit,
        Notifications.IInstitutionalNotificationService notifications,
        CancellationToken cancellationToken)
    {
        if (!access.CanProvideGrandMasterApproval(httpContext.User)) return Results.Forbid();

        if (request.Status is not CeremonyCodes.ValidationStatus.Approved
            and not CeremonyCodes.ValidationStatus.Observed
            and not CeremonyCodes.ValidationStatus.Rejected)
            return Results.BadRequest(new { message = "Estado de visto bueno de Gran Maestría no válido." });

        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyAuthorizationStatePolicy.CanAttemptAuthorization(ceremony.Status))
            return Results.Conflict(new { code = CeremonyAuthorizationStatePolicy.RequirementCode,
                message = "No se pueden agregar vistos buenos de Gran Maestría a un expediente cerrado.",
                requestStatus = ceremony.Status });

        var validation = new CeremonyValidation
        {
            CeremonyRequestId = ceremony.Id,
            ValidationType = CeremonyCodes.ValidationType.GrandMaster,
            Status = request.Status,
            AsOfDate = ChileToday(),
            SourceReference = request.SourceReference,
            Notes = request.Notes
        };

        db.CeremonyValidations.Add(validation);
        // Observar o rechazar devuelve la solicitud al Taller; solo Gran Secretaría rechaza de forma definitiva.
        var returned = request.Status != CeremonyCodes.ValidationStatus.Approved;
        if (returned) ceremony.Status = CeremonyAuthorizationStatePolicy.AfterUnmetRequirements(ceremony.Status);
        audit.Add(
            httpContext,
            "ceremony.grand_master_validation.recorded",
            nameof(CeremonyValidation),
            validation.Id.ToString(),
            ceremony.OrganizationId,
            request.Status == CeremonyCodes.ValidationStatus.Approved ? AuditResults.Success : AuditResults.Rejected,
            new { validation.Status, validation.AsOfDate, validation.SourceReference });

        await db.SaveChangesAsync(cancellationToken);
        var noticesCreated = returned
            ? await CeremonyDepartmentNotices.NotifyLodgeOfReturnAsync(httpContext, db, notifications,
                new(ceremony.Id, ceremony.OrganizationId, ceremony.CeremonyType), "Gran Maestría",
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
            validation.RecordedAtUtc,
            requestStatus = ceremony.Status,
            returnedToLodge = returned,
            noticesCreated
        });
    }

    private static async Task<IResult> GetGrandMasterValidationAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (!access.CanEvaluateCeremonies(httpContext.User) && !access.CanReadOrganization(httpContext.User, ceremony.OrganizationId))
            return Results.Forbid();

        var validation = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyCodes.ValidationType.GrandMaster)
            .OrderByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (validation is null)
            return Results.Ok(new
            {
                requestId,
                validationType = CeremonyCodes.ValidationType.GrandMaster,
                status = CeremonyCodes.ValidationStatus.Pending,
                canAuthorize = false
            });

        return Results.Ok(new
        {
            requestId,
            validation.Id,
            validation.ValidationType,
            validation.Status,
            validation.AsOfDate,
            validation.SourceReference,
            validation.Notes,
            validation.RecordedAtUtc,
            canAuthorize = GrandMasterCeremonyAuthorizationPolicy.CanAuthorize(validation.Status)
        });
    }

    private static async Task<IResult> GetAuthorizationMatrixAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext db,
        LodgeManagementDbContext lodgeDb,
        DocumentManagementDbContext documentsDb,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();

        if (!access.CanEvaluateCeremonies(httpContext.User) &&
            !(ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation
                ? access.CanManageLodgeSecretariat(httpContext.User, ceremony.OrganizationId)
                : access.CanReadOrganization(httpContext.User, ceremony.OrganizationId)))
            return Results.Forbid();

        var today = ChileToday();
        var now = DateTimeOffset.UtcNow;

        var internalAffairs = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyCodes.ValidationType.InternalAffairs)
            .OrderByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var grandMaster = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyCodes.ValidationType.GrandMaster)
            .OrderByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var treasury = await db.FinancialRegularitySnapshots.AsNoTracking()
            .Where(x => x.OrganizationId == ceremony.OrganizationId &&
                        x.MemberId == null &&
                        x.Scope == TreasuryCodes.RegularityScope.Organization &&
                        x.AsOfDate <= today)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var hospitalaria = await db.HospitalariaRegularitySnapshots.AsNoTracking()
            .Where(x => x.OrganizationId == ceremony.OrganizationId && x.AsOfDate <= today)
            .OrderByDescending(x => x.AsOfDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        CandidatePublicationEvidence? publicationEvidence = null;
        Guid? publicationId = null;
        if (ceremony.CeremonyType == CeremonyCodes.Type.Initiation)
        {
            var publication = await db.CandidatePublications.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId)
                .OrderByDescending(x => x.PublishedFromUtc)
                .FirstOrDefaultAsync(cancellationToken);

            if (publication is not null)
            {
                publicationId = publication.Id;
                var validUntil = publication.PublishedUntilUtc is null || publication.PublishedUntilUtc > now
                    ? now
                    : publication.PublishedUntilUtc.Value;
                var completedDays = validUntil < publication.PublishedFromUtc
                    ? 0
                    : Math.Max(0, (int)Math.Floor((validUntil - publication.PublishedFromUtc).TotalDays));

                publicationEvidence = new CandidatePublicationEvidence(
                    publication.Id,
                    publication.Status,
                    publication.RequiredDays,
                    completedDays,
                    publication.RuleCode);
            }
        }

        var advancement = ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation
            ? await AdvancementAuthorizationProjection.EvaluateAsync(
                ceremony, today, db, lodgeDb, documentsDb, cancellationToken)
            : null;
        var tariff = await GrandTreasuryTariff.ResolveCeremonyAsync(
            db, requestId, ceremony.OrganizationId, ceremony.CeremonyType, today, cancellationToken);
        var paid = await db.CeremonyRightPayments.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.PaymentDate <= today)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var rightPaid = !GrandTreasuryFeeSchedule.IsChargedCeremony(ceremony.CeremonyType) ||
            (tariff is not null && paid >= tariff.Value.Amount);
        // El endpoint de matriz utiliza la misma política que GET /elegibilidad,
        // la bandeja y POST /autorizar. Sin duplicar requisitos.
        CeremonyValidation? finalBallot = null;
        if (ceremony.CeremonyType == CeremonyCodes.Type.Initiation)
        {
            finalBallot = await db.CeremonyValidations.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyCodes.ValidationType.CandidateFinalBallot)
                .OrderByDescending(x => x.RecordedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var rePresentationReviewStatus = ceremony.CeremonyType == CeremonyCodes.Type.Initiation
            ? await db.CeremonyValidations.AsNoTracking()
                .Where(x => x.CeremonyRequestId == requestId &&
                            x.ValidationType == CeremonyCodes.ValidationType.CandidateRepresentationReview)
                .OrderByDescending(x => x.RecordedAtUtc)
                .Select(x => x.Status).FirstOrDefaultAsync(cancellationToken)
            : null;

        var graduateDues = ceremony.CeremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation
            ? await GraduateDuesStandingReader.ReadAsync(db, ceremony.OrganizationId, ceremony.MemberId, today, cancellationToken)
            : null;

        var decision = CeremonyEligibilityPolicy.Evaluate(
            ceremony.CeremonyType,
            internalAffairs?.Status,
            treasury?.Status,
            hospitalaria?.Status,
            grandMaster?.Status,
            publicationEvidence,
            ceremonyRightPaid: rightPaid,
            advancement: advancement?.Decision,
            candidateFinalBallotStatus: finalBallot?.Status,
            candidateRePresentationReviewStatus: rePresentationReviewStatus,
            requestStatus: ceremony.Status,
            graduateDues: graduateDues);

        var requirements = decision.Requirements;
        var overall = decision.Status;

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new
        {
            requestId,
            ceremony.CeremonyType,
            ceremony.OrganizationId,
            requestStatus = ceremony.Status,
            evaluatedAsOf = today,
            advancement,
            status = overall,
            canAuthorize = overall == "complies",
            requirements,
            evidence = new
            {
                regimenInteriorValidationId = internalAffairs?.Id,
                treasurySnapshotId = treasury?.Id,
                hospitalariaSnapshotId = hospitalaria?.Id,
                granMaestriaValidationId = grandMaster?.Id,
                publicationId,
                finalBallotValidationId = finalBallot?.Id
            }
        });
    }

    private static DateOnly ChileToday()
    {
        var chileNow = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago");
        return DateOnly.FromDateTime(chileNow.DateTime);
    }
}

public sealed record GrandMasterValidationRequest(string Status, string? SourceReference, string? Notes);

public static class GrandMasterCeremonyAuthorizationPolicy
{
    public static bool CanAuthorize(string? status)
        => string.Equals(status, CeremonyCodes.ValidationStatus.Approved, StringComparison.OrdinalIgnoreCase);
}
