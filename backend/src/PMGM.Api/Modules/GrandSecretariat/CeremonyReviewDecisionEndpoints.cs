using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.GrandSecretariat;

public static class CeremonyReviewDecisionEndpoints
{
    public static IEndpointRouteBuilder MapCeremonyReviewDecisionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gran-secretaria/ceremonias")
            .WithTags("Gran Secretaría — Ceremonias")
            .RequireAuthorization();

        group.MapGet("/{requestId:guid}/historial-revision", GetHistoryAsync);
        group.MapPost("/{requestId:guid}/revision", ReviewAsync);
        return endpoints;
    }

    private static async Task<IResult> ReviewAsync(
        Guid requestId,
        CeremonyReviewDecisionRequest request,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.HasOrderScope(httpContext.User) ||
            !access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria))
            return Results.Forbid();

        var decision = request.Decision?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(decision) || !CeremonyReviewDecisionPolicy.IsAllowedDecision(decision))
            return Results.BadRequest(new { message = "La decisión debe ser observe, request_antecedents o reject." });

        var notes = request.Notes?.Trim();
        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 2000)
            return Results.BadRequest(new { message = "Debe indicar el motivo o los antecedentes solicitados, con un máximo de 2.000 caracteres." });

        var ceremony = await db.CeremonyRequests
            .SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyReviewDecisionPolicy.IsSupportedCeremony(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "Esta revisión sólo aplica a Aumento de Salario y Exaltación." });
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed)
            return Results.Conflict(new { message = "La solicitud ya fue autorizada o realizada y no admite una nueva observación." });
        if (ceremony.Status is not (CeremonyCodes.RequestStatus.UnderReview or CeremonyCodes.RequestStatus.Eligible or CeremonyCodes.RequestStatus.Observed))
            return Results.Conflict(new { message = "La revisión de Gran Secretaría sólo admite solicitudes en revisión, elegibles u observadas." });
        if (ceremony.Status == CeremonyCodes.RequestStatus.Rejected)
            return Results.Conflict(new { message = "La solicitud ya fue rechazada y no puede reabrirse desde esta revisión." });

        var previousStatus = ceremony.Status;
        ceremony.Status = CeremonyReviewDecisionPolicy.ResultingStatus(decision);
        var action = CeremonyReviewDecisionPolicy.AuditAction(decision);
        db.CeremonyValidations.Add(new CeremonyValidation
        {
            CeremonyRequestId = ceremony.Id,
            ValidationType = CeremonyReviewDecisionPolicy.ReviewNoteValidationType,
            Status = decision == CeremonyReviewDecisionPolicy.Reject ? CeremonyCodes.ValidationStatus.Rejected : CeremonyCodes.ValidationStatus.Observed,
            AsOfDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime),
            SourceReference = decision,
            Notes = notes
        });
        db.AuditEvents.Add(AuditEventFactory.Create(
            httpContext,
            action,
            nameof(CeremonyRequest),
            ceremony.Id.ToString(),
            ceremony.OrganizationId,
            decision == CeremonyReviewDecisionPolicy.Reject ? AuditResults.Rejected : AuditResults.Observed,
            new
            {
                decision,
                noteRecorded = true,
                previousStatus,
                resultingStatus = ceremony.Status,
                ceremony.CeremonyType
            }));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new
        {
            ceremony.Id,
            ceremony.CeremonyType,
            ceremony.Status,
            decision,
            notes
        });
    }

    private static async Task<IResult> GetHistoryAsync(
        Guid requestId,
        HttpContext httpContext,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.HasOrderScope(httpContext.User) ||
            !access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria))
            return Results.Forbid();

        var exists = await db.CeremonyRequests.AsNoTracking().AnyAsync(x => x.Id == requestId, cancellationToken);
        if (!exists) return Results.NotFound();

        var history = await db.AuditEvents.AsNoTracking()
            .Where(x => x.EntityType == nameof(CeremonyRequest) &&
                        x.EntityId == requestId.ToString() &&
                        (x.Action == "grand_secretariat.ceremony.observed" ||
                         x.Action == "grand_secretariat.ceremony.antecedents_requested" ||
                         x.Action == "grand_secretariat.ceremony.rejected" ||
                         x.Action == "grand_secretariat.ceremony.resubmitted"))
            .OrderByDescending(x => x.OccurredAtUtc)
            .Select(x => new
            {
                x.Id,
                x.Action,
                x.OccurredAtUtc,
                x.ActorDisplayName,
                x.Result,
                x.MetadataJson
            })
            .ToListAsync(cancellationToken);

        var notes = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyReviewDecisionPolicy.ReviewNoteValidationType)
            .OrderByDescending(x => x.RecordedAtUtc)
            .Select(x => new { x.SourceReference, x.Status, x.Notes, x.RecordedAtUtc }).ToListAsync(cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { total = history.Count, items = history, notes });
    }
}

public sealed record CeremonyReviewDecisionRequest(string? Decision, string? Notes);
