using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.CandidateIntake;

/// <summary>
/// Corrección del inicio de la publicación del insinuado (Sponsor, 31-12-2026): antes de la salida a producción hay expedientes cuyos plazos de
/// publicación deben cumplirse. Pueden corregirla el Máster y la Gran Secretaría, con motivo obligatorio; la auditoría conserva la fecha anterior y la nueva.
/// </summary>
public static class CandidatePublicationStartCorrectionEndpoints
{
    private const int MaxDaysBack = 365;

    public static void Map(RouteGroupBuilder group)
        => group.MapPut("/solicitudes/{requestId:guid}/publicacion/inicio", CorrectAsync);

    private static async Task<IResult> CorrectAsync(
        Guid requestId, CorrectPublicationStartRequest input,
        HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit,
        CancellationToken ct)
    {
        if (!access.IsPlatformSuperAdmin(http.User) && !access.CanManageGrandSecretariat(http.User))
            return Results.Forbid();

        var reason = input.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length is < 10 or > 500 || reason.Any(char.IsControl))
            return Results.BadRequest(new
            {
                code = "PUBLICATION_START_REASON_REQUIRED",
                message = "Indique el motivo de la corrección, de 10 a 500 caracteres, sin caracteres de control."
            });

        var actor = http.User.FindFirstValue("sub") ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actor)) return Results.Forbid();

        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone));
        if (input.NewStartDate > today)
            return Results.BadRequest(new { code = "PUBLICATION_START_IN_FUTURE", message = "La nueva fecha de inicio no puede ser posterior a hoy." });
        if (input.NewStartDate < today.AddDays(-MaxDaysBack))
            return Results.BadRequest(new { code = "PUBLICATION_START_TOO_OLD", message = $"La nueva fecha de inicio no puede ser anterior a {MaxDaysBack} días." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({requestId.ToString()}, 0))", ct);

        var ceremony = await db.CeremonyRequests
            .SingleOrDefaultAsync(x => x.Id == requestId && x.CeremonyType == CeremonyCodes.Type.Initiation, ct);
        if (ceremony is null) return Results.NotFound();
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed or CeremonyCodes.RequestStatus.Rejected)
            return Results.Conflict(new { code = "PUBLICATION_CASE_CLOSED", message = "El expediente cerrado no admite corregir la publicación." });

        var publication = await db.CandidatePublications
            .Where(x => x.CeremonyRequestId == requestId &&
                        (x.Status == CeremonyCodes.PublicationStatus.Published || x.Status == CeremonyCodes.PublicationStatus.Completed))
            .OrderByDescending(x => x.PublishedFromUtc)
            .FirstOrDefaultAsync(ct);
        if (publication is null)
            return Results.NotFound(new { code = "PUBLICATION_NOT_FOUND", message = "El expediente no tiene una publicación vigente que corregir." });

        var newStartUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(input.NewStartDate.ToDateTime(TimeOnly.MinValue), zone), TimeSpan.Zero);
        if (publication.PublishedUntilUtc is { } until && newStartUtc >= until)
            return Results.BadRequest(new { code = "PUBLICATION_START_AFTER_END", message = "La nueva fecha de inicio debe ser anterior al término de la publicación." });

        var previous = publication.PublishedFromUtc;
        if (previous == newStartUtc)
            return Results.Ok(new { ceremonyRequestId = requestId, publicationId = publication.Id, unchanged = true, startDate = input.NewStartDate });

        publication.PublishedFromUtc = newStartUtc;
        audit.Add(http, "candidate.publication.start_corrected", nameof(CandidatePublication), publication.Id.ToString("D"),
            ceremony.OrganizationId, AuditResults.Success,
            new
            {
                ceremonyRequestId = requestId,
                previousStartUtc = previous,
                newStartUtc,
                previousStartDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(previous, zone).DateTime),
                newStartDate = input.NewStartDate,
                reason
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        http.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { ceremonyRequestId = requestId, publicationId = publication.Id, unchanged = false, startDate = input.NewStartDate });
    }
}

public sealed record CorrectPublicationStartRequest(DateOnly NewStartDate, string? Reason);
