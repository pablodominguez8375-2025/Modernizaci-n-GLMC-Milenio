using System.Data;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Notifications;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>
/// Avisos del circuito de revisión por departamento. El destinatario es el hermano que ocupa el cargo
/// (por ejemplo, el Gran Tesorero), nunca un correo suelto: cargo vigente → miembro → cuenta enlazada y correo.
/// Canales: aviso interno si hay cuenta enlazada y correo si la ficha tiene correo.
/// </summary>
public static class CeremonyDepartmentNotices
{
    public static readonly string[] LodgeOffices = ["venerable_maestro", "secretario"];

    public sealed record Department(string Name, string[] Offices);

    public static readonly Department Treasury = new("Gran Tesorería", ["gran_tesorero"]);
    public static readonly Department Hospitalaria = new("Gran Hospitalaria", ["gran_hospitalario"]);
    public static readonly Department InternalAffairs = new("Régimen Interior", ["regimen_interior"]);
    public static readonly Department GrandMaster = new("Gran Maestría", ["gran_maestro"]);

    public static IReadOnlyList<Department> Reviewers => [InternalAffairs, Treasury, Hospitalaria, GrandMaster];

    public static string CeremonyLabel(string ceremonyType) => ceremonyType switch
    {
        CeremonyCodes.Type.Initiation => "Iniciación",
        CeremonyCodes.Type.WageIncrease => "Aumento de Salario",
        CeremonyCodes.Type.Exaltation => "Exaltación",
        CeremonyCodes.Type.Affiliation => "Afiliación",
        CeremonyCodes.Type.Incorporation => "Incorporación",
        _ => "ceremonia"
    };

    private sealed record Recipient(Guid MemberId, string? Subject, string? Email);

    public static async Task<int> NotifyReviewRequestedAsync(
        PmgmDbContext db, IInstitutionalNotificationService notifications, CeremonyRequestInfo request,
        string correlationId, CancellationToken ct)
    {
        var created = 0;
        foreach (var department in Reviewers)
        {
            var recipients = await ResolveAsync(db, department.Offices, null, ct);
            created += await QueueAsync(notifications, recipients, NotificationCodes.Template.CeremonyReviewRequested,
                request, department.Name, null, correlationId, $"ceremony-review:{request.Id}:{request.SubmissionKey}:{department.Offices[0]}", ct);
        }
        return created;
    }

    public static async Task<int> NotifyReturnedToLodgeAsync(
        PmgmDbContext db, IInstitutionalNotificationService notifications, CeremonyRequestInfo request,
        string departmentName, string reason, string correlationId, string decisionKey, CancellationToken ct)
    {
        var recipients = await ResolveAsync(db, LodgeOffices, request.OrganizationId, ct);
        return await QueueAsync(notifications, recipients, NotificationCodes.Template.CeremonyReturnedToLodge,
            request, departmentName, reason, correlationId, $"ceremony-returned:{request.Id}:{decisionKey}", ct);
    }

    /// <summary>Aviso común a todo organismo (Régimen Interior, Gran Maestría, Tesorería, Hospitalaria) que devuelve la solicitud al Taller.</summary>
    public static async Task<int> NotifyLodgeOfReturnAsync(
        HttpContext http, PmgmDbContext db, IInstitutionalNotificationService notifications, CeremonyRequestBasics ceremony,
        string departmentName, string? reason, string decisionKey, CancellationToken ct)
    {
        var workshop = await db.Organizations.AsNoTracking().Where(x => x.Id == ceremony.OrganizationId)
            .Select(x => x.Name).SingleOrDefaultAsync(ct) ?? "Taller";
        var info = new CeremonyRequestInfo(ceremony.Id, ceremony.OrganizationId, ceremony.CeremonyType, workshop, decisionKey);
        var text = string.IsNullOrWhiteSpace(reason) ? "Sin motivo indicado; consulte con el departamento." : reason.Trim();
        return await TryAsync(http, "devolución al Taller", () =>
            NotifyReturnedToLodgeAsync(db, notifications, info, departmentName, text, http.TraceIdentifier, decisionKey, ct));
    }

    public sealed record CeremonyRequestBasics(Guid Id, Guid OrganizationId, string CeremonyType);

    /// <summary>Los avisos son best-effort: un fallo de notificación no debe deshacer la decisión ya guardada.</summary>
    public static async Task<int> TryAsync(HttpContext http, string what, Func<Task<int>> action)
    {
        try { return await action(); }
        catch (Exception ex)
        {
            http.RequestServices.GetService<ILoggerFactory>()?.CreateLogger(typeof(CeremonyDepartmentNotices).FullName!)
                .LogWarning(ex, "No se pudieron encolar los avisos de {What}.", what);
            return 0;
        }
    }

    public sealed record CeremonyRequestInfo(Guid Id, Guid OrganizationId, string CeremonyType, string WorkshopName, string SubmissionKey);

    private static async Task<List<Recipient>> ResolveAsync(
        PmgmDbContext db, string[] offices, Guid? organizationId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
        var holders = await db.OfficeAssignments.AsNoTracking()
            .Where(x => offices.Contains(x.OfficeType) &&
                        (organizationId == null || x.OrganizationId == organizationId) &&
                        (x.StartDate == null || x.StartDate <= today) &&
                        (x.EndDate == null || x.EndDate >= today))
            .Select(x => new { x.MemberId, x.Member.Person.Email })
            .Distinct().ToListAsync(ct);
        if (holders.Count == 0) return [];

        var ids = holders.Select(x => x.MemberId).ToArray();
        var subjects = new Dictionary<Guid, string>();
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync(ct);
        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT "MemberId", "Subject" FROM core.member_identity_links
                WHERE "RevokedAtUtc" IS NULL AND "MemberId" = ANY(@ids);
                """;
            var p = cmd.CreateParameter();
            p.ParameterName = "@ids";
            p.Value = ids;
            cmd.Parameters.Add(p);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                if (!reader.IsDBNull(1)) subjects.TryAdd(reader.GetGuid(0), reader.GetString(1));
        }
        finally { if (shouldClose) await connection.CloseAsync(); }

        return holders.Select(h => new Recipient(h.MemberId, subjects.GetValueOrDefault(h.MemberId),
            string.IsNullOrWhiteSpace(h.Email) ? null : h.Email.Trim())).ToList();
    }

    private static async Task<int> QueueAsync(
        IInstitutionalNotificationService notifications, IEnumerable<Recipient> recipients, string template,
        CeremonyRequestInfo request, string department, string? reason, string correlationId, string keyPrefix,
        CancellationToken ct)
    {
        var created = 0;
        foreach (var recipient in recipients)
        {
            var channels = new List<string>();
            if (recipient.Subject is not null) channels.Add(NotificationCodes.Channel.Internal);
            if (recipient.Email is not null) channels.Add(NotificationCodes.Channel.Email);
            if (channels.Count == 0) continue;
            var variables = new Dictionary<string, string?>
            {
                ["ceremonyType"] = CeremonyLabel(request.CeremonyType),
                ["workshopName"] = request.WorkshopName,
                ["department"] = department
            };
            if (reason is not null) variables["reason"] = reason.Length > 500 ? reason[..500] : reason;
            var result = await notifications.QueueAsync(new QueueNotificationCommand(
                template, 1, template,
                recipient.Subject ?? $"member:{recipient.MemberId:D}", recipient.Email, channels, variables,
                $"{keyPrefix}:{recipient.MemberId:D}", correlationId, request.Id.ToString("D"),
                "/ceremonias", false, null,
                RelatedResourceType: "ceremony_request", RelatedResourceId: request.Id.ToString("D")), ct);
            if (result.Created) created++;
        }
        return created;
    }
}
