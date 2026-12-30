using System.Data;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Notifications;

namespace PMGM.Api.Modules.Museum;

public sealed record MuseumAnnouncementResult(int Eligible, int Queued, int AlreadyNotified);

public interface IMuseumAnnouncer
{
    /// <summary>
    /// Avisa por la bandeja interna a los Hermanos activos cuyo grado puede ver el contenido publicado.
    /// El destinatario nunca viene del llamante; es idempotente por contenido y destinatario.
    /// </summary>
    Task<MuseumAnnouncementResult> AnnounceAsync(MuseumEntry entry, CancellationToken cancellationToken);
}

public sealed class MuseumAnnouncer(PmgmDbContext db, IInstitutionalNotificationService notifications) : IMuseumAnnouncer
{
    public async Task<MuseumAnnouncementResult> AnnounceAsync(MuseumEntry entry, CancellationToken cancellationToken)
    {
        if (entry.Status != MuseumCodes.Status.Published) return new MuseumAnnouncementResult(0, 0, 0);
        var subjects = await ListRecipientsAsync(entry.MinimumDegree, cancellationToken);
        var variables = new Dictionary<string, string?> { ["title"] = entry.Title, ["kind"] = KindLabel(entry.Kind) };
        var queued = 0;
        var already = 0;
        foreach (var subject in subjects)
        {
            var result = await notifications.QueueAsync(new QueueNotificationCommand(
                MuseumCodes.NotificationTemplate, null, MuseumCodes.NotificationTemplate, subject, null,
                [NotificationCodes.Channel.Internal], variables,
                $"museum-entry:{entry.Id:N}:{subject}", entry.Id.ToString("N"), entry.Id.ToString(), "/museo", false, null, false, null,
                "museum_entry", entry.Id.ToString()), cancellationToken);
            if (result.Created) queued++; else already++;
        }

        return new MuseumAnnouncementResult(subjects.Count, queued, already);
    }

    public static string KindLabel(string kind) => kind switch
    {
        MuseumCodes.Kind.Person => "una persona destacada",
        MuseumCodes.Kind.MuseumHistory => "la historia del Museo",
        MuseumCodes.Kind.Milestone => "un hito de la historia de la Orden",
        MuseumCodes.Kind.Album => "una galería de fotografías y documentos",
        _ => "una noticia"
    };

    /// <summary>Identidades vigentes (vínculo único) con membresía activa y grado efectivo igual o superior al mínimo.</summary>
    private async Task<List<string>> ListRecipientsAsync(int minimumDegree, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var close = connection.State != ConnectionState.Open;
        if (close) await connection.OpenAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT DISTINCT l."Subject"
                FROM core.member_identity_links l
                WHERE l."RevokedAtUtc" IS NULL
                  AND EXISTS (SELECT 1 FROM core.memberships m
                              WHERE m."MemberId" = l."MemberId" AND m."Status" = 'active'
                                AND (m."StartDate" IS NULL OR m."StartDate" <= CURRENT_DATE)
                                AND (m."EndDate" IS NULL OR m."EndDate" >= CURRENT_DATE))
                  AND COALESCE((SELECT d."Degree" FROM core.degree_events d
                                WHERE d."MemberId" = l."MemberId" AND d."EffectiveDate" <= CURRENT_DATE
                                ORDER BY d."EffectiveDate" DESC, d."RecordedAtUtc" DESC LIMIT 1), 0) >= @degree
                  AND (SELECT COUNT(*) FROM core.member_identity_links x
                       WHERE x."Subject" = l."Subject" AND x."RevokedAtUtc" IS NULL) = 1
                ORDER BY l."Subject"
                LIMIT 5000;
                """;
            var degree = command.CreateParameter();
            degree.ParameterName = "@degree";
            degree.Value = minimumDegree;
            degree.DbType = DbType.Int32;
            command.Parameters.Add(degree);
            var list = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) list.Add(reader.GetString(0));
            return list;
        }
        finally
        {
            if (close) await connection.CloseAsync();
        }
    }
}
