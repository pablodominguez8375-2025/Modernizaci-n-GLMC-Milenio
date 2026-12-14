using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class MemberLoadedDegreeFallbackPostgreSqlTests
{
    [Fact]
    public async Task Directory_and_profile_show_the_degree_loaded_by_the_initial_load_when_there_are_no_degree_events()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();

        Guid orgId, loadedId, withEventId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var org = new Organization { Name = $"Taller Grado {Guid.NewGuid():N}"[..40], Number = Guid.NewGuid().ToString("N")[..8], Type = "workshop" };
            // Como la carga inicial: grado en la ficha, sin eventos de grado.
            var loaded = new Member { Person = new Person { FirstNames = "Cargado", LastNames = "Inicial" }, CurrentDegree = "fellowcraft", InstitutionalNumber = $"GD-{Guid.NewGuid():N}"[..20] };
            // Con historial: manda el último evento de grado.
            var withEvent = new Member { Person = new Person { FirstNames = "Con", LastNames = "Historial" }, CurrentDegree = "apprentice", InstitutionalNumber = $"GE-{Guid.NewGuid():N}"[..20] };
            foreach (var m in new[] { loaded, withEvent })
                db.Add(new Membership { Member = m, Organization = org, MembershipType = "regular", StartDate = new DateOnly(2020, 1, 10), Status = MembershipCodes.MembershipStatus.Active });
            db.Add(new DegreeEvent { Member = withEvent, Organization = org, Degree = "master", EventType = MembershipCodes.DegreeEvent.Exaltation, EffectiveDate = new DateOnly(2022, 5, 1) });
            await db.SaveChangesAsync(ct);
            orgId = org.Id; loadedId = loaded.Id; withEventId = withEvent.Id;
        }

        using var list = await client.GetAsync($"/api/members?organizationId={orgId}", ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var json = await list.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var items = json.TryGetProperty("items", out var arr) ? arr : json;
        string? DegreeOf(Guid id) => items.EnumerateArray().Single(x => x.GetProperty("memberId").GetGuid() == id).GetProperty("currentDegree").GetString();
        Assert.Equal("fellowcraft", DegreeOf(loadedId));
        Assert.Equal("master", DegreeOf(withEventId));

        using var profile = await client.GetAsync($"/api/members/{loadedId}/profile", ct);
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        var p = await profile.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        Assert.Equal("fellowcraft", p.GetProperty("current").GetProperty("degree").GetProperty("degree").GetString());
    }
}
