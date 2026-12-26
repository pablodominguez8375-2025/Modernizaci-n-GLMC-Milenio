using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Admissions.Entities;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Ceremonies;

namespace PMGM.Api.Modules.Admissions;

/// <summary>
/// Residual controls from historical PR #116, adapted to the current dev model.
/// Decisions are recorded in the existing admission_decisions ledger; no second
/// admissions model or unapproved tariff/authority rule is introduced here.
/// </summary>
public static class AdmissionNormativeEndpoints
{
    public static IEndpointRouteBuilder MapAdmissionNormativeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admisiones")
            .WithTags("Afiliaciones e incorporaciones - controles reglamentarios")
            .RequireAuthorization();

        group.MapPost("/expedientes/{caseId:guid}/declaracion-retiro-forzoso", DeclareForcedWithdrawalAsync);
        group.MapPost("/expedientes/{caseId:guid}/revision-articulo-2-2", RecordArticle22ReviewAsync);
        group.MapPost("/expedientes/{caseId:guid}/revision-articulo-2-3", RecordArticle23ReviewAsync);
        group.MapPost("/expedientes/{caseId:guid}/decisiones/indulto-gran-maestria", RecordGrandMasterPardonAsync);
        group.MapPost("/expedientes/{caseId:guid}/decisiones/reconocimiento-regularidad", RecordGrandMasterRegularityRecognitionAsync);
        group.MapPost("/expedientes/{caseId:guid}/comision-informacion", AppointInformationCommissionAsync);
        group.MapPost("/expedientes/{caseId:guid}/comision-informacion/conclusion", CompleteInformationCommissionAsync);
        group.MapPost("/expedientes/{caseId:guid}/materializar", AdmissionMaterialization.MaterializeAsync);
        return endpoints;
    }

    private static Task<IResult> RecordGrandMasterPardonAsync(Guid caseId, AdmissionAuthorityDecisionRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
        => RecordAuthorityDecisionAsync(caseId, AdmissionWorkflowCodes.DecisionType.GrandMasterPardon,
            "admission.grand_master.pardon.recorded", request, context, admissionsDb, coreDb, access, audit, ct,
            requireIncorporation: false);

    private static Task<IResult> RecordGrandMasterRegularityRecognitionAsync(Guid caseId, AdmissionAuthorityDecisionRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
        => RecordAuthorityDecisionAsync(caseId, AdmissionWorkflowCodes.DecisionType.GrandMasterRegularityRecognition,
            "admission.grand_master.regularity_recognition.recorded", request, context, admissionsDb, coreDb, access, audit, ct,
            requireIncorporation: true);

    /// <summary>La Secretaría del Taller declara si la persona tiene Carta de Retiro Forzoso; con ella, el art. 2.2 pasa a ser exigible.</summary>
    private static async Task<IResult> DeclareForcedWithdrawalAsync(Guid caseId, ForcedWithdrawalDeclarationRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var admissionCase = await admissionsDb.AdmissionCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (admissionCase is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(context.User, admissionCase.OrganizationId)) return Results.Forbid();
        if (admissionCase.Status == AdmissionWorkflowCodes.CaseStatus.Resolved) return Results.Conflict(new { message = "El expediente ya está resuelto." });
        var today = ChileToday();
        if (request.HasForcedWithdrawal)
        {
            if (!ForcedWithdrawalCause.IsValid(request.Cause)) return Results.BadRequest(new { message = "Indique la causa de la Carta de Retiro Forzoso." });
            if (request.LetterDate is null || request.LetterDate > today) return Results.BadRequest(new { message = "Indique la fecha de la carta; no puede ser futura." });
        }
        if (string.IsNullOrWhiteSpace(request.SourceReference)) return Results.BadRequest(new { message = "Indique la carta o el documento que respalda la declaración." });
        var decision = NewDecision(caseId, AdmissionWorkflowCodes.DecisionType.ForcedWithdrawalDeclared,
            request.HasForcedWithdrawal ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Rejected,
            today, request.SourceReference, JsonSerializer.Serialize(new { request.Cause, request.LetterDate, request.HasForcedWithdrawal }), Subject(context.User));
        admissionsDb.AdmissionDecisions.Add(decision);
        await admissionsDb.SaveChangesAsync(ct);
        audit.Add(context, "admission.forced_withdrawal.declared", nameof(AdmissionDecision), decision.Id.ToString(), admissionCase.OrganizationId,
            AuditResults.Success, new { request.HasForcedWithdrawal, request.Cause });
        await coreDb.SaveChangesAsync(ct);
        return Results.Ok(ToDto(decision));
    }

    private static async Task<IResult> RecordArticle22ReviewAsync(Guid caseId, Article22ReviewRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var allowed = request.GrandMasterAuthorization
            ? access.CanProvideGrandMasterApproval(context.User)
            : access.CanValidateCeremonyInternalAffairs(context.User);
        if (!allowed) return Results.Forbid();
        var today = ChileToday();
        if (request.AsOfDate > today) return Results.BadRequest(new { message = "La revisión no puede registrarse con fecha futura." });
        if (string.IsNullOrWhiteSpace(request.SourceReference)) return Results.BadRequest(new { message = "Debe indicar la carta, acta o resolución que respalda la revisión del art. 2.2." });
        if (!ForcedWithdrawalCause.IsValid(request.Cause)) return Results.BadRequest(new { message = "Indique la causa de la Carta de Retiro Forzoso: inasistencia injustificada, falta de pago o falta de espíritu masónico." });
        var admissionCase = await admissionsDb.AdmissionCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (admissionCase is null) return Results.NotFound();
        if (admissionCase.Status == AdmissionWorkflowCodes.CaseStatus.Resolved) return Results.Conflict(new { message = "El expediente ya está resuelto." });
        var result = ForcedWithdrawalReinstatementPolicy.Evaluate(new ForcedWithdrawalReinstatementInput(
            request.Cause, request.LetterDate, request.DuesPaid, request.ChamberFavorableResolution, request.IssuingLodgeActive, request.GrandMasterAuthorization), request.AsOfDate);
        var status = result.Complies ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Rejected;
        var decision = NewDecision(caseId, AdmissionWorkflowCodes.DecisionType.Article22Review, status, request.AsOfDate, request.SourceReference,
            JsonSerializer.Serialize(new { request.Cause, request.LetterDate, request.DuesPaid, request.ChamberFavorableResolution, request.IssuingLodgeActive, request.GrandMasterAuthorization, result.Reason, request.Notes }),
            Subject(context.User));
        admissionsDb.AdmissionDecisions.Add(decision);
        await admissionsDb.SaveChangesAsync(ct);
        audit.Add(context, "admission.article_2_2.reviewed", nameof(AdmissionDecision), decision.Id.ToString(), admissionCase.OrganizationId,
            result.Complies ? AuditResults.Success : AuditResults.Rejected, new { request.Cause, request.GrandMasterAuthorization, decision.Status });
        await coreDb.SaveChangesAsync(ct);
        return Results.Ok(new { decision.Id, decision.AdmissionCaseId, decision.DecisionType, decision.Status, decision.AsOfDate, decision.SourceReference, decision.Notes, decision.RecordedBySubject, decision.RecordedAtUtc, complies = result.Complies, reason = result.Reason });
    }

    private static async Task<IResult> RecordArticle23ReviewAsync(Guid caseId, Article23ReviewRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!access.CanValidateCeremonyInternalAffairs(context.User)) return Results.Forbid();
        if (request.AsOfDate > ChileToday()) return Results.BadRequest(new { message = "La revisión no puede registrarse con fecha futura." });
        if (string.IsNullOrWhiteSpace(request.SourceReference)) return Results.BadRequest(new { message = "Debe indicar la fuente que respalda la revisión del art. 2.3." });
        var admissionCase = await admissionsDb.AdmissionCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (admissionCase is null) return Results.NotFound();
        if (admissionCase.Status == AdmissionWorkflowCodes.CaseStatus.Resolved) return Results.Conflict(new { message = "El expediente ya está resuelto." });
        var blocked = request.HasRayamiento || request.HasTribunalForcedWithdrawal;
        var decision = NewDecision(caseId, AdmissionWorkflowCodes.DecisionType.Article23Review,
            blocked ? CeremonyCodes.ValidationStatus.Rejected : CeremonyCodes.ValidationStatus.Approved,
            request.AsOfDate, request.SourceReference, JsonSerializer.Serialize(new { request.HasRayamiento, request.HasTribunalForcedWithdrawal, request.OriginObedienceRecognized, request.Notes }),
            Subject(context.User));
        admissionsDb.AdmissionDecisions.Add(decision);
        await admissionsDb.SaveChangesAsync(ct);
        audit.Add(context, "admission.article_2_3.reviewed", nameof(AdmissionDecision), decision.Id.ToString(), admissionCase.OrganizationId,
            blocked ? AuditResults.Rejected : AuditResults.Success, new { request.HasRayamiento, request.HasTribunalForcedWithdrawal, decision.Status });
        await coreDb.SaveChangesAsync(ct);
        return Results.Ok(ToDto(decision));
    }

    private static async Task<IResult> RecordAuthorityDecisionAsync(Guid caseId, string decisionType, string auditAction,
        AdmissionAuthorityDecisionRequest request, HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct, bool requireIncorporation)
    {
        if (!access.CanProvideGrandMasterApproval(context.User)) return Results.Forbid();
        if (request.AsOfDate > ChileToday()) return Results.BadRequest(new { message = "La decisión no puede registrarse con fecha futura." });
        if (string.IsNullOrWhiteSpace(request.SourceReference)) return Results.BadRequest(new { message = "Debe registrar la resolución o fuente institucional." });
        var admissionCase = await admissionsDb.AdmissionCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (admissionCase is null) return Results.NotFound();
        if (requireIncorporation && admissionCase.AdmissionType != CeremonyCodes.Type.Incorporation)
            return Results.BadRequest(new { message = "El reconocimiento de regularidad sólo aplica a incorporaciones." });
        if (admissionCase.Status == AdmissionWorkflowCodes.CaseStatus.Resolved) return Results.Conflict(new { message = "El expediente ya está resuelto." });
        var decision = NewDecision(caseId, decisionType,
            request.Approved ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Rejected,
            request.AsOfDate, request.SourceReference, request.Notes, Subject(context.User));
        admissionsDb.AdmissionDecisions.Add(decision);
        await admissionsDb.SaveChangesAsync(ct);
        audit.Add(context, auditAction, nameof(AdmissionDecision), decision.Id.ToString(), admissionCase.OrganizationId,
            request.Approved ? AuditResults.Success : AuditResults.Rejected, new { decision.DecisionType, decision.Status });
        await coreDb.SaveChangesAsync(ct);
        return Results.Ok(ToDto(decision));
    }

    private static async Task<IResult> AppointInformationCommissionAsync(Guid caseId, AppointAdmissionCommissionRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var admissionCase = await admissionsDb.AdmissionCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (admissionCase is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(context.User, admissionCase.OrganizationId)) return Results.Forbid();
        if (admissionCase.Status == AdmissionWorkflowCodes.CaseStatus.Resolved) return Results.Conflict(new { message = "El expediente ya está resuelto." });
        if (request.AppointmentDate > ChileToday()) return Results.BadRequest(new { message = "El nombramiento no puede registrarse con fecha futura." });
        if (string.IsNullOrWhiteSpace(request.SourceReference)) return Results.BadRequest(new { message = "Debe indicar el acta o fuente del nombramiento." });
        var memberIds = request.MemberIds?.Distinct().ToArray() ?? Array.Empty<Guid>();
        if (memberIds.Length != 3) return Results.BadRequest(new { message = "La comisión debe estar integrada exactamente por tres Maestros distintos." });

        var validMembers = await coreDb.Memberships.AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId) &&
                        x.OrganizationId == admissionCase.OrganizationId &&
                        x.Status == MembershipCodes.MembershipStatus.Active &&
                        x.StartDate <= request.AppointmentDate &&
                        (x.EndDate == null || x.EndDate >= request.AppointmentDate) &&
                        x.Member.CurrentDegree == "master")
            .Select(x => x.MemberId).Distinct().ToListAsync(ct);
        if (validMembers.Count != 3)
            return Results.BadRequest(new { message = "Los tres integrantes deben ser Maestros con pertenencia activa al Taller en la fecha del nombramiento." });

        var decision = NewDecision(caseId, AdmissionWorkflowCodes.DecisionType.InformationCommissionAppointed,
            CeremonyCodes.ValidationStatus.Approved, request.AppointmentDate, request.SourceReference,
            JsonSerializer.Serialize(new { memberIds }), Subject(context.User));
        admissionsDb.AdmissionDecisions.Add(decision);
        await admissionsDb.SaveChangesAsync(ct);
        audit.Add(context, "admission.information_commission.appointed", nameof(AdmissionDecision), decision.Id.ToString(),
            admissionCase.OrganizationId, AuditResults.Success, new { memberIds, request.AppointmentDate });
        await coreDb.SaveChangesAsync(ct);
        return Results.Created($"/api/admisiones/expedientes/{caseId}/comision-informacion/{decision.Id}", ToDto(decision));
    }

    private static async Task<IResult> CompleteInformationCommissionAsync(Guid caseId, CompleteAdmissionCommissionRequest request,
        HttpContext context, AdmissionsDbContext admissionsDb, PmgmDbContext coreDb,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var admissionCase = await admissionsDb.AdmissionCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (admissionCase is null) return Results.NotFound();
        if (!access.CanManageLodgeSecretariat(context.User, admissionCase.OrganizationId)) return Results.Forbid();
        if (admissionCase.Status == AdmissionWorkflowCodes.CaseStatus.Resolved) return Results.Conflict(new { message = "El expediente ya está resuelto." });
        if (request.AsOfDate > ChileToday()) return Results.BadRequest(new { message = "La conclusión no puede registrarse con fecha futura." });
        var appointment = await admissionsDb.AdmissionDecisions.AsNoTracking()
            .Where(x => x.AdmissionCaseId == caseId && x.DecisionType == AdmissionWorkflowCodes.DecisionType.InformationCommissionAppointed)
            .OrderByDescending(x => x.RecordedAtUtc).FirstOrDefaultAsync(ct);
        if (appointment is null) return Results.Conflict(new { message = "Debe existir un nombramiento vigente de comisión antes de registrar su conclusión." });
        if (request.AsOfDate < appointment.AsOfDate) return Results.BadRequest(new { message = "La conclusión no puede ser anterior al nombramiento vigente." });

        // El informe de la comisión (Art. 2.5) queda solo en el Taller: al registro de la Orden llega únicamente si fue favorable o no.
        // Nunca se guarda su contenido (sin observaciones) y la referencia es opcional.
        var decision = NewDecision(caseId, AdmissionWorkflowCodes.DecisionType.InformationCommissionCompleted,
            request.Favorable ? CeremonyCodes.ValidationStatus.Approved : CeremonyCodes.ValidationStatus.Rejected,
            request.AsOfDate, string.IsNullOrWhiteSpace(request.SourceReference) ? CommissionReportKeptByLodge : request.SourceReference, null, Subject(context.User));
        admissionsDb.AdmissionDecisions.Add(decision);
        await admissionsDb.SaveChangesAsync(ct);
        audit.Add(context, "admission.information_commission.completed", nameof(AdmissionDecision), decision.Id.ToString(),
            admissionCase.OrganizationId, AuditResults.Success,
            new { request.Favorable, appointmentDecisionId = appointment.Id });
        await coreDb.SaveChangesAsync(ct);
        return Results.Ok(ToDto(decision));
    }

    private const string CommissionReportKeptByLodge = "Informe en poder del Taller";

    private static AdmissionDecision NewDecision(Guid caseId, string type, string status, DateOnly asOfDate, string source, string? notes, string subject)
        => new() { AdmissionCaseId = caseId, DecisionType = type, Status = status, AsOfDate = asOfDate,
            SourceReference = source.Trim(), Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(), RecordedBySubject = subject };

    private static object ToDto(AdmissionDecision decision) => new { decision.Id, decision.AdmissionCaseId, decision.DecisionType,
        decision.Status, decision.AsOfDate, decision.SourceReference, decision.Notes, decision.RecordedBySubject, decision.RecordedAtUtc };

    private static string Subject(ClaimsPrincipal user) => user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
    private static DateOnly ChileToday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
}

public sealed record ForcedWithdrawalDeclarationRequest(bool HasForcedWithdrawal, string? Cause, DateOnly? LetterDate, string SourceReference);
public sealed record Article22ReviewRequest(string Cause, DateOnly LetterDate, DateOnly AsOfDate, string SourceReference, bool? DuesPaid = null, bool? ChamberFavorableResolution = null, bool? IssuingLodgeActive = null, bool GrandMasterAuthorization = false, string? Notes = null);
public sealed record Article23ReviewRequest(bool HasRayamiento, bool HasTribunalForcedWithdrawal, DateOnly AsOfDate, string SourceReference, string? Notes, bool? OriginObedienceRecognized = null);
public sealed record AdmissionAuthorityDecisionRequest(bool Approved, DateOnly AsOfDate, string SourceReference, string? Notes);
public sealed record AppointAdmissionCommissionRequest(IReadOnlyCollection<Guid>? MemberIds, DateOnly AppointmentDate, string SourceReference);
public sealed record CompleteAdmissionCommissionRequest(bool Favorable, DateOnly AsOfDate, string? SourceReference);
public sealed record MaterializeAdmissionRequest(DateOnly EffectiveDate, string EvidenceReference);
