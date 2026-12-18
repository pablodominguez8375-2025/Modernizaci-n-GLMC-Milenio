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
        group.MapPost("/{requestId:guid}/anexos", RegisterAnnexesAsync);
        group.MapPost("/{requestId:guid}/anexos/verificar", VerifyAnnexesAsync);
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

        var dispensationStatus = await db.AdvancementDispensationCases.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId).OrderByDescending(x => x.SubmittedAtUtc)
            .Select(x => x.Status).FirstOrDefaultAsync(ct) ?? "not_requested";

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
                granMaestria = ValidationDto(latest, CeremonyCodes.ValidationType.GrandMaster)
            },
            dispensation = new
            {
                status = dispensationStatus,
                note = "La dispensa del art. 3.4 se tramita en el flujo avance/dispensa (Cámara de Maestros y Régimen Interior)."
            },
            canIssuePlancha = CanIssue(latest, annexResult.All(x => !x.Required || x.present))
        });
    }

    private static async Task<IResult> VerifyAnnexesAsync(
        Guid requestId, ProtocolAnnexVerificationRequest request, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.HasOrderScope(http.User) ||
            !access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GranSecretaria))
            return Results.Forbid();

        var ceremony = await db.CeremonyRequests.AsNoTracking()
            .Include(x => x.Organization).SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyProtocolPolicy.Applies(ceremony.CeremonyType))
            return Results.BadRequest(new { message = "El protocolo aplica sólo a Aumento de Salario y Exaltación." });
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed)
            return Results.Conflict(new { message = "Los anexos no se pueden verificar después de autorizar o realizar la ceremonia." });

        var latest = await db.CeremonyValidations.AsNoTracking()
            .Where(x => x.CeremonyRequestId == requestId &&
                        x.ValidationType == CeremonyProtocolPolicy.AnnexValidationType)
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(ct);
        if (latest is null)
            return Results.Conflict(new { message = "La Secretaría del Taller aún no ha registrado los anexos." });

        var annexes = CeremonyProtocolPolicy.Parse(latest.Notes);
        var required = CeremonyProtocolPolicy.RequiredAnnexes(ceremony.Organization.Country, ceremony.Organization.OrienteCode);
        var complete = required.All(x => !x.Required || (annexes.TryGetValue(x.Code, out var state) && state.Present));
        if (request.Approved && !complete)
            return Results.Conflict(new { message = "No se puede aprobar el protocolo mientras existan anexos obligatorios faltantes." });

        var verification = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = CeremonyProtocolPolicy.AnnexValidationType,
            Status = request.Approved ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Observed,
            AsOfDate = ChileToday(),
            SourceReference = "gran-secretaria-protocolo-2026",
            Notes = latest.Notes
        };
        db.CeremonyValidations.Add(verification);
        // El auditor descarta «Notes»: el motivo de la verificación se conserva en un registro propio (visible en el historial de revisión).
        if (!string.IsNullOrWhiteSpace(request.Notes))
            db.CeremonyValidations.Add(new CeremonyValidation
            {
                CeremonyRequestId = requestId,
                ValidationType = CeremonyReviewDecisionPolicy.ReviewNoteValidationType,
                Status = request.Approved ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Observed,
                AsOfDate = ChileToday(),
                SourceReference = request.Approved ? "annexes_verified" : "annexes_observed",
                Notes = request.Notes.Trim()
            });
        audit.Add(http, "ceremony.protocol.annexes.verified", nameof(CeremonyValidation),
            verification.Id.ToString(), ceremony.OrganizationId, request.Approved ? AuditResults.Success : AuditResults.Observed,
            new { requestId, approved = request.Approved, notes = request.Notes?.Trim(), complete });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { verification.Id, verification.ValidationType, verification.Status, complete });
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
        if (ceremony.Status is CeremonyCodes.RequestStatus.Authorized or CeremonyCodes.RequestStatus.Completed or CeremonyCodes.RequestStatus.Rejected)
            return Results.Conflict(new { message = "Los anexos no se pueden modificar después de autorizar, realizar o rechazar la solicitud." });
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

    private static object? ValidationDto(Dictionary<string, CeremonyValidation> latest, string type)
        => latest.TryGetValue(type, out var x)
            ? new { x.Status, x.AsOfDate, x.SourceReference, x.Notes, x.RecordedAtUtc }
            : null;

    public static bool CanIssue(Dictionary<string, CeremonyValidation> latest, bool annexesComplete)
        => latest.TryGetValue(CeremonyCodes.ValidationType.InternalAffairs, out var ri) && Approved(ri.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.Treasury, out var gt) && Approved(gt.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.Hospitalaria, out var gh) && Approved(gh.Status) &&
           latest.TryGetValue(CeremonyCodes.ValidationType.GrandMaster, out var gm) && gm.Status == CeremonyCodes.ValidationStatus.Approved &&
           latest.TryGetValue(CeremonyProtocolPolicy.AnnexValidationType, out var annexes) && annexes.Status == CeremonyCodes.ValidationStatus.Approved &&
           annexesComplete;

    private static bool Approved(string status) => status is CeremonyCodes.ValidationStatus.Approved or CeremonyCodes.ValidationStatus.ExceptionApproved;
    private static DateOnly ChileToday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
}

public sealed record ProtocolAnnexSubmission(IReadOnlyList<ProtocolAnnexState> Annexes);
public sealed record ProtocolAnnexVerificationRequest(bool Approved, string? Notes);
