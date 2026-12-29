using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Registro de cargos de la Orden (/api/orden/cargos): quién puede, respaldo, solapes, autoasignación y cierre.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class OrderOfficeHttpTests
{
    [Fact]
    public async Task Only_Master_InternalAffairs_and_GrandSecretary_manage_order_offices_with_support_overlap_and_close_rules()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var root = new PmgmWebApplicationFactory(cs);
        using var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddAuthentication(o =>
                {
                    o.DefaultAuthenticateScheme = Auth.Name; o.DefaultChallengeScheme = Auth.Name; o.DefaultForbidScheme = Auth.Name;
                }).AddScheme<AuthenticationSchemeOptions, Auth>(Auth.Name, _ => { })));
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);

        var tag = Guid.NewGuid().ToString("N")[..10];
        var selfSubject = "self-" + tag;
        Guid first, second, self;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            Member NewMember(string name)
            {
                var person = new Person { FirstNames = "Hermano" + name, LastNames = "Cargo" + tag, Rut = "QA-" + Guid.NewGuid().ToString("N")[..12] };
                return new Member { Person = person, PersonId = person.Id, InstitutionalNumber = $"OC-{Guid.NewGuid():N}"[..24] };
            }
            var a = NewMember("Uno"); var b = NewMember("Dos"); var s = NewMember("Propio");
            db.AddRange(a.Person, a, b.Person, b, s.Person, s);
            if (!await db.Organizations.AnyAsync(x => x.Type == "grand_lodge" && x.Status == "active", ct))
                db.Add(new Organization { Name = $"Gran Logia {tag}", Number = tag[..8], Type = "grand_lodge" });
            await db.SaveChangesAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links ("Id","MemberId","Issuer","Subject","CreatedAtUtc","CreatedBySubject","RevokedAtUtc")
                VALUES ({Guid.NewGuid()}, {s.Id}, 'test', {selfSubject}, {DateTimeOffset.UtcNow}, 'test', NULL)
                """, ct);
            first = a.Id; second = b.Id; self = s.Id;
        }

        HttpClient Client(string role, string? subject = null)
        {
            var c = factory.CreateClient(); c.DefaultRequestHeaders.Add("X-Role", role);
            if (subject is not null) c.DefaultRequestHeaders.Add("X-Subject", subject);
            return c;
        }
        using var master = Client(InstitutionalRoles.PlatformSuperAdmin);
        using var interior = Client(InstitutionalRoles.RegimenInterior);
        using var secretary = Client(InstitutionalRoles.GranSecretaria);
        using var grandMaster = Client(InstitutionalRoles.GranMaestria);
        using var reader = Client("reader");
        using var selfClient = Client(InstitutionalRoles.PlatformSuperAdmin, selfSubject);

        object Body(Guid member, string office, string start, string? end = null, string? reference = "Decreto N.º 1/2026") => new
        {
            memberId = member, officeCode = office, startDate = start, endDate = end, reason = "Designación por la Gran Maestría",
            supportType = "decreto", supportReference = reference, supportDate = "2020-01-01", supportAuthority = "Gran Maestría"
        };

        // Solo Máster, Régimen Interior, Gran Secretaría y Gran Maestría.
        foreach (var allowed in new[] { master, interior, secretary, grandMaster })
            Assert.Equal(HttpStatusCode.OK, (await allowed.GetAsync("/api/orden/cargos", ct)).StatusCode);
        foreach (var denied in new[] { reader })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync("/api/orden/cargos", ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.PostAsJsonAsync("/api/orden/cargos", Body(first, "comunicaciones", "3000-01-01"), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.GetAsync("/api/orden/cargos/hermanos?q=Cargo", ct)).StatusCode);
        }

        // Comunicaciones, Bibliotecario, Docencia y Gran Archivero son cargos de la Orden registrables.
        var options = (await master.GetFromJsonAsync<JsonElement>("/api/orden/cargos", ct)).GetProperty("officeOptions").EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToHashSet();
        foreach (var code in new[] { "comunicaciones", "bibliotecario", "jefatura_departamento_docencia", "gran_archivero", "administracion_museo" }) Assert.Contains(code, options);

        // El buscador devuelve nombre y número, nunca RUT.
        var search = await master.GetStringAsync($"/api/orden/cargos/hermanos?q=Cargo{tag}", ct);
        Assert.Contains("HermanoUno", search);
        Assert.DoesNotContain("QA-", search);
        Assert.Empty((await master.GetFromJsonAsync<JsonElement>("/api/orden/cargos/hermanos?q=a", ct)).GetProperty("items").EnumerateArray());

        // Sin respaldo completo: 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync("/api/orden/cargos", Body(first, "bibliotecario", "3000-01-01", null, reference: ""), ct)).StatusCode);

        // Registro correcto y solape (también por alias inglés): 409.
        var created = await master.PostAsJsonAsync("/api/orden/cargos", Body(first, "comunicaciones", "3000-01-01"), ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await interior.PostAsJsonAsync("/api/orden/cargos", Body(second, "comunicaciones", "3001-01-01"), ct)).StatusCode);
        // El alias inglés del mismo cargo también cuenta como titular vigente.
        Assert.Equal(HttpStatusCode.OK, (await secretary.PostAsJsonAsync("/api/orden/cargos", Body(first, "gran_archivero", "3000-01-01"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await secretary.PostAsJsonAsync("/api/orden/cargos", Body(second, "grand_archivist", "3000-01-01"), ct)).StatusCode);

        // Cargo de varios titulares: dos Hermanos a la vez, no el mismo dos veces.
        Assert.Equal(HttpStatusCode.OK, (await master.PostAsJsonAsync("/api/orden/cargos", Body(first, "delegado_regional", "3000-01-01"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await master.PostAsJsonAsync("/api/orden/cargos", Body(second, "delegado_regional", "3000-01-01"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.PostAsJsonAsync("/api/orden/cargos", Body(first, "delegado_regional", "3000-06-01"), ct)).StatusCode);

        // Autoasignación: 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await selfClient.PostAsJsonAsync("/api/orden/cargos", Body(self, "jefatura_departamento_accion", "3000-01-01"), ct)).StatusCode);

        // Cierre: validaciones y luego se puede registrar un nuevo titular.
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync($"/api/orden/cargos/{id}/cerrar", new { endDate = "2999-01-01" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await master.PostAsJsonAsync($"/api/orden/cargos/{id}/cerrar", new { endDate = "3000-12-31" }, ct)).StatusCode);
        // Un cargo ya terminado no se cierra otra vez; cerrar sin fecha usa hoy.
        var past = await master.PostAsJsonAsync("/api/orden/cargos", Body(first, "bibliotecario", "2020-01-01"), ct);
        var pastId = (await past.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await master.PostAsJsonAsync($"/api/orden/cargos/{pastId}/cerrar", new { }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.PostAsJsonAsync($"/api/orden/cargos/{pastId}/cerrar", new { }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await master.PostAsJsonAsync("/api/orden/cargos", Body(second, "comunicaciones", "3001-01-01"), ct)).StatusCode);

        // Edición dentro de las mismas reglas.
        Assert.Equal(HttpStatusCode.OK, (await secretary.PutAsJsonAsync($"/api/orden/cargos/{id}", Body(first, "comunicaciones", "3000-01-01", "3000-12-30"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await master.PutAsJsonAsync($"/api/orden/cargos/{Guid.NewGuid()}", Body(first, "comunicaciones", "3000-01-01"), ct)).StatusCode);
    }

    private sealed class Auth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "OrderOfficeSynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Role"].FirstOrDefault() ?? "reader";
            var identity = new ClaimsIdentity(
            [
                new Claim("sub", Request.Headers["X-Subject"].FirstOrDefault() ?? role),
                new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, role)
            ], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
