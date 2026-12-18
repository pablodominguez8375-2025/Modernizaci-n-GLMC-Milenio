using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using MembershipEntity = PMGM.Api.Modules.Membership.Entities.Membership;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Regresión 16-dic-2026: «Ficha del Taller» daba 500 al Venerable cuando el Taller tenía Maestros (OrderBy sobre un record no traducible por EF).</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class LodgeSummaryAccessHttpTests
{
    [Fact]
    public async Task Venerable_lists_eligible_masters_with_names_ordered_without_server_error()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);

        Guid organizationId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var organization = new Organization { Name = $"Taller Resumen CI {Guid.NewGuid():N}", Number = $"RS-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            db.Organizations.Add(organization);
            foreach (var (first, last) in new[] { ("Zeta", "Maestro CI"), ("Alfa", "Maestro CI") })
            {
                var member = new Member { Person = new Person { FirstNames = first, LastNames = last }, CurrentDegree = "master" };
                db.Members.Add(member);
                db.Memberships.Add(new MembershipEntity { Member = member, Organization = organization, MembershipType = "regular", Status = MembershipCodes.MembershipStatus.Active });
                db.DegreeEvents.Add(new DegreeEvent { Member = member, OrganizationId = organization.Id, Degree = "master", EventType = "exaltation", EffectiveDate = new DateOnly(2020, 1, 1) });
            }
            await db.SaveChangesAsync(ct);
            organizationId = organization.Id;
        }

        using var venerable = factory.CreateClient();
        venerable.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.TallerVenerable);
        venerable.DefaultRequestHeaders.Add("X-Test-Organization", organizationId.ToString());
        var response = await venerable.GetAsync($"/api/institutional/organizations/{organizationId}/summary-access", ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var names = (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct))
            .GetProperty("eligibleMasters").EnumerateArray().Select(x => x.GetProperty("displayName").GetString()).ToArray();
        Assert.Equal(new[] { "Alfa Maestro CI", "Zeta Maestro CI" }, names);
    }

    [Fact]
    public async Task Organization_options_list_the_users_own_workshop_first_when_they_also_read_the_whole_order()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);

        Guid ownId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var suffix = Guid.NewGuid().ToString("N")[..6];
            var own = new Organization { Name = $"Taller Propio {suffix}", Number = "9" + suffix[..4], Type = "workshop" };
            db.Organizations.AddRange(
                new Organization { Name = $"Taller Ajeno {suffix}", Number = "1" + suffix[..4], Type = "workshop" },
                own);
            await db.SaveChangesAsync(ct);
            ownId = own.Id;
        }

        // Venerable del Taller propio + cargo de la Orden (lee toda la Orden): su Taller debe ir primero, no «Gran Logia».
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranLogiaAdmin);
        client.DefaultRequestHeaders.Add("X-Test-Organization", ownId.ToString());
        var response = await client.GetAsync("/api/institutional/organizations/options", ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var first = (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("items")[0];
        Assert.Equal(ownId, first.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Grand_treasurer_can_open_the_ceremony_queue_that_the_session_menu_offers()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranTesoreria);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/institutional/ceremonias/bandeja", ct)).StatusCode);
    }
}
