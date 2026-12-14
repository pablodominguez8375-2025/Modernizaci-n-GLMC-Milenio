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

/// <summary>Inventario del Taller: lo lleva el Maestro de Ceremonias de ese Taller; otros perfiles solo consultan o no entran.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class LodgeInventoryHttpTests
{
    [Fact]
    public async Task Master_of_ceremonies_registers_edits_and_retires_items_and_other_profiles_are_limited()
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
            var a = new Organization { Name = $"Taller Inventario A {Guid.NewGuid():N}", Number = $"IA-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            var b = new Organization { Name = $"Taller Inventario B {Guid.NewGuid():N}", Number = $"IB-{Guid.NewGuid():N}"[..10], Type = "workshop" };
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
        string Url(Guid organization, string suffix = "") => $"/api/inventario/talleres/{organization}/bienes{suffix}";
        var item = new { name = "  Sillas de Columna  ", description = "Juego de 20", category = "furniture", quantity = 20, condition = "good", acquisitionKind = "purchase", acquiredOn = "2026-03-10", evidenceReference = "Factura 4471" };

        using var master = As(InstitutionalRoles.TallerMaestroCeremonias, own);
        var created = await master.PostAsJsonAsync(Url(own), item, ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdJson = await created.Content.ReadFromJsonAsync<JsonElement>(ct);
        var id = createdJson.GetProperty("id").GetGuid();
        Assert.Equal("Sillas de Columna", createdJson.GetProperty("name").GetString());

        // Un bien «existente» (anterior al sistema) no lleva fecha aunque se envíe una.
        var initial = await master.PostAsJsonAsync(Url(own), new { name = "Mandiles", category = "regalia", quantity = 12, condition = "regular", acquisitionKind = "initial", acquiredOn = "2020-01-01" }, ct);
        Assert.Equal(HttpStatusCode.Created, initial.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await initial.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("acquiredOn").ValueKind);

        // Validaciones.
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url(own), new { name = "X", category = "furniture", quantity = 1, condition = "good", acquisitionKind = "purchase", acquiredOn = "2026-01-01" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url(own), new { name = "Mesa", category = "furniture", quantity = 0, condition = "good", acquisitionKind = "purchase", acquiredOn = "2026-01-01" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url(own), new { name = "Mesa", category = "furniture", quantity = 1, condition = "good", acquisitionKind = "purchase", acquiredOn = "2999-01-01" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url(own), new { name = "Mesa", category = "otro", quantity = 1, condition = "good", acquisitionKind = "purchase", acquiredOn = "2026-01-01" }, ct)).StatusCode);

        // Edición de estado.
        var updated = await master.PutAsJsonAsync(Url(own, $"/{id}"), new { name = "Sillas de Columna", category = "furniture", quantity = 18, condition = "deteriorated" }, ct);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("deteriorated", (await updated.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("condition").GetString());

        // Baja: la donación exige el Taller receptor; no puede ser anterior a la adquisición.
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url(own, $"/{id}/baja"), new { disposalKind = "donation", disposedOn = "2026-06-01" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url(own, $"/{id}/baja"), new { disposalKind = "loss", disposedOn = "2026-01-01" }, ct)).StatusCode);
        var disposed = await master.PostAsJsonAsync(Url(own, $"/{id}/baja"), new { disposalKind = "donation", disposedOn = "2026-06-01", disposalNote = "Taller hermano" }, ct);
        Assert.Equal(HttpStatusCode.OK, disposed.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.PostAsJsonAsync(Url(own, $"/{id}/baja"), new { disposalKind = "loss", disposedOn = "2026-06-02" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.PutAsJsonAsync(Url(own, $"/{id}"), new { name = "Sillas", category = "furniture", quantity = 1, condition = "good" }, ct)).StatusCode);

        var active = await master.GetFromJsonAsync<JsonElement>(Url(own), ct);
        Assert.True(active.GetProperty("canManage").GetBoolean());
        Assert.Equal(1, active.GetProperty("activeItems").GetInt32());
        Assert.Equal(1, active.GetProperty("disposedItems").GetInt32());
        Assert.Single(active.GetProperty("items").EnumerateArray());
        var retired = await master.GetFromJsonAsync<JsonElement>(Url(own) + "?estado=baja", ct);
        Assert.Equal("donation", Assert.Single(retired.GetProperty("items").EnumerateArray()).GetProperty("disposalKind").GetString());

        // Otro Taller: el Maestro de Ceremonias de un Taller no toca el de otro.
        Assert.Equal(HttpStatusCode.Forbidden, (await master.GetAsync(Url(other), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await master.PostAsJsonAsync(Url(other), item, ct)).StatusCode);

        // Consulta: Venerable, Tesorería y Orador leen pero no escriben.
        foreach (var role in new[] { InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerTesoreria, InstitutionalRoles.TallerOrador })
        {
            using var reader = As(role, own);
            var read = await reader.GetFromJsonAsync<JsonElement>(Url(own), ct);
            Assert.False(read.GetProperty("canManage").GetBoolean());
            Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync(Url(own), item, ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync(Url(own, $"/{id}/baja"), new { disposalKind = "loss", disposedOn = "2026-06-02" }, ct)).StatusCode);
        }

        // Secretaría y Primer Vigilante no ven el inventario.
        foreach (var role in new[] { InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerHospitalaria })
        {
            using var denied = As(role, own);
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync(Url(own), ct)).StatusCode);
        }

        // Gran Orador: consulta cualquier Taller, sin escritura.
        using var grandOrator = factory.CreateClient();
        grandOrator.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranOrador);
        Assert.Equal(HttpStatusCode.OK, (await grandOrator.GetAsync(Url(own), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await grandOrator.GetAsync(Url(other), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await grandOrator.PostAsJsonAsync(Url(own), item, ct)).StatusCode);

        // El administrador técnico no sustituye al Maestro de Ceremonias.
        using var admin = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Url(own), item, ct)).StatusCode);
    }
}
