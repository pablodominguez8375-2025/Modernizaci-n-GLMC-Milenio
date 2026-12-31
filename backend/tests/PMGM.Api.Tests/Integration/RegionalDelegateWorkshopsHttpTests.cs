using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.RegionalDelegates;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Delegado Regional: consulta de solo lectura de los Talleres de las ciudades de sus Delegaciones; los demás Talleres y otros roles quedan cerrados.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class RegionalDelegateWorkshopsHttpTests
{
    private const string Subject = "ci-lodge-admin";

    [Fact]
    public async Task Delegate_reads_only_workshops_of_assigned_cities_and_nothing_else_can()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var cityIn = $"Ciudad Prueba {suffix}";
        var cityOut = $"Otra Ciudad {suffix}";
        Guid inside, outside;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var grand = new Organization { Name = $"Gran Logia {suffix}", Number = $"GL-{suffix}", Type = "grand_lodge" };
            var a = new Organization { Name = $"Taller A {suffix}", Number = $"A-{suffix}", Type = "workshop", City = cityIn };
            var b = new Organization { Name = $"Taller B {suffix}", Number = $"B-{suffix}", Type = "workshop", City = cityOut };
            var person = new Person { FirstNames = "Delegado", LastNames = $"Prueba {suffix}", Rut = $"1{suffix}-1", Email = $"delegado.{suffix}@example.invalid" };
            var member = new Member { Person = person };
            var brother = new Member { Person = new Person { FirstNames = "Hermano", LastNames = $"Sintético {suffix}", Rut = $"2{suffix}-2", Email = $"hermano.{suffix}@example.invalid" }, CurrentDegree = "master" };
            db.AddRange(grand, a, b, member, brother);
            await db.SaveChangesAsync(ct);
            db.Memberships.Add(new Membership { MemberId = brother.Id, OrganizationId = a.Id, MembershipType = "regular", Status = "active", StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-2) });
            var office = new OfficeAssignment { MemberId = member.Id, OrganizationId = grand.Id, OfficeType = RegionalDelegateRules.OfficeCode, Period = "2026", StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30) };
            var delegation = new RegionalDelegation { Name = $"Delegación {suffix}", NameKey = RegionalDelegateRules.Key($"Delegación {suffix}"), UpdatedBySubject = Subject };
            db.AddRange(office, delegation);
            await db.SaveChangesAsync(ct);
            db.RegionalDelegationCities.Add(new RegionalDelegationCity { DelegationId = delegation.Id, City = cityIn, CityKey = RegionalDelegateRules.Key(cityIn) });
            db.RegionalDelegateDelegations.Add(new RegionalDelegateDelegation { OfficeAssignmentId = office.Id, DelegationId = delegation.Id, AssignedBySubject = Subject });
            await db.SaveChangesAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM core.member_identity_links WHERE \"Subject\" = {Subject}", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject", "RevokedAtUtc")
                VALUES ({Guid.NewGuid()}, {member.Id}, {"ci-issuer"}, {Subject}, {DateTimeOffset.UtcNow}, {Subject}, NULL)
                """, ct);
            inside = a.Id; outside = b.Id;
        }

        HttpClient As(string role)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
            return client;
        }
        string Url(Guid id, string what) => $"/api/delegado-regional/talleres/{id}/{what}";
        try
        {
            using var delegado = As(InstitutionalRoles.DelegadoRegional);
            foreach (var what in new[] { "resumen", "hermanos", "cargos", "asistencia", "docencia" })
            {
                Assert.Equal(HttpStatusCode.OK, (await delegado.GetAsync(Url(inside, what), ct)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await delegado.GetAsync(Url(outside, what), ct)).StatusCode);
            }
            // Los hermanos se listan sin RUT ni contactos.
            var body = await (await delegado.GetAsync(Url(inside, "hermanos"), ct)).Content.ReadAsStringAsync(ct);
            Assert.Contains($"Sintético {suffix}", body);
            Assert.DoesNotContain($"2{suffix}-2", body);
            Assert.DoesNotContain("example.invalid", body);
            using var summary = JsonDocument.Parse(await (await delegado.GetAsync(Url(inside, "resumen"), ct)).Content.ReadAsStringAsync(ct));
            Assert.Equal(1, summary.RootElement.GetProperty("brothers").GetInt32());
            // Sin vínculo con una ficha de Hermano que tenga el cargo, la consulta queda cerrada (aunque el token traiga el rol).
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.ExecuteSqlInterpolatedAsync($"DELETE FROM core.member_identity_links WHERE \"Subject\" = {Subject}", ct);
            Assert.Equal(HttpStatusCode.Forbidden, (await delegado.GetAsync(Url(inside, "resumen"), ct)).StatusCode);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM core.member_identity_links WHERE \"Subject\" = {Subject}", ct);
        }
    }
}
