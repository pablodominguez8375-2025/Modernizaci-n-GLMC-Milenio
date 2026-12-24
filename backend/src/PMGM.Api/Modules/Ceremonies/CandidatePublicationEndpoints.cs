using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.CandidateIntake;

namespace PMGM.Api.Modules.Ceremonies;

public static class CandidatePublicationEndpoints
{
    public static IEndpointRouteBuilder MapCandidatePublicationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/candidate-publications")
            .WithTags("Portal de Insinuados")
            .RequireAuthorization();

        group.MapGet("/active", GetActivePublicationsAsync);
        return endpoints;
    }

    private static async Task<IResult> GetActivePublicationsAsync(
        PmgmDbContext db,
        CandidateIntakeDbContext intakeDb,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        var rows = await db.CandidatePublications
            .AsNoTracking()
            .Where(x =>
                x.Status == CeremonyCodes.PublicationStatus.Published &&
                x.PublishedFromUtc <= now &&
                (x.PublishedUntilUtc == null || x.PublishedUntilUtc >= now) &&
                // La ficha desaparece cuando la solicitud de iniciación ya fue autorizada, realizada o rechazada.
                x.CeremonyRequest.Status != CeremonyCodes.RequestStatus.Authorized &&
                x.CeremonyRequest.Status != CeremonyCodes.RequestStatus.Completed &&
                x.CeremonyRequest.Status != CeremonyCodes.RequestStatus.Rejected)
            .OrderBy(x => x.PublishedFromUtc)
            .Select(x => new
            {
                x.Id,
                x.CeremonyRequestId,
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

        var requestIds = rows.Select(x => x.CeremonyRequestId).ToArray();
        var profiles = await intakeDb.CandidateIntakeProfiles
            .AsNoTracking()
            .Where(x => requestIds.Contains(x.CeremonyRequestId))
            .Select(x => new { x.CeremonyRequestId, HasPhoto = x.PhotoVersionId != null, x.City })
            .ToListAsync(cancellationToken);
        var hasPhotoByRequestId = profiles.Where(x => x.HasPhoto).Select(x => x.CeremonyRequestId).ToHashSet();
        var communeByRequestId = profiles.Where(x => !string.IsNullOrWhiteSpace(x.City))
            .ToDictionary(x => x.CeremonyRequestId, x => x.City!.Trim());
        var originByRequestId = await db.CeremonyRequests.AsNoTracking()
            .Where(x => requestIds.Contains(x.Id) && x.CandidateOriginKind != null)
            .ToDictionaryAsync(x => x.Id, x => x.CandidateOriginKind!, cancellationToken);
        var frozen = await CandidatePublicationEvidenceStore.ReadAsync(db, rows.Select(x => x.Id), cancellationToken);

        var items = rows.Select(x => new CandidatePublicationPublicDto(
                DisplayName: $"{x.FirstNames} {x.LastNames}".Trim(),
                WorkshopName: x.WorkshopName,
                WorkshopNumber: x.WorkshopNumber,
                PublishedFromUtc: x.PublishedFromUtc,
                PublishedUntilUtc: x.PublishedUntilUtc,
                RequiredDays: x.RequiredDays,
                ElapsedDays: Math.Max(0, (int)Math.Floor((now - x.PublishedFromUtc).TotalDays)),
                ComplianceDateUtc: x.PublishedFromUtc.AddDays(x.RequiredDays),
                RuleCode: x.RuleCode,
                Status: x.Status,
                PhotoUrl: (frozen.TryGetValue(x.Id, out var evidence)
                    ? evidence.PhotoVersionId is not null : hasPhotoByRequestId.Contains(x.CeremonyRequestId))
                    ? $"/api/candidate-publications/{x.Id:D}/photo"
                    : null,
                Commune: communeByRequestId.GetValueOrDefault(x.CeremonyRequestId),
                OriginKind: originByRequestId.GetValueOrDefault(x.CeremonyRequestId)))
            .ToList();

        return Results.Ok(new
        {
            culture = "es-CL",
            portal = "Insinuados en período de publicación",
            total = items.Count,
            items
        });
    }
}
