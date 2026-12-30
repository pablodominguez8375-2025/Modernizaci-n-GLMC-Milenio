using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Notifications;

namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>Avisos al Hermano (bandeja y, si corresponde, correo) sobre sus libros. Un aviso que falla nunca deshace el préstamo.</summary>
public sealed class PhysicalLoanNotifier(PmgmDbContext db, IInstitutionalNotificationService notifications, ILogger<PhysicalLoanNotifier> logger)
{
    public const string Template = "physical_library.loan";

    public async Task SendAsync(Guid memberId, Guid loanId, string key, string title, string detail, CancellationToken ct)
    {
        try
        {
            var subjects = await db.Database.SqlQuery<string>(
                $"SELECT DISTINCT \"Subject\" AS \"Value\" FROM core.member_identity_links WHERE \"MemberId\" = {memberId} AND \"RevokedAtUtc\" IS NULL").ToListAsync(ct);
            var emailOn = await db.PhysicalLoanSettings.AsNoTracking().Select(x => (bool?)x.EmailNotices).SingleOrDefaultAsync(ct) ?? true;
            var email = emailOn ? PhysicalLoanMail.CleanEmail(await db.Members.AsNoTracking().Where(m => m.Id == memberId).Select(m => m.Person.Email).SingleOrDefaultAsync(ct)) : null;
            if (subjects.Count == 0 && email is not null) subjects.Add($"member:{memberId:D}");
            var first = true;
            foreach (var subject in subjects)
            {
                // El correo sale una sola vez por aviso, aunque el Hermano tenga más de una identidad.
                var withMail = first && email is not null;
                first = false;
                var channels = withMail ? new[] { NotificationCodes.Channel.Internal, NotificationCodes.Channel.Email } : [NotificationCodes.Channel.Internal];
                await notifications.QueueAsync(new QueueNotificationCommand(Template, null, Template, subject, withMail ? email : null, channels,
                    new Dictionary<string, string?> { ["title"] = title, ["detail"] = detail }, $"physical-loan:{loanId:N}:{key}:{subject}", loanId.ToString("N"),
                    loanId.ToString(), "/my-books", false, null, false, null, "physical_book_loan", loanId.ToString()), ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "No se pudo enviar el aviso de Biblioteca física del préstamo {LoanId}.", loanId); }
    }
}

public static class PhysicalLoanNotices
{
    public static string Day(DateOnly date) => date.ToString("d 'de' MMMM", System.Globalization.CultureInfo.GetCultureInfo("es-CL"));

    /// <summary>Avisa vencimientos y atrasos, y libera los libros apartados que nadie retiró. Es seguro repetirla: cada aviso tiene su clave.</summary>
    public static async Task RunAsync(PmgmDbContext db, PhysicalLoanNotifier notifier, DateOnly today, CancellationToken ct)
    {
        var settings = await db.PhysicalLoanSettings.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PhysicalLoanSettings();
        var limit = today.AddDays(settings.NoticeDaysBefore);
        var due = await db.PhysicalBookLoans.AsNoTracking().Where(x => x.Status == PhysicalLoanStatus.Active && x.DueOn <= limit)
            .Select(x => new { x.Id, x.MemberId, x.DueOn, x.Book.Title, Place = x.Place.Name }).ToListAsync(ct);
        foreach (var x in due)
        {
            var on = x.DueOn!.Value;
            if (PhysicalLoanRules.NoticeStage(on, today, settings.NoticeDaysBefore) is not { } stage) continue;
            var (title, detail) = stage switch
            {
                "previo" => ("libro por devolver", $"Q:.H:., el libro «{x.Title}» debe devolverse hasta el {Day(on)} en la biblioteca de {x.Place}."),
                "hoy" => ("devolución para hoy", $"Q:.H:., hoy vence el plazo para devolver «{x.Title}» en la biblioteca de {x.Place}."),
                _ => ("libro atrasado", $"Q:.H:., el libro «{x.Title}» debía devolverse el {Day(on)}. Se agradece entregarlo en la biblioteca de {x.Place}, para que otro hermano de nuestra Orden pueda leerlo.")
            };
            await notifier.SendAsync(x.MemberId, x.Id, $"{on:yyyyMMdd}:{stage}", title, detail, ct);
        }

        var expired = await db.PhysicalBookLoans.AsNoTracking().Where(x => x.Status == PhysicalLoanStatus.Ready && x.PickupBy < today)
            .Select(x => new { x.Id, x.MemberId, x.Book.Title }).ToListAsync(ct);
        foreach (var x in expired)
        {
            var now = DateTimeOffset.UtcNow;
            var changed = await db.PhysicalBookLoans.Where(l => l.Id == x.Id && l.Status == PhysicalLoanStatus.Ready && l.PickupBy < today).ExecuteUpdateAsync(s => s
                .SetProperty(l => l.Status, PhysicalLoanStatus.Cancelled).SetProperty(l => l.CancelledBy, "expired").SetProperty(l => l.UpdatedAtUtc, now), ct);
            if (changed == 1) await notifier.SendAsync(x.MemberId, x.Id, "vencio-retiro", "pedido vencido", $"Q:.H:., venció el plazo para retirar «{x.Title}» y el libro quedó disponible. Si aún lo necesita, puede pedirlo de nuevo.", ct);
        }
    }
}

public sealed class PhysicalLoanNoticeWorker(IServiceScopeFactory scopes, ILogger<PhysicalLoanNoticeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await PhysicalLoanNotices.RunAsync(scope.ServiceProvider.GetRequiredService<PmgmDbContext>(), scope.ServiceProvider.GetRequiredService<PhysicalLoanNotifier>(), DynamicAccessEndpoints.Today(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "No se pudieron revisar los vencimientos de la Biblioteca física; se reintentará."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
