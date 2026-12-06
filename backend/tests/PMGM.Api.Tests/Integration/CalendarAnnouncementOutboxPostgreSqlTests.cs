using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.InstitutionalCalendar.Entities;
using PMGM.Api.Modules.Notifications;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class CalendarAnnouncementOutboxPostgreSqlTests
{
    [Fact]
    public void Backoff_grows_and_is_capped_at_one_hour()
    {
        Assert.Equal(TimeSpan.FromMinutes(2), CalendarAnnouncementOutbox.Backoff(1));
        Assert.Equal(TimeSpan.FromMinutes(8), CalendarAnnouncementOutbox.Backoff(3));
        Assert.Equal(TimeSpan.FromMinutes(60), CalendarAnnouncementOutbox.Backoff(7));
    }

    [Fact]
    public async Task Failed_announcement_is_retried_automatically_and_completes_once()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var baseFactory = await MigratedFactoryAsync(connection, ct);

        using var failing = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<ICalendarActivityAnnouncer, ThrowingAnnouncer>()));
        using var failingClient = failing.CreateClient();
        var eventId = await PublishAsync(failingClient, ct);

        var pending = await ReadRequestAsync(baseFactory, eventId, ct);
        Assert.Equal(CalendarAnnouncementStatus.Pending, pending.Status);
        Assert.Equal(1, pending.Attempts);
        Assert.True(pending.NextAttemptAtUtc > DateTimeOffset.UtcNow);

        // Aún no vence: el proceso no la toca.
        Assert.Equal(0, await ProcessAsync(baseFactory, DateTimeOffset.UtcNow, ct, eventId));

        // Vencida y con el servicio real: se completa; repetir no vuelve a procesarla.
        var later = DateTimeOffset.UtcNow.AddHours(2);
        Assert.Equal(1, await ProcessAsync(baseFactory, later, ct, eventId));
        var done = await ReadRequestAsync(baseFactory, eventId, ct);
        Assert.Equal(CalendarAnnouncementStatus.Completed, done.Status);
        Assert.NotNull(done.CompletedAtUtc);
        Assert.Null(done.LastError);
        Assert.Equal(0, await ProcessAsync(baseFactory, later.AddHours(1), ct, eventId));
    }

    [Fact]
    public async Task Persistent_failure_is_abandoned_after_the_maximum_attempts()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var baseFactory = await MigratedFactoryAsync(connection, ct);
        using var failing = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<ICalendarActivityAnnouncer, ThrowingAnnouncer>()));
        using var failingClient = failing.CreateClient();
        var eventId = await PublishAsync(failingClient, ct);

        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < CalendarAnnouncementOutbox.MaxAttempts + 2; i++)
        {
            now = now.AddHours(3);
            await ProcessAsync(failing, now, ct, eventId);
        }

        var request = await ReadRequestAsync(baseFactory, eventId, ct);
        Assert.Equal(CalendarAnnouncementStatus.Abandoned, request.Status);
        Assert.Equal(CalendarAnnouncementOutbox.MaxAttempts, request.Attempts);
        Assert.Equal("InvalidOperationException", request.LastError);

        // Abandonada: ya no se reintenta sola; el botón «Avisar de nuevo» sigue disponible y la completa.
        var client = baseFactory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/calendar/{eventId}/announce", null, ct)).StatusCode);
    }

    [Fact]
    public async Task Successful_publish_leaves_the_request_completed()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var baseFactory = await MigratedFactoryAsync(connection, ct);
        using var client = baseFactory.CreateClient();
        var eventId = await PublishAsync(client, ct, expectedStatus: "completed");

        var request = await ReadRequestAsync(baseFactory, eventId, ct);
        Assert.Equal(CalendarAnnouncementStatus.Completed, request.Status);
    }

    private static async Task<PmgmWebApplicationFactory> MigratedFactoryAsync(string connection, CancellationToken ct)
    {
        var factory = new PmgmWebApplicationFactory(connection);
        using (var warm = factory.CreateClient()) { }
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
        await scope.ServiceProvider.GetRequiredService<CalendarDbContext>().Database.MigrateAsync(ct);
        await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
        return factory;
    }

    private static async Task<Guid> PublishAsync(HttpClient client, CancellationToken ct, string expectedStatus = "failed")
    {
        var body = new
        {
            title = $"Actividad con reintento {Guid.NewGuid():N}", eventType = "activity",
            startsAtUtc = DateTimeOffset.UtcNow.AddDays(4), endsAtUtc = DateTimeOffset.UtcNow.AddDays(4).AddHours(2),
            timeZoneId = "America/Santiago", locationDisplay = "Sala", spaceId = (Guid?)null, organizationId = (Guid?)null,
            scopeType = "order", scopeReference = (string?)null, visibility = "institutional", status = "confirmed",
            occupancyOnlyWhenRestricted = false, responsibleSubject = (string?)null, grade = "apprentice", notifyMembers = true
        };
        var created = await client.PostAsJsonAsync("/api/calendar/manual", body, ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync(ct));
        Assert.Equal(expectedStatus, json.RootElement.GetProperty("announcement").GetProperty("status").GetString());
        return json.RootElement.GetProperty("event").GetProperty("id").GetGuid();
    }

    private static async Task<CalendarAnnouncementRequest> ReadRequestAsync(WebApplicationFactory<Program> factory, Guid eventId, CancellationToken ct)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CalendarDbContext>();
        return await db.CalendarAnnouncementRequests.AsNoTracking().SingleAsync(x => x.EventId == eventId, ct);
    }

    // Procesa con la fábrica indicada y devuelve cuántas solicitudes del evento (o en total) se tomaron.
    private static async Task<int> ProcessAsync(WebApplicationFactory<Program> factory, DateTimeOffset now, CancellationToken ct, Guid? onlyEvent = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<ICalendarAnnouncementOutbox>();
        var before = onlyEvent is null ? null : await ReadRequestAsync(factory, onlyEvent.Value, ct);
        var processed = await outbox.ProcessDueAsync(now, ct);
        if (before is null) return processed;
        var after = await ReadRequestAsync(factory, onlyEvent!.Value, ct);
        return after.Attempts != before.Attempts || after.Status != before.Status ? 1 : 0;
    }

    private sealed class ThrowingAnnouncer : ICalendarActivityAnnouncer
    {
        public Task<CalendarAnnouncementResult> AnnounceAsync(InstitutionalCalendarEvent calendarEvent, CancellationToken cancellationToken)
            => throw new InvalidOperationException("fallo simulado a mitad del aviso");
    }
}
