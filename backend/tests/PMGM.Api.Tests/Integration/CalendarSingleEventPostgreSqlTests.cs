using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.InstitutionalCalendar;
using PMGM.Api.Modules.InstitutionalCalendar.Entities;
using PMGM.Api.Modules.Notifications;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class CalendarSingleEventPostgreSqlTests
{
    [Fact]
    public async Task Single_event_endpoint_returns_visible_activity_and_404_for_unknown_id()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connection);
        using var client = factory.CreateClient();
        Guid eventId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
            var calendarDb = scope.ServiceProvider.GetRequiredService<CalendarDbContext>();
            await calendarDb.Database.MigrateAsync(ct);
            var row = new InstitutionalCalendarEvent
            {
                Title = "Docencia de Aprendices (QA)", EventType = "lodge_instruction_day", Grade = CalendarCodes.Grade.Apprentice,
                StartsAtUtc = DateTimeOffset.UtcNow.AddDays(3), EndsAtUtc = DateTimeOffset.UtcNow.AddDays(3).AddHours(2),
                ScopeType = CalendarCodes.ScopeType.Order, Visibility = CalendarCodes.Visibility.Institutional,
                Status = CalendarCodes.Status.Confirmed, SourceModule = "qa", SourceEntityType = "meeting",
                SourceEntityId = Guid.NewGuid().ToString("N")
            };
            calendarDb.CalendarEvents.Add(row);
            await calendarDb.SaveChangesAsync(ct);
            eventId = row.Id;
        }

        var ok = await client.GetAsync($"/api/calendar/{eventId}", ct);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.True(ok.Headers.CacheControl?.NoStore);
        Assert.True(ok.Headers.CacheControl?.Private);
        using var json = JsonDocument.Parse(await ok.Content.ReadAsStringAsync(ct));
        Assert.Equal(eventId, json.RootElement.GetProperty("id").GetGuid());
        Assert.Equal("Docencia de Aprendices (QA)", json.RootElement.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/calendar/{Guid.NewGuid()}", ct)).StatusCode);
    }

    [Fact]
    public async Task Publishing_survives_a_failed_announcement_and_announce_recovers_without_duplicates()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var baseFactory = new PmgmWebApplicationFactory(connection);
        using (var warm = baseFactory.CreateClient()) { }
        await using (var scope = baseFactory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<CalendarDbContext>().Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
        }

        var body = new
        {
            title = $"Actividad con aviso fallido {Guid.NewGuid():N}", eventType = "activity",
            startsAtUtc = DateTimeOffset.UtcNow.AddDays(4), endsAtUtc = DateTimeOffset.UtcNow.AddDays(4).AddHours(2),
            timeZoneId = "America/Santiago", locationDisplay = "Sala", spaceId = (Guid?)null, organizationId = (Guid?)null,
            scopeType = "order", scopeReference = (string?)null, visibility = "institutional", status = "confirmed",
            occupancyOnlyWhenRestricted = false, responsibleSubject = (string?)null, grade = "apprentice", notifyMembers = true
        };

        using var failing = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<ICalendarActivityAnnouncer, ThrowingAnnouncer>()));
        using var failingClient = failing.CreateClient();
        var created = await failingClient.PostAsJsonAsync("/api/calendar/manual", body, ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync(ct));
        var eventId = json.RootElement.GetProperty("event").GetProperty("id").GetGuid();
        Assert.Equal("failed", json.RootElement.GetProperty("announcement").GetProperty("status").GetString());

        // Con el servicio real, /announce recupera; repetirlo no duplica.
        using var client = baseFactory.CreateClient();
        var first = await client.PostAsync($"/api/calendar/{eventId}/announce", null, ct);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await client.PostAsync($"/api/calendar/{eventId}/announce", null, ct);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync(ct));
        Assert.Equal(0, secondJson.RootElement.GetProperty("queued").GetInt32());
    }

    private sealed class ThrowingAnnouncer : ICalendarActivityAnnouncer
    {
        public Task<CalendarAnnouncementResult> AnnounceAsync(InstitutionalCalendarEvent calendarEvent, CancellationToken cancellationToken)
            => throw new InvalidOperationException("fallo simulado a mitad del aviso");
    }
}
