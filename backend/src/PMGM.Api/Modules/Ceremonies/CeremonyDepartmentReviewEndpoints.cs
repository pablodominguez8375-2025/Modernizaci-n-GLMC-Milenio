using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Notifications;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Decisión humana de Gran Tesorería y Gran Hospitalaria sobre una solicitud de ceremonia.
/// Corrección u observación devuelve la solicitud al Taller (estado Observada); nunca la cierra:
/// sólo Gran Secretaría rechaza de forma definitiva.
/// </summary>
public static class CeremonyDepartmentReviewEndpoints
{
    public const string Validate = "validate";
    public const string RequestCorrection = "request_correction";
    public const string Reject = "reject";

    public sealed record DepartmentDecisionRequest(string Decision, string? Notes);

    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/solicitudes/{requestId:guid}/validaciones/gran-tesoreria",
            (Guid requestId, DepartmentDecisionRequest request, HttpContext http, PmgmDbContext db,
                IInstitutionalAccessService access, IAuditService audit,
                IInstitutionalNotificationService notifications, CancellationToken ct) =>
                RecordAsync(requestId, request, http, db, access, audit, notifications, CeremonyCodes.ValidationType.TreasuryReview,
                    InstitutionalRoles.GranTesoreria, "Gran Tesorería", ct));
        group.MapPost("/solicitudes/{requestId:guid}/validaciones/gran-hospitalaria",
            (Guid requestId, DepartmentDecisionRequest request, HttpContext http, PmgmDbContext db,
                IInstitutionalAccessService access, IAuditService audit,
                IInstitutionalNotificationService notifications, CancellationToken ct) =>
                RecordAsync(requestId, request, http, db, access, audit, notifications, CeremonyCodes.ValidationType.HospitalariaReview,
                    InstitutionalRoles.GranHospitalaria, "Gran Hospitalaria", ct));
    }

    /// <summary>Estado de validación que resulta de la decisión; null si la decisión no existe.</summary>
    public static string? StatusFor(string? decision) => decision?.Trim().ToLowerInvariant() switch
    {
        Validate => CeremonyCodes.ValidationStatus.Approved,
        RequestCorrection or Reject => CeremonyCodes.ValidationStatus.Observed,
        _ => null
    };

    private static async Task<IResult> RecordAsync(
        Guid requestId, DepartmentDecisionRequest request, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, IInstitutionalNotificationService notifications,
        string validationType, string role,
        string departmentName, CancellationToken ct)
    {
        if (!access.HasOrderScope(http.User) || !access.HasRole(http.User, InstitutionalRoles.GranLogiaAdmin, role))
            return Results.Forbid();
        var status = StatusFor(request.Decision);
        if (status is null)
            return Results.BadRequest(new { message = "La decisión debe ser validar, solicitar corrección o rechazar." });
        var decision = request.Decision.Trim().ToLowerInvariant();
        var notes = request.Notes?.Trim();
        if (decision != Validate && string.IsNullOrWhiteSpace(notes))
            return Results.BadRequest(new { message = "Indique el motivo para que el Taller sepa qué corregir." });
        if (notes is { Length: > 2000 })
            return Results.BadRequest(new { message = "El motivo no puede superar 2000 caracteres." });

        var ceremony = await db.CeremonyRequests.SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return Results.NotFound();
        if (!CeremonyAuthorizationStatePolicy.CanAttemptAuthorization(ceremony.Status))
            return Results.Conflict(new { code = CeremonyAuthorizationStatePolicy.RequirementCode,
                message = $"No se puede registrar la revisión de {departmentName} en un expediente cerrado.",
                requestStatus = ceremony.Status });

        var validation = new CeremonyValidation
        {
            CeremonyRequestId = requestId,
            ValidationType = validationType,
            Status = status,
            AsOfDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime),
            SourceReference = decision,
            Notes = notes
        };
        db.CeremonyValidations.Add(validation);
        // La corrección o el rechazo del departamento devuelve la solicitud al Taller; no la cierra.
        if (status != CeremonyCodes.ValidationStatus.Approved)
            ceremony.Status = CeremonyAuthorizationStatePolicy.AfterUnmetRequirements(ceremony.Status);
        audit.Add(http, "ceremony.department_review.recorded", nameof(CeremonyValidation), validation.Id.ToString(),
            ceremony.OrganizationId, AuditResults.Success,
            new { validationType, decision, validation.Status, requestStatus = ceremony.Status });
        await db.SaveChangesAsync(ct);

        var returned = status != CeremonyCodes.ValidationStatus.Approved;
        var noticesCreated = 0;
        if (returned)
        {
            var workshop = await db.Organizations.AsNoTracking().Where(x => x.Id == ceremony.OrganizationId)
                .Select(x => x.Name).SingleOrDefaultAsync(ct) ?? "Taller";
            var info = new CeremonyDepartmentNotices.CeremonyRequestInfo(
                ceremony.Id, ceremony.OrganizationId, ceremony.CeremonyType, workshop, validation.Id.ToString("N"));
            noticesCreated = await CeremonyDepartmentNotices.TryAsync(http, "devolución al Taller", () =>
                CeremonyDepartmentNotices.NotifyReturnedToLodgeAsync(db, notifications, info, departmentName,
                    notes!, http.TraceIdentifier, validation.Id.ToString("N"), ct));
        }
        return Results.Ok(new { validation.Id, requestId, validation.ValidationType, validation.Status,
            decision, requestStatus = ceremony.Status, returnedToLodge = returned, noticesCreated });
    }
}
