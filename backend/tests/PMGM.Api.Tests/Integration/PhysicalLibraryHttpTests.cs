using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>#1323 — Biblioteca física: grado acumulativo, administración solo del Bibliotecario, baja lógica, carga todo o nada y reportes.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class PhysicalLibraryHttpTests
{
    [Fact]
    public async Task Librarian_runs_the_physical_library_and_each_degree_sees_its_books()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var root = new PmgmWebApplicationFactory(cs);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(o => { o.DefaultAuthenticateScheme = SyntheticAuth.Name; o.DefaultChallengeScheme = SyntheticAuth.Name; o.DefaultForbidScheme = SyntheticAuth.Name; })
                .AddScheme<AuthenticationSchemeOptions, SyntheticAuth>(SyntheticAuth.Name, _ => { });
            services.AddHttpContextAccessor();
            services.AddScoped<IInstitutionalMemberContextResolver, HeaderDegreeResolver>();
        }));
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
        using var client = factory.CreateClient();
        void As(string role, int? degree = null)
        {
            client.DefaultRequestHeaders.Remove("X-Role"); client.DefaultRequestHeaders.Add("X-Role", role);
            client.DefaultRequestHeaders.Remove("X-Degree"); if (degree is not null) client.DefaultRequestHeaders.Add("X-Degree", degree.ToString());
        }
        const string Base = "/api/biblioteca-fisica";
        var tag = Guid.NewGuid().ToString("N")[..8];
        async Task<JsonElement> Get(string url) => await client.GetFromJsonAsync<JsonElement>(Base + url, ct);
        async Task<(HttpStatusCode Status, JsonElement Body)> Post(string url, object body)
        { var r = await client.PostAsJsonAsync(Base + url, body, ct); var text = await r.Content.ReadAsStringAsync(ct); return (r.StatusCode, text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text)); }
        async Task<string[]> Titles() => (await Get($"?q={tag}")).GetProperty("items").EnumerateArray().Select(x => x.GetProperty("title").GetString()!).ToArray();

        As(InstitutionalRoles.Librarian);
        var placeName = "Valparaíso " + tag;
        var place = (await Post("/ubicaciones", new { name = placeName })).Body.GetProperty("id").GetGuid();
        var other = (await Post("/ubicaciones", new { name = "Santiago " + tag })).Body.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await Post("/ubicaciones", new { name = placeName.ToUpperInvariant() })).Status);

        object Book(string title, int degree, Guid at, int quantity = 1) => new { title = $"{title} {tag}", author = "Autor sintético", minimumDegree = degree, placeId = at, shelf = "A-2", condition = "good", origin = "donation", acquiredOn = "2026-12-03", originReference = "Donante sintético", quantity };
        var first = await Post("/libros", Book("Aprendiz", 1, place, 2));
        Assert.Equal(HttpStatusCode.OK, first.Status);
        var labels = first.Body.GetProperty("labels").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Equal(2, labels.Distinct().Count());
        Assert.All(labels, l => Assert.Matches("^LIB-[0-9]{6,}$", l));
        Assert.Equal(HttpStatusCode.OK, (await Post("/libros", Book("Compañero", 2, place))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Post("/libros", Book("Maestro", 3, other))).Status);
        // Otro ejemplar de la misma obra no la duplica; con otro grado se rechaza.
        Assert.Equal(first.Body.GetProperty("id").GetGuid(), (await Post("/libros", Book("APRENDIZ", 1, other))).Body.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, (await Post("/libros", Book("Aprendiz", 3, place))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("/libros", Book("Sin lugar", 1, Guid.NewGuid()))).Status);
        Assert.Equal(1, (await Get($"?q={labels[0]}")).GetProperty("total").GetInt32());

        // Grado acumulativo, igual que la Biblioteca Virtual.
        As("reader", 1); Assert.Equal([$"Aprendiz {tag}"], await Titles());
        As("reader", 2); Assert.Equal(2, (await Titles()).Length);
        As("reader", 3); Assert.Equal(3, (await Titles()).Length);
        As("reader"); Assert.Empty(await Titles());
        As("reader", 1); Assert.Equal(0, (await Get($"?q={tag}&grado=3")).GetProperty("total").GetInt32());
        var asReader = (await Get($"?q={tag}")).ToString();
        Assert.DoesNotContain("Donante", asReader); Assert.False((await Get("")).GetProperty("canManage").GetBoolean());

        // Solo administra el Bibliotecario: ni Hermanos, ni Comunicaciones, ni el administrador de Gran Logia.
        foreach (var role in new[] { "reader", InstitutionalRoles.Communications, InstitutionalRoles.GranLogiaAdmin })
        {
            As(role, 3);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post("/libros", Book("Intruso", 1, place))).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Base + "/reportes/inventario", ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post("/carga", new { rows = new[] { new { title = "x" } }, apply = true })).Status);
        }

        As(InstitutionalRoles.Librarian);
        var copies = (await Get($"?q=Aprendiz {tag}")).GetProperty("items")[0].GetProperty("copies").EnumerateArray().ToArray();
        Assert.Equal(3, copies.Length);
        var copy = copies[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"{Base}/ejemplares/{copy}", new { placeId = other, shelf = "C-1", condition = "regular" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{Base}/ubicaciones/{other}", new { name = "Santiago " + tag, active = false }, ct)).StatusCode);

        // Baja lógica: sale del catálogo, queda en el reporte y no se repite.
        Assert.Equal(HttpStatusCode.BadRequest, (await Post($"/ejemplares/{copy}/baja", new { kind = "damage", on = "2026-12-01", note = "Antes del ingreso" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Post($"/ejemplares/{copy}/baja", new { kind = "damage", on = "2026-12-09", note = "Dañado por humedad" })).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"/ejemplares/{copy}/baja", new { kind = "loss", on = "2026-12-10", note = "Segunda baja" })).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{Base}/ejemplares/{copy}", new { placeId = place, shelf = "", condition = "good" }, ct)).StatusCode);
        Assert.Equal(2, (await Get($"?q=Aprendiz {tag}")).GetProperty("items")[0].GetProperty("copies").GetArrayLength());
        var bajas = await Get($"/reportes/bajas?ubicacion={other}");
        Assert.Equal("Dañado por humedad", bajas.GetProperty("items")[0].GetProperty("withdrawalNote").GetString());
        Assert.Equal(1, bajas.GetProperty("counts").GetProperty("bajas").GetInt32());
        Assert.Equal(2, bajas.GetProperty("counts").GetProperty("inventario").GetInt32());
        Assert.Equal(2, (await Get($"/reportes/nuevos?ubicacion={place}&desde=2026-12-01&hasta=2026-12-31")).GetProperty("items").GetArrayLength());
        Assert.Empty((await Get($"/reportes/nuevos?ubicacion={place}&desde=2027-01-01")).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Base + "/reportes/otro", ct)).StatusCode);

        // Carga: con un error no se guarda nada; corregida, se aplica completa.
        object Row(string title, string at) => new { title = $"{title} {tag}", author = "Autor", degree = "Compañero", place = at, shelf = "B-1", quantity = "2", origin = "", acquiredOn = "" };
        var bad = await Post("/carga", new { rows = new[] { Row("Planilla uno", placeName), Row("Planilla dos", "No existe") }, apply = true });
        Assert.False(bad.Body.GetProperty("applied").GetBoolean());
        Assert.Equal(2, bad.Body.GetProperty("errors")[0].GetProperty("row").GetInt32());
        Assert.Equal(0, (await Get($"?q=Planilla uno {tag}")).GetProperty("total").GetInt32());
        var good = new[] { Row("Planilla uno", placeName), Row("Planilla uno", "Santiago " + tag) };
        Assert.False((await Post("/carga", new { rows = good, apply = false })).Body.GetProperty("applied").GetBoolean());
        var applied = (await Post("/carga", new { rows = good, apply = true })).Body;
        Assert.True(applied.GetProperty("applied").GetBoolean());
        Assert.Equal(1, applied.GetProperty("newBooks").GetInt32());
        Assert.Equal(4, applied.GetProperty("copies").GetInt32());
        Assert.Equal(4, (await Get($"?q=Planilla uno {tag}")).GetProperty("items")[0].GetProperty("copies").GetArrayLength());
    }

    private sealed class HeaderDegreeResolver(IHttpContextAccessor http) : IInstitutionalMemberContextResolver
    {
        public Task<InstitutionalMemberContext?> ResolveAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
            => Task.FromResult(int.TryParse(http.HttpContext?.Request.Headers["X-Degree"].FirstOrDefault(), out var degree)
                ? new InstitutionalMemberContext(Guid.NewGuid(), degree) : null);
    }

    private sealed class SyntheticAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "PhysicalLibrarySynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Role"].FirstOrDefault() ?? "reader";
            var identity = new ClaimsIdentity([new Claim("sub", role), new Claim("name", role), new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, role)], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
