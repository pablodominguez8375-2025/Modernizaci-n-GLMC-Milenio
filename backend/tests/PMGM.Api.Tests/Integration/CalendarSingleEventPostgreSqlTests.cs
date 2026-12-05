using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.InstitutionalCalendar;
using PMGM.Api.Modules.InstitutionalCalendar.Entities;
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
}
