using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies.Entities;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Pantalla «Reglas de ascenso» de Parámetros del sistema: lee las cinco reglas (mínimos y antigüedad de Aumento de Salario y
/// Exaltación, y dispensa) con su historial, y versiona la dispensa. Los mínimos y la antigüedad se guardan con las APIs
/// ya existentes (<c>/reglas/avance</c> y <c>/reglas/avance/antiguedad</c>), con las mismas validaciones. Solo el Máster y la
/// administración de Gran Logia. No lee ni escribe datos de personas.
/// </summary>
public static class AdvancementRuleSettingsEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/reglas/avance/parametros", GetAsync);
        // Mismas rutas de guardado que usa la pantalla del Sistema: guardan con las validaciones de /reglas/avance y
        // /reglas/avance/antiguedad. Quedan bajo /parametros para que las autorice la vista Sistema (Máster y Gran Logia).
        group.MapPost("/reglas/avance/parametros/minimos", AdvancementRuleEndpoints.SetAsync);
        group.MapPost("/reglas/avance/parametros/antiguedad", AdvancementSeniorityRuleEndpoints.SetAsync);
        group.MapPost("/reglas/avance/parametros/dispensa", SetDispensationAsync);
    }

    private const string DispensationValue = """{"decision":"unanimous","meetingGrade":"master","maximumReductionPercent":50}""";

    private sealed record Spec(string Code, string CeremonyType, string Kind, string Label, string Reference);

    private static readonly Spec[] Specs =
    [
        new(AdvancementRulePolicy.ApprenticeCode, CeremonyCodes.Type.WageIncrease, "thresholds",
            "Aumento de Salario: mínimos exigidos", "Art. 3.2 b, c, d"),
        new(AdvancementSeniorityRulePolicy.ApprenticeCode, CeremonyCodes.Type.WageIncrease, "seniority",
            "Aumento de Salario: antigüedad en el grado", "Art. 3.2 d"),
        new(AdvancementRulePolicy.FellowcraftCode, CeremonyCodes.Type.Exaltation, "thresholds",
            "Exaltación: mínimos exigidos", "Art. 3.2 b, c, e"),
        new(AdvancementSeniorityRulePolicy.FellowcraftCode, CeremonyCodes.Type.Exaltation, "seniority",
            "Exaltación: antigüedad en el grado", "Art. 3.2 e"),
        new(AdvancementDispensationRulePolicy.Code, "dispensation", "dispensation",
            "Dispensa de requisitos", "Art. 3.4")
    ];

    private static DateOnly ChileToday() => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);

    private static object? Values(string kind, string value)
    {
        switch (kind)
        {
            case "thresholds":
                return AdvancementRulePolicy.TryParse(value, out var t)
                    ? new { t.MinimumMeetingAttendance, t.MinimumInstructionAttendance, t.MinimumWorkPapers } : null;
            case "seniority":
                return AdvancementSeniorityRulePolicy.TryParse(value, out var months) ? new { MinimumCompleteMonths = months } : null;
            default:
                return AdvancementDispensationRulePolicy.TryParse(value, out var percent)
                    ? new { Decision = "unanimous", MeetingGrade = "master", MaximumReductionPercent = percent } : null;
        }
    }

    private static async Task<IResult> GetAsync(
        HttpContext httpContext, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!AdvancementRuleAccess.CanManage(access, httpContext.User)) return Results.Forbid();
        var codes = Specs.Select(x => x.Code).ToArray();
        var rows = await db.InstitutionalRuleSettings.AsNoTracking()
            .Where(x => codes.Contains(x.Code))
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);
        var today = ChileToday();
        var rules = Specs.Select(spec =>
        {
            var history = rows.Where(x => x.Code == spec.Code).ToList();
            var active = history.Where(x => x.Status == "active" && x.EffectiveFrom <= today &&
                (x.EffectiveTo == null || x.EffectiveTo >= today)).ToList();
            InstitutionalRuleSetting? current = active.Count == 1 ? active[0] : null;
            var currentValues = current is null ? null : Values(spec.Kind, current.Value);
            var upcoming = history.Any(x => x.Status == "active" && x.EffectiveFrom > today);
            // sin cargar: ninguna versión; programada: solo hay versiones futuras; incompleta: la vigente no se puede leer.
            var status = history.Count == 0 ? "unloaded"
                : current is null ? (upcoming ? "scheduled" : "invalid")
                : currentValues is null || string.IsNullOrWhiteSpace(current.SourceReference) ? "invalid" : "loaded";
            return new
            {
                spec.Code, spec.CeremonyType, spec.Kind, spec.Label, articleReference = spec.Reference, status,
                current = current is null ? null : new
                {
                    current.Id, current.EffectiveFrom, current.EffectiveTo, current.SourceReference, values = currentValues
                },
                history = history.Select(x => new
                {
                    x.Id, x.EffectiveFrom, x.EffectiveTo, x.SourceReference, x.Status, x.CreatedAtUtc,
                    values = Values(spec.Kind, x.Value)
                })
            };
        });
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { asOf = today, rules });
    }

    public sealed record DispensationRuleRequest(DateOnly EffectiveFrom, string? SourceReference);

    /// <summary>
    /// Nueva versión de la dispensa. El contenido del Art. 3.4 no se edita: decisión unánime, Cámara de Maestros y máximo 50 %;
    /// aquí solo se registra una nueva vigencia con su fuente, con la misma validación que ya aplica el sistema al leerla.
    /// </summary>
    private static async Task<IResult> SetDispensationAsync(
        DispensationRuleRequest request, HttpContext httpContext, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken ct)
    {
        if (!AdvancementRuleAccess.CanManage(access, httpContext.User)) return Results.Forbid();
        var reference = request.SourceReference?.Trim();
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 500)
            return Results.BadRequest(new { message = "Indique la fuente o referencia (máximo 500 caracteres)." });
        var today = ChileToday();
        if (request.EffectiveFrom < today)
            return Results.BadRequest(new { message = "Las reglas nuevas rigen hacia adelante, sin reescribir vigencias anteriores." });

        const string code = AdvancementDispensationRulePolicy.Code;
        var active = await db.InstitutionalRuleSettings.Where(x => x.Code == code && x.Status == "active")
            .OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct);
        if (active.Any(x => x.EffectiveFrom >= request.EffectiveFrom))
            return Results.Conflict(new { message = "Existe una regla desde esa fecha o posterior; las vigencias deben avanzar." });
        var open = active.Where(x => x.EffectiveTo is null).ToArray();
        if (open.Length > 1 || active.Any(x => x.EffectiveTo >= request.EffectiveFrom))
            return Results.Conflict(new { message = "Existen vigencias superpuestas o inconsistentes; revisar el histórico." });
        if (open.Length == 1) open[0].EffectiveTo = request.EffectiveFrom.AddDays(-1);

        var rule = new InstitutionalRuleSetting
        {
            Code = code, Value = DispensationValue, EffectiveFrom = request.EffectiveFrom, Status = "active", SourceReference = reference
        };
        db.InstitutionalRuleSettings.Add(rule);
        audit.Add(httpContext, "ceremony.rule.advancement.dispensation.versioned",
            nameof(InstitutionalRuleSetting), rule.Id.ToString(), null, AuditResults.Success,
            new { rule.Code, rule.EffectiveFrom, rule.SourceReference, previousRuleId = open.Length == 1 ? (Guid?)open[0].Id : null });
        await db.SaveChangesAsync(ct);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Created("/api/ceremonias/reglas/avance/parametros", new
        {
            ruleId = rule.Id, ruleCode = rule.Code, rule.EffectiveFrom, rule.EffectiveTo, rule.SourceReference,
            maximumReductionPercent = 50
        });
    }
}
