using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Gestión Logial: el Venerable (y demás oficiales) consultan el cuadro y la instrucción de su Taller; lo que es de la Secretaría sigue cerrado.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class LodgeOperationsReadOnlyOfficersHttpTests
{
    [Fact]
    public async Task Venerable_reads_members_and_instructions_of_own_workshop_but_not_other_workshops_or_visitors()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);

        Guid own, other;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var a = new Organization { Name = $"Taller Oficiales A {Guid.NewGuid():N}", Number = $"OA-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            var b = new Organization { Name = $"Taller Oficiales B {Guid.NewGuid():N}", Number = $"OB-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            db.Organizations.AddRange(a, b);
            await db.SaveChangesAsync(ct);
            own = a.Id; other = b.Id;
        }

        HttpClient As(string role, Guid organization)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
            client.DefaultRequestHeaders.Add("X-Test-Organization", organization.ToString());
            return client;
        }
        static async Task Expect(HttpStatusCode expected, HttpClient client, string url, CancellationToken token)
        {
            var actual = (await client.GetAsync(url, token)).StatusCode;
            Assert.True(expected == actual, $"{url}: esperado {expected}, obtenido {actual}");
        }
        string Base(Guid organization) => $"/api/gestion-logial/talleres/{organization}";

        foreach (var role in new[] { InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerOrador, InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerInmediatoExVenerable })
        {
            using var officer = As(role, own);
            await Expect(HttpStatusCode.OK, officer, Base(own) + "/miembros/opciones", ct);
            await Expect(HttpStatusCode.OK, officer, Base(own) + "/instrucciones", ct);
            // Otro Taller y visitantes (solo Secretaría): cerrados.
            await Expect(HttpStatusCode.Forbidden, officer, Base(other) + "/miembros/opciones", ct);
            await Expect(HttpStatusCode.Forbidden, officer, Base(other) + "/instrucciones", ct);
            await Expect(HttpStatusCode.Forbidden, officer, Base(own) + "/visitantes/opciones", ct);
        }

        // La ficha del Taller la consulta el Venerable de ese Taller.
        using var venerable = As(InstitutionalRoles.TallerVenerable, own);
        await Expect(HttpStatusCode.OK, venerable, $"/api/institutional/organizations/{own}/profile", ct);

        // La Secretaría sigue viendo los visitantes.
        using var secretary = As(InstitutionalRoles.TallerSecretaria, own);
        await Expect(HttpStatusCode.OK, secretary, Base(own) + "/visitantes/opciones", ct);
    }
}
