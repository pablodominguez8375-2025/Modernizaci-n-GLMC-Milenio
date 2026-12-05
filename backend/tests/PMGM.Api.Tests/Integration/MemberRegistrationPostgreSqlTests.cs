using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class MemberRegistrationPostgreSqlTests
{
    [Fact]
    public async Task Registration_request_validates_blocks_duplicates_and_materializes_only_on_approval()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connection);
        using var client = factory.CreateClient();
        Guid orgId, otherOrgId, seededId;
        var rut = NewRut(); var existingRut = NewRut();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>(); await db.Database.MigrateAsync(ct);
            var org = new Organization { Name = "Alta ficticia", Number = $"ALTA-{Guid.NewGuid():N}", Type = "workshop" };
            var other = new Organization { Name = "Otro ficticio", Number = $"ALTB-{Guid.NewGuid():N}", Type = "workshop" };
            var existing = new Member { Person = new Person { FirstNames = "Existente", LastNames = "Ficticio", Rut = existingRut } };
            var seeded = new MemberRegistrationRequest
            {
                Organization = org, FirstNames = "Sembrado", LastNames = "Ficticio", Rut = rut, Grade = "master", MembershipType = "regular",
                StartDate = new DateOnly(2020, 1, 1), EvidenceReference = "ACTA-SEMBRADA", Status = "pending", RequestedBySubject = "otra-secretaria"
            };
            db.AddRange(org, other, existing, seeded);
            db.Memberships.Add(new PMGM.Api.Modules.Membership.Entities.Membership { Member = existing, Organization = other, MembershipType = "regular", Status = "active" });
            await db.SaveChangesAsync(ct);
            orgId = org.Id; otherOrgId = other.Id; seededId = seeded.Id;
        }
        object Body(string r, string grade = "master", Guid? org = null) => new
        {
            organizationId = org ?? orgId, firstNames = "Juan", lastNames = "Pérez", rut = r, email = "juan@example.test",
            grade, membershipType = "regular", startDate = "2020-03-01", evidenceReference = "ACTA-2020-03"
        };
        const string path = "/api/gestion-logial/altas-hermanos";
        // Decisión del Sponsor: la Secretaría no tiene carga masiva, solo carga manual.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/secretaria/talleres/{orgId}/cuadro/plantilla.xlsx", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/secretaria/talleres/{orgId}/cuadro/importar.xlsx", new MultipartFormDataContent(), ct)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Body("12345678-0"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Body(rut, "grandmaster"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(path, Body(rut, org: Guid.NewGuid()), ct)).StatusCode);
        // Pending request for the same RUT in the same Taller (seeded) blocks a second one.
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, Body(rut), ct)).StatusCode);
        // RUT already active in another Taller → transfer, not registration.
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, Body(existingRut), ct)).StatusCode);

        var okRut = NewRut();
        var created = await client.PostAsJsonAsync(path, Body(okRut), ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        var createdId = createdBody.GetProperty("id").GetGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            Assert.False(await db.People.AnyAsync(x => x.Rut == okRut, ct)); // nothing materialized while pending
        }
        // Same subject cannot decide its own request.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{path}/{createdId}/decision", new { decision = "approved", resolution = "Aprobada por revisión documental" }, ct)).StatusCode);
        // Short resolution rejected; invalid decision rejected.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{path}/{seededId}/decision", new { decision = "approved", resolution = "corta" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{path}/{seededId}/decision", new { decision = "maybe", resolution = "Resolución suficientemente larga" }, ct)).StatusCode);

        var approved = await client.PostAsJsonAsync($"{path}/{seededId}/decision", new { decision = "approved", resolution = "Aprobada con acta de iniciación" }, ct);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var person = await db.People.SingleAsync(x => x.Rut == rut, ct);
            var member = await db.Members.SingleAsync(x => x.PersonId == person.Id, ct);
            Assert.Equal("master", member.CurrentDegree);
            Assert.Single(await db.Memberships.Where(x => x.MemberId == member.Id && x.OrganizationId == orgId && x.Status == "active").ToListAsync(ct));
            Assert.Single(await db.InstitutionalStatusEvents.Where(x => x.MemberId == member.Id && x.EventType == "active").ToListAsync(ct));
        }
        // Already decided → 409; now the RUT exists in this Taller → duplicate.
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{path}/{seededId}/decision", new { decision = "rejected", resolution = "Intento posterior de rechazo" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, Body(rut), ct)).StatusCode);

        var list = await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"{path}?organizationId={orgId}&status=pending", ct);
        Assert.Equal(1, list.GetProperty("total").GetInt32());
    }

    private static string NewRut()
    {
        var body = Random.Shared.Next(20_000_000, 29_999_999);
        var sum = 0; var s = body.ToString();
        for (var i = 0; i < s.Length; i++) sum += (s[s.Length - 1 - i] - '0') * (2 + i % 6);
        var v = 11 - sum % 11;
        return $"{body}-{(v == 11 ? "0" : v == 10 ? "K" : v.ToString())}";
    }
}
