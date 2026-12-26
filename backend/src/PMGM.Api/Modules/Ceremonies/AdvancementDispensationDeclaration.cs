using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>Dispensa del Art. 3.4 declarada en texto plano en la solicitud (como en el Formulario oficial): instancia, acta, tipo y texto.</summary>
public sealed record DispensationDeclaration(string Instance, string ActaNumber, DateOnly ApprovalDate,
    IReadOnlyList<string> Types, string RequirementAndReduction);

public sealed record PlainDispensationData(string Kind, string Instance, string ActaNumber, DateOnly ApprovalDate, IReadOnlyList<string> Types);

public static class AdvancementDispensationDeclarations
{
    public const string PlainKind = "plain_text";
    public static readonly string[] AllowedTypes =
    [
        AdvancementRequirementCodes.MeetingAttendance, AdvancementRequirementCodes.InstructionAttendance,
        AdvancementRequirementCodes.WorkPapers, AdvancementDispensationReductionPolicy.SeniorityMonths
    ];

    /// <summary>Una declaración en texto no tiene Tenida, acta de sistema ni nómina: se reconoce por no tener esos vínculos.</summary>
    public static bool IsPlain(AdvancementDispensationCase row) => row.MeetingId == Guid.Empty && row.FullMinuteId == Guid.Empty;

    public static PlainDispensationData? Read(AdvancementDispensationCase row)
    {
        if (!IsPlain(row)) return null;
        try { return JsonSerializer.Deserialize<PlainDispensationData>(row.ReductionsJson); }
        catch (JsonException) { return null; }
    }

    public static string? Validate(DispensationDeclaration input, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(input.Instance) || input.Instance.Trim().Length is < 3 or > 100)
            return "Indique la instancia que otorgó la dispensa (por ejemplo, Cámara del Medio).";
        if (string.IsNullOrWhiteSpace(input.ActaNumber) || input.ActaNumber.Trim().Length > 50)
            return "Indique el número del acta de hasta 50 caracteres.";
        if (input.ApprovalDate > today || input.ApprovalDate.Year < 2000)
            return "La fecha de la dispensa no puede ser futura.";
        var types = input.Types?.Distinct().ToArray() ?? [];
        if (types.Length == 0 || types.Length > AllowedTypes.Length || types.Any(x => !AllowedTypes.Contains(x)))
            return "Indique qué tipo de requisito se dispensa.";
        if (string.IsNullOrWhiteSpace(input.RequirementAndReduction) || input.RequirementAndReduction.Trim().Length is < 5 or > 2000)
            return "Indique el requisito dispensado y la reducción autorizada (5 a 2000 caracteres).";
        return null;
    }

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapPost("/solicitudes/{requestId:guid}/avance/dispensa/declaracion", DeclareAsync);
        group.MapDelete("/solicitudes/{requestId:guid}/avance/dispensa/declaracion", WithdrawAsync);
    }

    private static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
        DateTimeOffset.UtcNow, "America/Santiago").DateTime);
    private static string? Actor(HttpContext context) => context.User.FindFirst("sub")?.Value ??
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.Identity?.Name;

    private static async Task<(CeremonyRequest? Ceremony, IResult? Failure)> LoadEditableAsync(Guid requestId, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        var ceremony = await db.CeremonyRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (ceremony is null) return (null, Results.NotFound());
        if (!access.CanManageLodgeSecretariat(http.User, ceremony.OrganizationId)) return (null, Results.Forbid());
        if (ceremony.CeremonyType is not (CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation))
            return (null, Results.Conflict(new { message = "La dispensa solo aplica a Aumento de Salario y Exaltación." }));
        if (ceremony.Status is not (CeremonyCodes.RequestStatus.Draft or CeremonyCodes.RequestStatus.Observed))
            return (null, Results.Conflict(new { message = "La dispensa solo se declara o corrige mientras la solicitud está en borrador u observada." }));
        return (ceremony, null);
    }

    private static async Task<IResult> DeclareAsync(Guid requestId, DispensationDeclaration input, HttpContext http,
        PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var (ceremony, failure) = await LoadEditableAsync(requestId, http, db, access, ct);
        if (failure is not null || ceremony is null) return failure!;
        var actor = Actor(http);
        if (string.IsNullOrWhiteSpace(actor)) return Results.Forbid();
        if (ceremony.MemberId is null) return Results.Conflict(new { message = "La solicitud debe identificar al Hermano." });
        var problem = Validate(input, Today());
        if (problem is not null) return Results.BadRequest(new { message = problem });

        var data = new PlainDispensationData(PlainKind, input.Instance.Trim(), input.ActaNumber.Trim(), input.ApprovalDate,
            input.Types.Distinct().ToArray());
        var row = await db.AdvancementDispensationCases.SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId, ct);
        var created = row is null;
        if (row is not null && !IsPlain(row))
            return Results.Conflict(new { message = "La solicitud ya tiene una dispensa por el trámite anterior." });
        if (row is not null && row.Status is AdvancementDispensationCaseStatuses.Approved)
            return Results.Conflict(new { message = "La dispensa ya fue aprobada por Régimen Interior y no puede cambiarse." });
        if (row is null)
        {
            row = new AdvancementDispensationCase
            {
                CeremonyRequestId = requestId, OrganizationId = ceremony.OrganizationId, MemberId = ceremony.MemberId.Value,
                Foundation = input.RequirementAndReduction.Trim(), EligibleMasterIdsJson = "[]",
                ReductionsJson = JsonSerializer.Serialize(data), Status = AdvancementDispensationCaseStatuses.CouncilApproved,
                SubmittedBySubject = actor
            };
            db.AdvancementDispensationCases.Add(row);
        }
        else
        {
            // Corrección (o nueva declaración tras un rechazo de Régimen Interior): vuelve a quedar pendiente de su revisión.
            row.Foundation = input.RequirementAndReduction.Trim();
            row.ReductionsJson = JsonSerializer.Serialize(data);
            row.Status = AdvancementDispensationCaseStatuses.CouncilApproved;
            row.SubmittedBySubject = actor; row.SubmittedAtUtc = DateTimeOffset.UtcNow;
            row.ResolvedBySubject = null; row.ResolvedAtUtc = null; row.ResolutionReference = null; row.ResolutionNotes = null;
        }
        audit.Add(http, created ? "ceremony.advancement.dispensation.declared" : "ceremony.advancement.dispensation.redeclared",
            nameof(AdvancementDispensationCase), row.Id.ToString(), row.OrganizationId, AuditResults.Success,
            new { requestId, data.Instance, data.ActaNumber, data.ApprovalDate, data.Types });
        await db.SaveChangesAsync(ct);
        return created ? Results.Created($"/api/ceremonias/solicitudes/{requestId}/avance/dispensa", new { row.Id, row.Status })
            : Results.Ok(new { row.Id, row.Status });
    }

    private static async Task<IResult> WithdrawAsync(Guid requestId, HttpContext http, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        var (ceremony, failure) = await LoadEditableAsync(requestId, http, db, access, ct);
        if (failure is not null || ceremony is null) return failure!;
        var row = await db.AdvancementDispensationCases.SingleOrDefaultAsync(x => x.CeremonyRequestId == requestId, ct);
        if (row is null) return Results.NotFound();
        if (!IsPlain(row) || row.Status == AdvancementDispensationCaseStatuses.Approved)
            return Results.Conflict(new { message = "Esta dispensa no puede retirarse." });
        db.AdvancementDispensationCases.Remove(row);
        audit.Add(http, "ceremony.advancement.dispensation.withdrawn", nameof(AdvancementDispensationCase), row.Id.ToString(),
            row.OrganizationId, AuditResults.Success, new { requestId });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { removed = true });
    }
}
