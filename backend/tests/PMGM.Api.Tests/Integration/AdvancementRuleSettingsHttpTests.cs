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
using PMGM.Api.Modules.Ceremonies;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>
/// Pantalla «Reglas de ascenso» (31-12-2026): el Máster y la administración de Gran Logia ven y cargan las reglas; nadie más.
/// Las vigencias de la prueba son de 2098 para no tocar las reglas reales, y se deshacen al terminar.
/// </summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class AdvancementRuleSettingsHttpTests
{
    private const string Base = "/api/ceremonias/reglas/avance/parametros";

    [Fact]
    public async Task Master_loads_and_edits_the_advancement_rules_and_nobody_else_can()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var root = new PmgmWebApplicationFactory(cs);
        using var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddAuthentication(o =>
                {
                    o.DefaultAuthenticateScheme = Synthetic.Name;
                    o.DefaultChallengeScheme = Synthetic.Name;
                    o.DefaultForbidScheme = Synthetic.Name;
                }).AddScheme<AuthenticationSchemeOptions, Synthetic>(Synthetic.Name, _ => { })));
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
        using var client = factory.CreateClient();
        void As(string role, string? kind = null)
        {
            client.DefaultRequestHeaders.Remove("X-Role"); client.DefaultRequestHeaders.Remove("X-Kind");
            client.DefaultRequestHeaders.Add("X-Role", role);
            if (kind is not null) client.DefaultRequestHeaders.Add("X-Kind", kind);
        }

        var from = new DateOnly(2098, 1, 1);
        string[] codes =
        [
            AdvancementRulePolicy.ApprenticeCode, AdvancementRulePolicy.FellowcraftCode,
            AdvancementSeniorityRulePolicy.ApprenticeCode, AdvancementSeniorityRulePolicy.FellowcraftCode,
            AdvancementDispensationRulePolicy.Code
        ];
        List<(Guid Id, DateOnly? To)> openBefore;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            openBefore = (await db.InstitutionalRuleSettings.AsNoTracking().Where(x => codes.Contains(x.Code))
                .Select(x => new { x.Id, x.EffectiveTo }).ToListAsync(ct)).Select(x => (x.Id, x.EffectiveTo)).ToList();
        }
        var idsBefore = openBefore.Select(x => x.Id).ToHashSet();
        try
        {
            // Sin permiso: un cargo de Taller, el Superusuario técnico y quien no tiene rol reciben 403 (lectura y escritura).
            foreach (var (role, kind) in new (string, string?)[] { (InstitutionalRoles.TallerAdmin, null), ("reader", null), ("reader", "superuser") })
            {
                As(role, kind);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Base, ct)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from, 10, 10, 2), ct)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Base + "/antiguedad", Seniority("exaltation", from, 24), ct)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Base + "/dispensa", new { effectiveFrom = from, sourceReference = "Art. 3.4" }, ct)).StatusCode);
            }

            // El Máster ve las cinco reglas.
            As(InstitutionalRoles.PlatformSuperAdmin);
            var panel = await client.GetFromJsonAsync<JsonElement>(Base, ct);
            Assert.Equal(5, panel.GetProperty("rules").GetArrayLength());

            // Valores fuera de rango o sin fuente: rechazados, sin escribir nada.
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from, -1, 10, 2), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from, 10, 1001, 2), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("wage_increase_x", from, 10, 10, 2), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from, 10, 10, 2, " "), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/antiguedad", Seniority("exaltation", from, 0), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/antiguedad", Seniority("exaltation", from, 601), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", new DateOnly(2020, 1, 1), 10, 10, 2), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Base + "/dispensa", new { effectiveFrom = from, sourceReference = "" }, ct)).StatusCode);

            // El Máster carga los mínimos y la antigüedad de Aumento y Exaltación, y las lee de vuelta.
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("wage_increase", from, 30, 10, 2), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from, 10, 10, 2), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Base + "/antiguedad", Seniority("wage_increase", from, 24), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Base + "/antiguedad", Seniority("exaltation", from, 24), ct)).StatusCode);
            // Editar = nueva versión con una vigencia posterior: la anterior queda cerrada y en el historial.
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from.AddYears(1), 12, 10, 3), ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Base + "/minimos", Thresholds("exaltation", from, 11, 10, 2), ct)).StatusCode);

            // La administración de Gran Logia también puede cargar, y la dispensa conserva su validación (50 %, unánime, Maestros).
            As(InstitutionalRoles.GranLogiaAdmin);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Base + "/dispensa", new { effectiveFrom = from, sourceReference = "Reglamento General, Art. 3.4" }, ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Base + "/dispensa", new { effectiveFrom = from, sourceReference = "Art. 3.4" }, ct)).StatusCode);

            var after = await client.GetFromJsonAsync<JsonElement>(Base, ct);
            var exaltation = after.GetProperty("rules").EnumerateArray().Single(x => x.GetProperty("code").GetString() == AdvancementRulePolicy.FellowcraftCode);
            Assert.True(exaltation.GetProperty("history").GetArrayLength() >= 2);
            var dispensation = after.GetProperty("rules").EnumerateArray().Single(x => x.GetProperty("kind").GetString() == "dispensation");
            Assert.All(dispensation.GetProperty("history").EnumerateArray().Where(x => x.GetProperty("effectiveFrom").GetString() == "2098-01-01"),
                x => Assert.Equal(50, x.GetProperty("values").GetProperty("maximumReductionPercent").GetInt32()));

            // Las solicitudes de Aumento y Exaltación usan los valores cargados: la política que las evalúa los resuelve.
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var rules = await db.InstitutionalRuleSettings.AsNoTracking().Where(x => codes.Contains(x.Code)).ToListAsync(ct);
            var wage = AdvancementRulePolicy.Resolve("wage_increase", from, rules)!;
            Assert.Equal((30, 10, 2), (wage.Configuration.MinimumMeetingAttendance, wage.Configuration.MinimumInstructionAttendance, wage.Configuration.MinimumWorkPapers));
            var exalt = AdvancementRulePolicy.Resolve("exaltation", from.AddYears(1), rules)!;
            Assert.Equal((12, 10, 3), (exalt.Configuration.MinimumMeetingAttendance, exalt.Configuration.MinimumInstructionAttendance, exalt.Configuration.MinimumWorkPapers));
            Assert.Equal(24, AdvancementSeniorityRulePolicy.Resolve("wage_increase", from, rules)!.MinimumCompleteMonths);
            Assert.Equal(50, AdvancementDispensationRulePolicy.Resolve(from, rules)!.MaximumReductionPercent);
            Assert.True(await db.AuditEvents.AsNoTracking().CountAsync(x =>
                x.Action.StartsWith("ceremony.rule.advancement.") && x.Action.EndsWith(".versioned") &&
                x.OccurredAtUtc > DateTimeOffset.UtcNow.AddMinutes(-10), ct) >= 6);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.InstitutionalRuleSettings.Where(x => codes.Contains(x.Code) && !idsBefore.Contains(x.Id)).ExecuteDeleteAsync(CancellationToken.None);
            foreach (var (id, to) in openBefore)
                await db.InstitutionalRuleSettings.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.EffectiveTo, to), CancellationToken.None);
        }
    }

    private static object Thresholds(string type, DateOnly from, int meetings, int instruction, int papers, string reference = "Reglamento General 2018, Art. 3.2") => new
    {
        ceremonyType = type, effectiveFrom = from, minimumMeetingAttendance = meetings,
        minimumInstructionAttendance = instruction, minimumWorkPapers = papers, sourceReference = reference
    };

    private static object Seniority(string type, DateOnly from, int months) => new
    {
        ceremonyType = type, effectiveFrom = from, minimumCompleteMonths = months, sourceReference = "Reglamento General 2018, Art. 3.2"
    };

    private sealed class Synthetic(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "AdvancementRuleSettingsSynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Role"].FirstOrDefault() ?? "reader";
            var claims = new List<Claim>
            {
                new("sub", role), new("name", role),
                new(InstitutionalClaims.Scope, "order"), new(InstitutionalClaims.Role, role)
            };
            if (Request.Headers["X-Kind"].FirstOrDefault() is { } kind) claims.Add(new Claim(InstitutionalClaims.AccountKind, kind));
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Name)), Name)));
        }
    }
}
