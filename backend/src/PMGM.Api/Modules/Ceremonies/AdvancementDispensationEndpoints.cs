using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Dispensa del Art. 3.4: la declara el Taller en texto plano y la resuelve Régimen Interior. El trámite antiguo con Tenida, acta,
/// nómina y ratificación del Venerable se retiró (26-12-2026); aquí solo se leen y resuelven los casos que ya existían.
/// </summary>
public static class AdvancementDispensationEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/solicitudes/{requestId:guid}/avance/dispensa", GetAsync);
        group.MapPost("/solicitudes/{requestId:guid}/avance/dispensa/resolver", ResolveAsync);
        AdvancementDispensationDeclarations.Map(group);
    }

    private static string Label(string code) => code switch
    {
        AdvancementDispensationReductionPolicy.SeniorityMonths => "Permanencia en el grado (meses)",
        AdvancementRequirementCodes.MeetingAttendance => "Asistencia a Tenidas",
        AdvancementRequirementCodes.InstructionAttendance => "Asistencia a Cámaras de Instrucción",
        AdvancementRequirementCodes.WorkPapers => "Trabajos",
        _ => code
    };

    /// <summary>Qué requisitos se dispensan y cuánto: queda escrito en el expediente y se muestra a quien lo revisa.</summary>
    private static IReadOnlyList<object> DispensedSummary(string reductionsJson)
        => (JsonSerializer.Deserialize<List<AdvancementDispensationReduction>>(reductionsJson) ?? [])
            .Where(x => x.AuthorizedReduction > 0)
            .Select(x => (object)new { requirementCode = x.RequirementCode, label = Label(x.RequirementCode), reduction = x.AuthorizedReduction })
            .ToList();

    private static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
        DateTimeOffset.UtcNow, "America/Santiago").DateTime);
    private static string? Actor(HttpContext context) => context.User.FindFirst("sub")?.Value ??
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.Identity?.Name;

    private static async Task<IResult> GetAsync(Guid requestId, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId) &&
            !access.CanEvaluateCeremonies(http.User)) return Results.Forbid();
        var row = await db.AdvancementDispensationCases.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId, ct);
        http.Response.Headers.CacheControl = "private, no-store";
        if (row is null) return Results.Ok(new { requestId, status = "not_requested" });
        if (AdvancementDispensationDeclarations.Read(row) is { } plain)
            return Results.Ok(new { requestId, row.Id, row.Status, plainText = true, instance = plain.Instance, actaNumber = plain.ActaNumber,
                approvalDate = plain.ApprovalDate, types = plain.Types, text = row.Foundation,
                row.SubmittedAtUtc, row.ResolvedAtUtc, row.ResolutionReference, row.ResolutionNotes });
        return Results.Ok(new {
            requestId, row.Id, row.Foundation, row.MeetingId, row.FullMinuteId, row.BallotId,
            row.EligibleCount, row.PositiveCount, row.NegativeCount, row.Status, row.RatifiedAtUtc,
            reductions = JsonSerializer.Deserialize<List<AdvancementDispensationReduction>>(row.ReductionsJson),
            dispensed = DispensedSummary(row.ReductionsJson),
            row.SubmittedAtUtc, row.ResolvedAtUtc, row.ResolutionReference, row.ResolutionNotes
        });
    }

    private static async Task<IResult> ResolveAsync(Guid requestId, DispensationResolution input,
        HttpContext http, PmgmDbContext db, LodgeManagementDbContext lodgeDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanValidateCeremonyInternalAffairs(http.User)) return Results.Forbid();
        var actor = Actor(http);
        if (string.IsNullOrWhiteSpace(actor)) return Results.Forbid();
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        var row = await db.AdvancementDispensationCases.SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId, ct);
        if (ceremony is null || row is null) return Results.NotFound();
        // Los casos del trámite antiguo (Tenida, acta y ratificación del Venerable) ya no se crean; los que existan se resuelven aquí.
        if (row.Status is not (AdvancementDispensationCaseStatuses.CouncilApproved or AdvancementDispensationCaseStatuses.AwaitingVenerable))
            return Results.Conflict(new { message = "La resolución es inmutable." });
        if (row.SubmittedBySubject == actor) return Results.Forbid();
        var reference = input.ResolutionReference?.Trim();
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 500 ||
            input.ResolutionNotes is { Length: > 2000 })
            return Results.BadRequest(new { message = "La resolución requiere referencia formal y observaciones válidas." });
        // La dispensa en texto plano no tiene evidencia del sistema que recalcular: Régimen Interior la revisa contra el formulario.
        if (input.Approved && !AdvancementDispensationDeclarations.IsPlain(row))
        {
            var asOf = Today();
            var codes = new[] { AdvancementRulePolicy.CodeFor(ceremony.CeremonyType)!,
                AdvancementSeniorityRulePolicy.CodeFor(ceremony.CeremonyType)! };
            var rules = await db.InstitutionalRuleSettings.AsNoTracking().Where(x =>
                codes.Contains(x.Code) && x.Status == "active" && x.EffectiveFrom <= asOf &&
                (x.EffectiveTo == null || x.EffectiveTo >= asOf)).ToListAsync(ct);
            var countRule = AdvancementRulePolicy.Resolve(ceremony.CeremonyType, asOf, rules);
            var seniorityRule = AdvancementSeniorityRulePolicy.Resolve(ceremony.CeremonyType, asOf, rules);
            var attendance = ceremony.MemberId is null ? null : await AdvancementAttendanceProjection.GetAsync(
                ceremony.OrganizationId, ceremony.MemberId.Value, ceremony.CeremonyType, asOf, db, lodgeDb, ct);
            if (countRule is null || seniorityRule is null || attendance?.Status != "ready" ||
                attendance.Snapshot is null || ceremony.MemberId is null)
                return Results.Conflict(new { message = "La evidencia vigente no permite aprobar la dispensa." });
            var chronology = await AdvancementSeniorityProjection.GetAsync(ceremony.MemberId.Value,
                attendance.Snapshot.GradeStartDate, asOf, db, ct);
            var check = await AdvancementDispensationEvidenceService.ValidateAsync(row, ceremony, asOf,
                countRule, seniorityRule, attendance.Snapshot, chronology, db, lodgeDb, ct);
            if (!check.Valid) return Results.Conflict(new { message = check.Reason });
        }
        row.Status = input.Approved ? AdvancementDispensationCaseStatuses.Approved : AdvancementDispensationCaseStatuses.Rejected;
        row.ResolvedBySubject = actor; row.ResolvedAtUtc = DateTimeOffset.UtcNow;
        row.ResolutionReference = reference; row.ResolutionNotes = input.ResolutionNotes?.Trim();
        audit.Add(http, "ceremony.advancement.dispensation.resolved",
            nameof(AdvancementDispensationCase), row.Id.ToString(), row.OrganizationId,
            AuditResults.Success, new { requestId, row.Status, row.ResolutionReference, row.ResolvedAtUtc });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { row.Id, row.Status, row.ResolvedAtUtc });
    }
}

public sealed record DispensationResolution(bool Approved, string ResolutionReference, string? ResolutionNotes);
