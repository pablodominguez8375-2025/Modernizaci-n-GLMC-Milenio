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
}
