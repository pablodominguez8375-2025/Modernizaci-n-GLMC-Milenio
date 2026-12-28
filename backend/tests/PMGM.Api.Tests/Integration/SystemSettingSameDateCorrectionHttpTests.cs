using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.SystemConfiguration;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Issue #1301: un valor cargado hoy se puede corregir hoy, sin perder el historial.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class SystemSettingSameDateCorrectionHttpTests
{
    private const string Code = GoogleSmtpPolicy.HostCode;

    [Fact]
    public async Task Same_day_correction_supersedes_the_previous_version_and_keeps_history_and_audit()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(cs);
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
        await db.Database.MigrateAsync(ct);
        db.InstitutionalRuleSettings.RemoveRange(await db.InstitutionalRuleSettings.Where(x => x.Code == Code).ToArrayAsync(ct));
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
            DateTimeOffset.UtcNow, "America/Santiago").DateTime);
        var postUrl = "/api/system/settings/" + Code;
        var url = postUrl + "/versions";
        try
        {
            using (var first = await client.PostAsJsonAsync(postUrl,
                new { value = "smtp.google.com", effectiveFrom = today, sourceReference = "Carga inicial" }, ct))
                Assert.Equal(HttpStatusCode.Created, first.StatusCode);

            using (var fix = await client.PostAsJsonAsync(postUrl,
                new { value = "smtp.gmail.com", effectiveFrom = today, sourceReference = "Corrección de tipeo" }, ct))
                Assert.Equal(HttpStatusCode.Created, fix.StatusCode);
            using (var fixAgain = await client.PostAsJsonAsync(postUrl,
                new { value = "smtp.gmail.com ", effectiveFrom = today, sourceReference = "Segunda corrección" }, ct))
                Assert.Equal(HttpStatusCode.Created, fixAgain.StatusCode);

            var rows = await db.InstitutionalRuleSettings.AsNoTracking().Where(x => x.Code == Code).ToListAsync(ct);
            Assert.Equal(3, rows.Count);
            Assert.Single(rows, x => x.Status == "active");
            Assert.Equal("smtp.gmail.com", rows.Single(x => x.Status == "active").Value);
            Assert.Equal(2, rows.Count(x => x.Status == "superseded"));
            Assert.Contains(rows, x => x.Status == "superseded" && x.Value == "smtp.google.com");

            using (var history = await client.GetAsync(url, ct))
            {
                Assert.Equal(HttpStatusCode.OK, history.StatusCode);
                var json = await history.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
                Assert.Equal(3, json.GetProperty("total").GetInt32());
            }
            using (var current = await client.GetAsync("/api/system/settings/", ct))
            {
                var text = await current.Content.ReadAsStringAsync(ct);
                Assert.Contains("smtp.gmail.com", text);
                Assert.DoesNotContain("smtp.google.com", text);
            }
            var ids = rows.Select(r => r.Id.ToString()).ToList();
            Assert.Equal(2, await db.AuditEvents.AsNoTracking().CountAsync(x =>
                x.Action == "system.setting.version_superseded" && ids.Contains(x.EntityId), ct));

            // Con una versión posterior ya registrada, la corrección del mismo día ya no corresponde.
            using (var later = await client.PostAsJsonAsync(postUrl,
                new { value = "smtp.gmail.com", effectiveFrom = today.AddDays(5), sourceReference = "Cambio programado" }, ct))
                Assert.Equal(HttpStatusCode.Created, later.StatusCode);
            using (var tooLate = await client.PostAsJsonAsync(postUrl,
                new { value = "smtp.otro.cl", effectiveFrom = today, sourceReference = "Debe rechazarse" }, ct))
                Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);
        }
        finally
        {
            db.ChangeTracker.Clear();
            db.InstitutionalRuleSettings.RemoveRange(await db.InstitutionalRuleSettings.Where(x => x.Code == Code).ToArrayAsync(ct));
            await db.SaveChangesAsync(ct);
        }
    }
}
