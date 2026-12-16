using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.GrandSecretariat;

public static class CeremonyProtocolEndpoints
{
    public static IEndpointRouteBuilder MapCeremonyProtocolEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gran-secretaria/ceremonias")
            .WithTags("Gran Secretaría — Protocolo ceremonial")
            .RequireAuthorization();

        group.MapGet("/{requestId:guid}/protocolo", GetProtocolAsync);
        group.MapPost("/{requestId:guid}/vistos-buenos", RecordInstitutionalReviewAsync);
        group.MapPost("/{requestId:guid}/anexos", RegisterAnnexesAsync);
        group.MapPost("/{requestId:guid}/dispensa", ResolveDispensationAsync);
        return endpoints;
    }

    private static async Task<IResult> GetProtocolAsync(
        Guid requestId, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!access.HasOrderScope(http.User) ||
            !access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria,
                InstitutionalRoles.RegimenInterior, InstitutionalRoles.GranTesoreria,
                InstitutionalRoles.GranHospitalaria, InstitutionalRoles.GranMaestria))
            return Results.Forbid();

        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization)
            .SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.Applies(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica sólo a Aumento de Salario y Exaltación." });

        var validations = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                (x.ValidationType == CeremonyCodes.ValidationType.InternalAffairs ||
                 x.ValidationType == CeremonyCodes.ValidationType.Treasury ||
                 x.ValidationType == CeremonyCodes.ValidationType.Hospitalaria ||
                 x.ValidationType == CeremonyCodes.ValidationType.GrandMaster ||
                 x.ValidationType == "lodge_dispensation" ||
                 x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType))
            .OrderByDescending(x => x.RecordedAtUtc)
            .ToListAsync(ct);

        var latest = validations.GroupBy(x => x.ValidationType)
            .ToDictionary(x => x.Key, x => x.First());
        var annexes = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode);
        var supplied = latest.TryGetValue(CeremonyProtocolPolicy.AnnexValidationType, out var annexValidation)
            ? CeremonyProtocolPolicy.Parse(annexValidation.Notes) : new Dictionary<string, ProtocolAnnexState>();
        var annexResult = annexes.Select(x => new
        {
            x.Code, x.Label, x.Required, x.Condition,
            present = supplied.TryGetValue(x.Code, out var item) && item.Present,
            reference = supplied.TryGetValue(x.Code, out item) ? item.Reference : null
        }).ToList();

        http.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new
        {
            requestId,
            ceremony.CeremonyType,
            ceremony.Status,
            recipients = new[] { "regimen_interior", "gran_tesoreria", "gran_hospitalaria" },
            annexes = annexResult,
            missingAnnexes = annexResult.Where(x => x.Required && !x.present).Select(x => x.Code).ToArray(),
            approvals = new
            {
                regimenInterior = ValidationDto(latest, CeremonyCodes.ValidationType.InternalAffairs),
                granTesoreria = ValidationDto(latest, CeremonyCodes.ValidationType.Treasury),
                granHospitalaria = ValidationDto(latest, CeremonyCodes.ValidationType.Hospitalaria),
                granMaestria = ValidationDto(latest, CeremonyCodes.ValidationType.GrandMaster),
                lodgeDispensation = ValidationDto(latest, "lodge_dispensation")
            },
            canIssuePlancha = CanIssue(latest, annexResult.All(x => !x.Required || x.present))
        });
    }

    private static async Task<IResult> RecordInstitutionalReviewAsync(
        Guid requestId, InstitutionalReviewRequest request, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.Applies(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica sólo a Aumento de Salario y Exaltación." });

        var area = request.Area?.Trim().ToLowerInvariant();
        var allowed = area switch
        {
            "gran_tesoreria" => access.HasOrderScope(http.User) && access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranTesoreria),
            "gran_hospitalaria" => access.HasOrderScope(http.User) && access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranHospitalaria),
            _ => false
        };
        if (!allowed) return Results.Forbid();
        if (request.Status is not (CeremonyCodes.ValidationStatus.Approved or CeremonyCodes.ValidationStatus.Observed or CeremonyCodes.ValidationStatus.Rejected))
            return Results.BadRequest(new { message = "El visto bueno debe ser aprobado, observado o rechazado." });
        if (string.IsNullOrWhiteSpace(request.SourceReference) || request.SourceReference.Trim().Length > 500)
            return Results.BadRequest(new { message = "El protocolo exige referencia documental." });
        if (request.Notes is { Length: > 2000 }) return Results.BadRequest(new { message = "Las observaciones no pueden superar 2.000 caracteres." });

        var validationType = area == "gran_tesoreria" ? CeremonyCodes.ValidationType.Treasury : CeremonyCodes.ValidationType.Hospitalaria;
        var validation = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = validationType,
            Status = request.Status,
            AsOfDate = ChileToday(),
            SourceReference = request.SourceReference.Trim(),
            Notes = request.Notes?.Trim()
        };
        db.CeremonyValidations.Add(validation);
        audit.Add(http, "ceremony.protocol.institutional_review.recorded", nameof(CeremonyValidation),
            validation.Id.ToString(), ceremony.OrganizationId, AuditResults.Success,
            new { requestId, area, validation.Status, recipients = new[] { "gran_secretaria", "regimen_interior", "gran_tesoreria", "gran_hospitalaria" } });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { validation.Id, validation.ValidationType, validation.Status, validation.SourceReference });
    }

    private static async Task<IResult> RegisterAnnexesAsync(
        Guid requestId, ProtocolAnnexSubmission request, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.Applies(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica sólo a Aumento de Salario y Exaltación." });
        if (!access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId)) return Results.Forbid();
        if (request.Annexes is null || request.Annexes.Count == 0)
            return Results.BadRequest(new { message = "Debe informar el estado de los anexos del protocolo." });

        var allowed = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode)
            .Select(x => x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var annexes = request.Annexes
            .Where(x => !string.IsNullOrWhiteSpace(x.Code))
            .Select(x => new ProtocolAnnexState(x.Code.Trim(), x.Present, x.Reference?.Trim()))
            .ToList();
        if (annexes.Count != annexes.Select(x => x.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count() ||
            annexes.Any(x => !allowed.Contains(x.Code) || x.Reference is { Length: > 500 }))
            return Results.BadRequest(new { message = "La lista de anexos contiene códigos repetidos, desconocidos o referencias inválidas." });

        var existing = await db.CeremonyValidations
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType)
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(ct);
        var validation = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyProtocolPolicy.AnnexValidationType,
            Status = CeremonyCodes.ValidationStatus.Pending,
            AsOfDate = ChileToday(),
            SourceReference = "protocolo-ceremonias-2026",
            Notes = JsonSerializer.Serialize(annexes)
        };
        db.CeremonyValidations.Add(validation);
        audit.Add(http, "ceremony.protocol.annexes.registered", nameof(CeremonyValidation),
            validation.Id.ToString(), ceremony.OrganizationId, AuditResults.Success,
            new { requestId, replacedValidationId = existing?.Id, annexCodes = annexes.Select(x => x.Code).ToArray() });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { validation.Id, validation.ValidationType, annexes });
    }

    private static async Task<IResult> ResolveDispensationAsync(
        Guid requestId, DispensationProtocolResolution request, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.HasOrderScope(http.User) ||
            !access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria))
            return Results.Forbid();
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.Applies(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "La dispensa sólo aplica a Aumento de Salario y Exaltación." });
        var validation = await db.CeremonyValidations
            .Where(x => x.CeremonyRequestId == requestId && x.ValidationType == "lodge_dispensation")
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(ct);
        if (validation is null) return Results.Conflict(new { message = "No existe una dispensa declarada por el Taller." });
        if (validation.Status != CeremonyCodes.ValidationStatus.Pending)
            return Results.Conflict(new { message = "La resolución de la dispensa ya fue registrada." });
        if (request.ReductionPercent is < 0 or > 50)
            return Results.BadRequest(new { message = "La reducción de la dispensa no puede superar el 50 %." });
        if (string.IsNullOrWhiteSpace(request.Reference) || request.Reference.Trim().Length > 500)
            return Results.BadRequest(new { message = "La resolución requiere referencia formal." });
        if (request.Notes is { Length: > 2000 }) return Results.BadRequest(new { message = "Las observaciones no pueden superar 2.000 caracteres." });

        validation.Status = request.Approved ? CeremonyCodes.ValidationStatus.ExceptionApproved : CeremonyCodes.ValidationStatus.Observed;
        validation.SourceReference = request.Reference.Trim();
        validation.Notes = $"Reducción autorizada: {request.ReductionPercent} %. {request.Notes?.Trim()}".Trim();
        audit.Add(http, "ceremony.protocol.dispensation.resolved", nameof(CeremonyValidation), validation.Id.ToString(),
            ceremony.OrganizationId, AuditResults.Success,
            new { requestId, validation.Status, request.ReductionPercent, validation.SourceReference });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { validation.Id, validation.Status, validation.SourceReference, validation.Notes });
    }

    private static object? ValidationDto(Dictionary<string, CeremonyValidation> latest, string type)
        => latest.TryGetValue(type, out var x)
            ? new { x.Status, x.AsOfDate, x.SourceReference, x.Notes, x.RecordedAtUtc }
            : null;

    public static bool CanIssue(Dictionary<string, CeremonyValidation> latest, bool annexesComplete)
        => latest.TryGetValue(CeremonyCodes.ValidationType.InternalAffairs, out var ri) && Approved(ri.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.Treasury, out var gt) && Approved(gt.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.Hospitalaria, out var gh) && Approved(gh.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.GrandMaster, out var gm) && gm.Status == CeremonyCodes.ValidationStatus.Approved &&
           annexesComplete;

    private static bool Approved(string status) => status is CeremonyCodes.ValidationStatus.Approved or CeremonyCodes.ValidationStatus.ExceptionApproved;
    private static DateOnly ChileToday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
}

public sealed record InstitutionalReviewRequest(string? Area, string Status, string SourceReference, string? Notes);
public sealed record ProtocolAnnexSubmission(IReadOnlyList<ProtocolAnnexState> Annexes);
public sealed record DispensationProtocolResolution(bool Approved, int ReductionPercent, string Reference, string? Notes);
