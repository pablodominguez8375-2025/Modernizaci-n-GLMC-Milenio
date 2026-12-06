using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.InstitutionalCalendar;
using PMGM.Api.Modules.InstitutionalCalendar.Entities;

namespace PMGM.Api.Modules.Notifications;

public interface ICalendarAnnouncementOutbox
{
    /// <summary>Marca como cumplido el aviso de la actividad (si había uno pendiente).</summary>
    Task CompleteAsync(Guid eventId, CancellationToken cancellationToken);

    /// <summary>Anota un intento fallido y programa el siguiente con espera creciente (o abandona tras el máximo).</summary>
    Task FailAsync(Guid eventId, string error, CancellationToken cancellationToken);

    /// <summary>Reintenta los avisos vencidos. Devuelve cuántos procesó.</summary>
    Task<int> ProcessDueAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed class CalendarAnnouncementOutbox(
    CalendarDbContext db,
    ICalendarActivityAnnouncer announcer,
    ILogger<CalendarAnnouncementOutbox> logger) : ICalendarAnnouncementOutbox
{
    public const int MaxAttempts = 8;
    private const int BatchSize = 20;
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    /// <summary>Espera antes del intento número <paramref name="attempts"/>: 2, 4, 8, 16, 32 y luego 60 minutos.</summary>
    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(Math.Min(60, Math.Pow(2, Math.Max(1, attempts))));

    public async Task CompleteAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var request = await db.CalendarAnnouncementRequests.FirstOrDefaultAsync(x => x.EventId == eventId, cancellationToken);
        if (request is null || request.Status == CalendarAnnouncementStatus.Completed)
        {
            return;
        }

        request.Status = CalendarAnnouncementStatus.Completed;
        request.LastError = null;
        request.CompletedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task FailAsync(Guid eventId, string error, CancellationToken cancellationToken)
    {
        var request = await db.CalendarAnnouncementRequests.FirstOrDefaultAsync(x => x.EventId == eventId, cancellationToken);
        if (request is null || request.Status != CalendarAnnouncementStatus.Pending)
        {
            return;
        }

        MarkFailed(request, error, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> ProcessDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<CalendarAnnouncementRequest> due;
        await using (var tx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            // SKIP LOCKED + arrendamiento: dos instancias nunca toman la misma solicitud, y una caída a medio
            // camino la deja de nuevo disponible cuando vence el arrendamiento.
            due = await db.CalendarAnnouncementRequests
                .FromSqlInterpolated($"""
                    SELECT * FROM core.calendar_announcement_requests
                    WHERE "Status" = 'pending' AND "NextAttemptAtUtc" <= {now}
                    ORDER BY "NextAttemptAtUtc" LIMIT {BatchSize}
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(cancellationToken);
            foreach (var request in due)
            {
                request.NextAttemptAtUtc = now.Add(Lease);
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        foreach (var request in due)
        {
            try
            {
                var calendarEvent = await db.CalendarEvents.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == request.EventId, cancellationToken);
                if (calendarEvent is not null)
                {
                    await announcer.AnnounceAsync(calendarEvent, cancellationToken);
                }

                // Si la actividad ya no existe o dejó de ser avisable, no hay nada que reintentar.
                request.Status = CalendarAnnouncementStatus.Completed;
                request.LastError = null;
                request.CompletedAtUtc = DateTimeOffset.UtcNow;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Reintento de aviso de la actividad {EventId} falló (intento {Attempt}).",
                    request.EventId, request.Attempts + 1);
                MarkFailed(request, exception.GetType().Name, DateTimeOffset.UtcNow);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return due.Count;
    }

    private static void MarkFailed(CalendarAnnouncementRequest request, string error, DateTimeOffset now)
    {
        request.Attempts++;
        request.LastError = error.Length > 500 ? error[..500] : error;
        if (request.Attempts >= MaxAttempts)
        {
            request.Status = CalendarAnnouncementStatus.Abandoned;
            return;
        }

        request.NextAttemptAtUtc = now.Add(Backoff(request.Attempts));
    }
}

public sealed class CalendarAnnouncementRetryWorker(IServiceScopeFactory scopes, ILogger<CalendarAnnouncementRetryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ICalendarAnnouncementOutbox>()
                    .ProcessDueAsync(DateTimeOffset.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "No se pudieron reintentar los avisos de actividades; se reintentará."); }
        }
    }
}
