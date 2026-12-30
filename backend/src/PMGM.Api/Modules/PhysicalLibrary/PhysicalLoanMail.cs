using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Notifications;
using PMGM.Api.Modules.Notifications.Entities;
using PMGM.Api.Modules.SystemConfiguration;

namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>Reglas puras del correo de la Biblioteca física (se prueban sin base de datos ni red).</summary>
public static class PhysicalLoanMail
{
    public const int MaxAttempts = 5;
    public const int BatchSize = 50;
    public const string Provider = "google-smtp";
    public const string FailureCode = "SMTP_FAILED";

    /// <summary>Correo usable o null: sin espacios y con una sola arroba.</summary>
    public static string? CleanEmail(string? value)
    {
        var email = value?.Trim();
        return !string.IsNullOrWhiteSpace(email) && email.Length <= 320 && email.Count(c => c == '@') == 1 && !email.Any(char.IsWhiteSpace) ? email : null;
    }

    public static string Compose(string detail)
        => detail.Trim() + "\n\nBiblioteca física de nuestra Orden\nProyecto Centenario — Gran Logia Mixta de Chile\n\nEste es un aviso automático; no es necesario responderlo.\n";

    /// <summary>Espera antes del siguiente intento: 15, 30, 45 y 60 minutos.</summary>
    public static TimeSpan RetryDelay(int attemptsDone) => TimeSpan.FromMinutes(15 * Math.Clamp(attemptsDone, 1, 4));

    /// <summary>Estado de la entrega tras un intento.</summary>
    public static string StatusAfter(bool sent, int attemptsDone)
        => sent ? NotificationCodes.DeliveryStatus.Delivered : attemptsDone >= MaxAttempts ? NotificationCodes.DeliveryStatus.DeadLetter : NotificationCodes.DeliveryStatus.Failed;
}

/// <summary>
/// Envía por correo los avisos de préstamo que quedaron en cola. Usa el correo del sistema (Google SMTP de «Parámetros»);
/// si no está configurado, deja los avisos en cola y reintenta más tarde. Solo atiende esta plantilla: no toca otros avisos.
/// </summary>
public sealed class PhysicalLoanMailWorker(IServiceScopeFactory scopes, ILogger<PhysicalLoanMailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await RunAsync(scope.ServiceProvider.GetRequiredService<NotificationDbContext>(), scope.ServiceProvider.GetRequiredService<PmgmDbContext>(),
                    scope.ServiceProvider.GetRequiredService<SystemMailCredentialVault>(), scope.ServiceProvider.GetRequiredService<ISystemMailSender>(), logger, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "No se pudieron enviar los correos de la Biblioteca física; se reintentará."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public static async Task<int> RunAsync(NotificationDbContext notifications, PmgmDbContext db, SystemMailCredentialVault vault, ISystemMailSender sender, ILogger logger, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var due = await notifications.NotificationDeliveries.Include(x => x.NotificationMessage)
            .Where(x => x.Channel == NotificationCodes.Channel.Email
                && (x.Status == NotificationCodes.DeliveryStatus.Queued || x.Status == NotificationCodes.DeliveryStatus.Failed)
                && x.AttemptCount < PhysicalLoanMail.MaxAttempts && x.ScheduledAtUtc <= now
                && x.NotificationMessage.TypeCode == PhysicalLoanNotifier.Template && x.NotificationMessage.RecipientEmail != null)
            .OrderBy(x => x.ScheduledAtUtc).Take(PhysicalLoanMail.BatchSize).ToListAsync(ct);
        if (due.Count == 0) return 0;

        GoogleSmtpConfiguration? smtp;
        try { smtp = await GoogleSmtpPolicy.ResolveAsync(db, vault, ct); }
        catch (InvalidOperationException) { smtp = null; }
        if (smtp is null)
        {
            logger.LogInformation("Hay {Count} avisos de Biblioteca física por enviar, pero el correo del sistema no está configurado.", due.Count);
            return 0;
        }

        var sent = 0;
        foreach (var delivery in due)
        {
            var ok = false;
            try
            {
                await sender.SendAsync(smtp, delivery.NotificationMessage.RecipientEmail!, delivery.NotificationMessage.Subject, PhysicalLoanMail.Compose(delivery.NotificationMessage.Body), ct);
                ok = true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Nunca se registra el destinatario ni el detalle del servidor de correo.
                logger.LogWarning("No se pudo enviar un correo de Biblioteca física (entrega {DeliveryId}).", delivery.Id);
            }

            var at = DateTimeOffset.UtcNow;
            delivery.AttemptCount++;
            delivery.Status = PhysicalLoanMail.StatusAfter(ok, delivery.AttemptCount);
            delivery.Provider = PhysicalLoanMail.Provider;
            delivery.LastErrorCode = ok ? null : PhysicalLoanMail.FailureCode;
            delivery.DeliveredAtUtc = ok ? at : null;
            if (!ok && delivery.Status == NotificationCodes.DeliveryStatus.Failed) delivery.ScheduledAtUtc = at + PhysicalLoanMail.RetryDelay(delivery.AttemptCount);
            delivery.Attempts.Add(new NotificationDeliveryAttempt
            {
                NotificationDeliveryId = delivery.Id, AttemptNumber = delivery.AttemptCount, Status = delivery.Status,
                Provider = PhysicalLoanMail.Provider, ErrorCode = delivery.LastErrorCode, DeliveredAtUtc = delivery.DeliveredAtUtc
            });
            if (ok) sent++;
        }

        await notifications.SaveChangesAsync(ct);
        return sent;
    }
}
