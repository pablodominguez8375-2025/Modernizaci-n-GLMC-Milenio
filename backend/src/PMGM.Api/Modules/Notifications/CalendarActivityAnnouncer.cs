using System.Data;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.InstitutionalCalendar;
using PMGM.Api.Modules.InstitutionalCalendar.Entities;

namespace PMGM.Api.Modules.Notifications;

public sealed record CalendarAnnouncementResult(int Eligible, int Queued, int AlreadyNotified, int NotAllowed);

public interface ICalendarActivityAnnouncer
{
    /// <summary>
    /// Avisa por la bandeja interna a los hermanos que PUEDEN ver la actividad según su grado y Taller.
    /// El destinatario nunca viene del llamante; es idempotente por actividad y destinatario.
    /// </summary>
    Task<CalendarAnnouncementResult> AnnounceAsync(InstitutionalCalendarEvent calendarEvent, CancellationToken cancellationToken);
}

public sealed class CalendarActivityAnnouncer(
    PmgmDbContext db,
    ICalendarGradeVisibilityService gradeVisibility,
    IInstitutionalNotificationService notifications) : ICalendarActivityAnnouncer
{
    public const string TemplateCode = "calendar.activity.published";
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CL");

    public async Task<CalendarAnnouncementResult> AnnounceAsync(
        InstitutionalCalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        if (calendarEvent.Status != CalendarCodes.Status.Confirmed ||
            calendarEvent.Visibility is CalendarCodes.Visibility.Restricted or CalendarCodes.Visibility.Public)
        {
            return new CalendarAnnouncementResult(0, 0, 0, 0);
        }

        var candidates = await ListCandidatesAsync(calendarEvent.OrganizationId, cancellationToken);
        var variables = BuildVariables(calendarEvent);
        int eligible = 0, queued = 0, already = 0, denied = 0;
        foreach (var (subject, issuer) in candidates)
        {
            var recipient = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim("sub", subject), new Claim("iss", issuer) }, "calendar-recipient"));
            var reader = await gradeVisibility.ForUserAsync(recipient, cancellationToken);
            if (!CalendarNotificationRecipientGuard.CanDeliver(
                    reader, calendarEvent, [NotificationCodes.Channel.Internal]))
            {
                denied++;
                continue;
            }

            eligible++;
            var result = await notifications.QueueAsync(new QueueNotificationCommand(
                TemplateCode, null, TemplateCode, subject, null, [NotificationCodes.Channel.Internal], variables,
                $"calendar-activity:{calendarEvent.Id:N}:{subject}", calendarEvent.Id.ToString("N"),
                calendarEvent.Id.ToString(), "/calendar", false, null, false, null,
                "calendar_event", calendarEvent.Id.ToString()), cancellationToken);
            if (result.Created) queued++; else already++;
        }

        return new CalendarAnnouncementResult(eligible, queued, already, denied);
    }

    internal static Dictionary<string, string?> BuildVariables(InstitutionalCalendarEvent calendarEvent)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");
        var start = TimeZoneInfo.ConvertTime(calendarEvent.StartsAtUtc, zone);
        var place = string.IsNullOrWhiteSpace(calendarEvent.LocationDisplay) ? string.Empty : $", {calendarEvent.LocationDisplay.Trim()}";
        return new Dictionary<string, string?>
        {
            ["title"] = calendarEvent.Title,
            ["when"] = start.ToString("dddd d 'de' MMMM, HH:mm", Spanish),
            ["place"] = place
        };
    }

    /// <summary>Identidades vigentes (vínculo único) con membresía activa en el alcance de la actividad.</summary>
    private async Task<List<(string Subject, string Issuer)>> ListCandidatesAsync(Guid? organizationId, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var close = connection.State != ConnectionState.Open;
        if (close) await connection.OpenAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT l."Subject", l."Issuer"
                FROM core.member_identity_links l
                WHERE l."RevokedAtUtc" IS NULL
                  AND EXISTS (SELECT 1 FROM core.memberships m
                              WHERE m."MemberId" = l."MemberId" AND m."Status" = 'active'
                                AND (m."StartDate" IS NULL OR m."StartDate" <= CURRENT_DATE)
                                AND (m."EndDate" IS NULL OR m."EndDate" >= CURRENT_DATE)
                                AND (@org::uuid IS NULL OR m."OrganizationId" = @org::uuid))
                  AND (SELECT COUNT(*) FROM core.member_identity_links x
                       WHERE x."Subject" = l."Subject" AND x."RevokedAtUtc" IS NULL) = 1
                ORDER BY l."Subject"
                LIMIT 5000;
                """;
            var org = command.CreateParameter();
            org.ParameterName = "@org";
            org.Value = organizationId is null ? DBNull.Value : organizationId.Value;
            org.DbType = DbType.Guid;
            command.Parameters.Add(org);
            var list = new List<(string, string)>();
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) list.Add((reader.GetString(0), reader.GetString(1)));
            return list;
        }
        finally
        {
            if (close) await connection.CloseAsync();
        }
    }
}
