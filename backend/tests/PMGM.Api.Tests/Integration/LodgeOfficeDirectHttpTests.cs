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

/// <summary>Cargos del Taller: los registran y editan la Secretaría y el Venerable; sin aprobación; vencen a los 2 años por defecto.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class LodgeOfficeDirectHttpTests
{
    [Fact]
    public async Task Secretary_registers_office_with_two_year_default_and_secretary_or_venerable_edit_it()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);

        Guid organizationId, memberId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var organization = new Organization { Name = $"Taller Cargos CI {Guid.NewGuid():N}", Number = $"CG-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            var member = new Member { Person = new Person { FirstNames = "Hermano", LastNames = "Cargos CI" }, CurrentDegree = "master" };
            db.Organizations.Add(organization);
            db.Members.Add(member);
            db.Memberships.Add(new MembershipEntity { Member = member, Organization = organization, MembershipType = "regular", Status = MembershipCodes.MembershipStatus.Active });
            await db.SaveChangesAsync(ct);
            organizationId = organization.Id; memberId = member.Id;
        }

        HttpClient As(string role)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
            client.DefaultRequestHeaders.Add("X-Test-Organization", organizationId.ToString());
            return client;
        }
        var url = $"/api/secretaria/talleres/{organizationId}/hermanos/{memberId}/historia";
        var body = new { officeType = "orator", period = "2026-2028", startDate = new DateOnly(2026, 3, 1) };

        // El Orador no registra; el Venerable sí (Sponsor, 16-dic-2026), igual que la Secretaría.
        using var venerable = As(InstitutionalRoles.TallerVenerable);
        using var orator = As(InstitutionalRoles.TallerOrador);
        Assert.Equal(HttpStatusCode.Forbidden, (await orator.PostAsJsonAsync(url + "/cargos", body, ct)).StatusCode);
        var byVenerable = await venerable.PostAsJsonAsync(url + "/cargos", new { officeType = "tesorero", period = "2026-2028", startDate = new DateOnly(2026, 3, 1) }, ct);
        Assert.Equal(HttpStatusCode.Created, byVenerable.StatusCode);

        // La Secretaría registra: sin término, vence a los 2 años.
        using var secretary = As(InstitutionalRoles.TallerSecretaria);
        var created = await secretary.PostAsJsonAsync(url + "/cargos", body, ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var officeId = (await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("id").GetGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var office = await db.OfficeAssignments.SingleAsync(x => x.Id == officeId, ct);
            Assert.Equal(new DateOnly(2028, 3, 1), office.EndDate);
        }
        Assert.Equal(HttpStatusCode.Conflict, (await secretary.PostAsJsonAsync(url + "/cargos", body, ct)).StatusCode);

        // Venerable y Secretaría no vencen solos: sin término quedan abiertos hasta que se entregue el cargo.
        var warden = await secretary.PostAsJsonAsync(url + "/cargos", new { officeType = "venerable_maestro", period = "2026-2028", startDate = new DateOnly(2026, 3, 1) }, ct);
        Assert.Equal(HttpStatusCode.Created, warden.StatusCode);
        var wardenId = (await warden.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("id").GetGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            Assert.Null((await db.OfficeAssignments.SingleAsync(x => x.Id == wardenId, ct)).EndDate);
        }

        // Un alias inglés del mismo cargo y período es duplicado y no se guarda en inglés.
        Assert.Equal(HttpStatusCode.Conflict, (await secretary.PostAsJsonAsync(url + "/cargos", new { officeType = "worshipful_master", period = "2026-2028", startDate = new DateOnly(2026, 3, 1) }, ct)).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            Assert.Equal("venerable_maestro", (await db.OfficeAssignments.SingleAsync(x => x.Id == wardenId, ct)).OfficeType);
        }

        // El Venerable edita (sin aprobación); Orador no.
        var edit = new { officeType = "orator", period = "2026-2028", startDate = new DateOnly(2026, 3, 1), endDate = new DateOnly(2027, 12, 31) };
        Assert.Equal(HttpStatusCode.Forbidden, (await orator.PutAsJsonAsync($"{url}/cargos/{officeId}", edit, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await venerable.PutAsJsonAsync($"{url}/cargos/{officeId}", edit, ct)).StatusCode);
        var read = await venerable.GetAsync(url, ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await orator.GetAsync(url, ct)).StatusCode);

        await using var verify = factory.Services.CreateAsyncScope();
        var vdb = verify.ServiceProvider.GetRequiredService<PmgmDbContext>();
        Assert.Equal(new DateOnly(2027, 12, 31), (await vdb.OfficeAssignments.SingleAsync(x => x.Id == officeId, ct)).EndDate);
        Assert.True(await vdb.AuditEvents.AnyAsync(x => x.Action == "secretariat.office.updated", ct));

        // La Secretaría también edita.
        var back = new { officeType = "orator", period = "2026-2028", startDate = new DateOnly(2026, 3, 1), endDate = new DateOnly(2028, 3, 1) };
        Assert.Equal(HttpStatusCode.OK, (await secretary.PutAsJsonAsync($"{url}/cargos/{officeId}", back, ct)).StatusCode);
    }
}
