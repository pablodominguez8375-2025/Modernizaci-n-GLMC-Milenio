using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.GrandSecretariat.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Registrar la Tenida con templo: reserva directa, sin choques, liberada al cancelar y visible para la Gran Secretaría.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class LodgeMeetingTempleReservationHttpTests
{
    [Fact]
    public async Task Meeting_reserves_temple_directly_blocks_conflicts_and_releases_on_cancel()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new TempleReservationFactory(connectionString);

        Guid lodgeA, lodgeB, templeId, roomId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var a = new Organization { Name = $"Taller Templo A {Guid.NewGuid():N}", Number = $"TA-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            var b = new Organization { Name = $"Taller Templo B {Guid.NewGuid():N}", Number = $"TB-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            db.Organizations.AddRange(a, b);
            await db.SaveChangesAsync(ct);
            lodgeA = a.Id; lodgeB = b.Id;
            var gs = scope.ServiceProvider.GetRequiredService<GrandSecretariatDbContext>();
            var temple = new InstitutionalSpace { Code = "TT-" + Guid.NewGuid().ToString("N")[..8], Name = "Templo de prueba", SpaceType = "temple", Capacity = 50, Status = "active" };
            var room = new InstitutionalSpace { Code = "TR-" + Guid.NewGuid().ToString("N")[..8], Name = "Sala de prueba", SpaceType = "secretariat_room", Capacity = 10, Status = "active" };
            gs.InstitutionalSpaces.AddRange(temple, room);
            await gs.SaveChangesAsync(ct);
            templeId = temple.Id; roomId = room.Id;
        }

        HttpClient As(string role, Guid? organization)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
            if (organization is not null) client.DefaultRequestHeaders.Add("X-Test-Organization", organization.ToString());
            return client;
        }
        using var secA = As(InstitutionalRoles.TallerSecretaria, lodgeA);
        using var secB = As(InstitutionalRoles.TallerSecretaria, lodgeB);
        using var grand = As(InstitutionalRoles.GranSecretaria, null);
        object Meeting(Guid? space, string time, int? minutes = null, string modality = "in_person") => new
        {
            meetingDate = "2036-05-12", meetingType = "regular", grade = "all", modality,
            locationReference = space is null ? "Casa" : null, virtualAccessReference = modality == "virtual" ? "enlace-restringido" : null, startTime = time, durationMinutes = minutes, spaceId = space
        };
        string Url(Guid lodge) => $"/api/gestion-logial/talleres/{lodge}/tenidas";

        // Reserva directa: 19:00 a 22:00 (hora de Chile, verano = UTC-3).
        var created = await secA.PostAsJsonAsync(Url(lodgeA), Meeting(templeId, "19:00"), ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdJson = await created.Content.ReadFromJsonAsync<JsonElement>(ct);
        var meetingId = createdJson.GetProperty("id").GetGuid();
        Assert.Equal(templeId, createdJson.GetProperty("spaceId").GetGuid());
        Assert.Equal("Templo de prueba", createdJson.GetProperty("locationReference").GetString());
        var startsAt = createdJson.GetProperty("startsAtUtc").GetDateTimeOffset();
        Assert.Equal(TimeSpan.FromHours(3), createdJson.GetProperty("endsAtUtc").GetDateTimeOffset() - startsAt);

        // Otro Taller: el templo figura ocupado y no puede reservarlo; ve solo ocupado/libre, nunca quién.
        var from = Uri.EscapeDataString(startsAt.ToString("O")); var to = Uri.EscapeDataString(startsAt.AddHours(1).ToString("O"));
        var availability = await secB.GetAsync($"/api/secretaria/espacios/disponibilidad?fromUtc={from}&toUtc={to}", ct);
        Assert.Equal(HttpStatusCode.OK, availability.StatusCode);
        var availabilityText = await availability.Content.ReadAsStringAsync(ct);
        Assert.DoesNotContain("Taller Templo A", availabilityText);
        Assert.False(JsonDocument.Parse(availabilityText).RootElement.GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("id").GetGuid() == templeId).GetProperty("isAvailable").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await secB.PostAsJsonAsync(Url(lodgeB), Meeting(templeId, "20:00"), ct)).StatusCode);

        // Validaciones: hora obligatoria con templo, solo templos, solo presencial, duración razonable.
        Assert.Equal(HttpStatusCode.BadRequest, (await secB.PostAsJsonAsync(Url(lodgeB), Meeting(templeId, "7pm"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secB.PostAsJsonAsync(Url(lodgeB), Meeting(roomId, "10:00"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secB.PostAsJsonAsync(Url(lodgeB), Meeting(templeId, "10:00", modality: "virtual"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secB.PostAsJsonAsync(Url(lodgeB), Meeting(templeId, "10:00", 5), ct)).StatusCode);

        // Un horario que no se cruza sí se puede reservar (23:00 a 24:00 hora Chile ya no choca con 19:00-22:00).
        var later = await secB.PostAsJsonAsync(Url(lodgeB), Meeting(templeId, "22:30", 60), ct);
        Assert.Equal(HttpStatusCode.Created, later.StatusCode);

        // Gran Secretaría ve quién reservó qué.
        var listed = await grand.GetAsync($"/api/gran-secretaria/reservas?fromUtc={from}&toUtc={Uri.EscapeDataString(startsAt.AddDays(1).ToString("O"))}", ct);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var rows = (await listed.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("items").EnumerateArray().Where(x => x.GetProperty("spaceId").GetGuid() == templeId).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, x => x.GetProperty("organizationId").GetGuid() == lodgeA && x.GetProperty("purpose").GetString() == "tenida" && x.GetProperty("status").GetString() == "reserved");
        Assert.Equal(HttpStatusCode.Forbidden, (await secA.GetAsync($"/api/gran-secretaria/reservas?fromUtc={from}&toUtc={to}", ct)).StatusCode);

        // Otro Taller no puede cancelar la Tenida ajena; el dueño sí, y el templo queda libre.
        Assert.Equal(HttpStatusCode.Forbidden, (await secB.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/cancelar", null, ct)).StatusCode);
        var cancelled = await secA.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/cancelar", null, ct);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("cancelled", (await cancelled.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await secA.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/cancelar", null, ct)).StatusCode);
        var freed = await secB.GetFromJsonAsync<JsonElement>($"/api/secretaria/espacios/disponibilidad?fromUtc={from}&toUtc={to}", ct);
        Assert.True(freed.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == templeId).GetProperty("isAvailable").GetBoolean());
        Assert.Equal(HttpStatusCode.Created, (await secB.PostAsJsonAsync(Url(lodgeB), Meeting(templeId, "19:30", 60), ct)).StatusCode);

        // Una Tenida ya realizada no se cancela.
        var plain = await secA.PostAsJsonAsync(Url(lodgeA), new { meetingDate = "2036-05-20", meetingType = "regular", grade = "all", modality = "in_person", locationReference = "Casa" }, ct);
        Assert.Equal(HttpStatusCode.Created, plain.StatusCode);
        var plainId = (await plain.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await secA.PostAsync($"/api/gestion-logial/tenidas/{plainId}/realizar", null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await secA.PostAsync($"/api/gestion-logial/tenidas/{plainId}/cancelar", null, ct)).StatusCode);
    }
}

internal sealed class TempleReservationFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<PmgmDbContext>();
            services.RemoveAll<DbContextOptions<PmgmDbContext>>();
            services.RemoveAll<LodgeManagementDbContext>();
            services.RemoveAll<DbContextOptions<LodgeManagementDbContext>>();
            services.RemoveAll<GrandSecretariatDbContext>();
            services.RemoveAll<DbContextOptions<GrandSecretariatDbContext>>();
            services.AddDbContext<PmgmDbContext>(options => options.UseNpgsql(connectionString));
            services.AddDbContext<LodgeManagementDbContext>(options => options.UseNpgsql(connectionString));
            services.AddDbContext<GrandSecretariatDbContext>(options => options.UseNpgsql(connectionString));
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = LodgeManagementTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = LodgeManagementTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = LodgeManagementTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, LodgeManagementTestAuthenticationHandler>(LodgeManagementTestAuthenticationHandler.SchemeName, _ => { });
        });
    }
}
