using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Bootstrap.InitialLoadApply;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>
/// #525 D5b contract tests (SYNTHETIC CSV, real PostgreSQL, real handlers; nothing below HTTP is mocked):
/// (1) a missing, short or non-base64 InitialLoad:ReceiptSecret makes APPLY answer 503 with zero writes;
/// (2) no response of preview/open/apply/replay/result/close/contract ever contains the receipt secret or the external approval digest;
/// (3) PREVIEW before the window is opened never persists anything and never says canApply.
/// Production code is NOT touched by these tests.
/// </summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class InitialLoadSecretsContractPostgreSqlTests
{
    private const string Issuer = "https://kc.example.invalid/realms/centenario";
    private const string MasterSub = "master-synthetic-subject";
    private static string? Conn => Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
    private static readonly string Secret = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private static readonly string Digest = string.Concat(Enumerable.Repeat("0123456789abcdef", 4));

    private sealed class FakeAuth(ClaimsPrincipal? principal) : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) =>
            Task.FromResult(principal is null ? AuthenticateResult.NoResult()
                : AuthenticateResult.Success(new AuthenticationTicket(principal, JwtBearerDefaults.AuthenticationScheme)));
        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        { context.Response.StatusCode = 401; return Task.CompletedTask; }
        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        { context.Response.StatusCode = 403; return Task.CompletedTask; }
        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
    }

    private static ClaimsPrincipal Master() => new(new ClaimsIdentity(
    [
        new Claim("iss", Issuer), new Claim(ClaimTypes.NameIdentifier, MasterSub), new Claim("preferred_username", "admin"),
        new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
        new Claim(InstitutionalClaims.Scope, "order")
    ], "test-validated-bearer"));

    private static IConfiguration Config(string? secret) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["Authentication:Authority"] = Issuer,
            ["InitialLoad:MasterSubject"] = MasterSub,
            ["InitialLoad:MasterIssuer"] = Issuer,
            ["InitialLoad:ApplyEnabled"] = "true",
            ["InitialLoad:ReceiptSecret"] = secret,
            ["InitialLoad:ExternalApprovalDigest"] = Digest
        }).Build();

    private static async Task<(int Status, string Raw)> SendAsync(Func<HttpContext, Task<IResult>> handler, object? body, ClaimsPrincipal? principal)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.AddSingleton<IAuthenticationService>(new FakeAuth(principal));
        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(body is null ? [] : JsonSerializer.SerializeToUtf8Bytes(body));
        context.Response.Body = new MemoryStream();
        var result = await handler(context);
        await result.ExecuteAsync(context);
        context.Response.Body.Position = 0;
        return (context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync());
    }

    private static Dictionary<string, string> Csv()
    {
        static string H(string f) => string.Join(",", InitialLoadTemplateEndpoints.Sheets.Single(s => s.Name == f).Columns) + "\r\n";
        return new()
        {
            ["Talleres.csv"] = H("Talleres.csv") + "t1,9951,Taller sintético,santiago,Santiago,Chile\r\n",
            ["Hermanos.csv"] = H("Hermanos.csv") + "h1,rut,12.345.678-5,Ana,Pérez,qa@example.invalid,t1,3,active,regular\r\n",
            ["CargosVigentes.csv"] = H("CargosVigentes.csv") + "h1,t1,worshipful_master,2026-03-01,2026\r\n"
        };
    }

    private static string Field(string raw, string name) => JsonDocument.Parse(raw).RootElement.GetProperty(name).ToString();

    private static void AssertNoSecrets(string label, string raw)
    {
        Assert.False(raw.Contains(Secret, StringComparison.Ordinal), label + " leaks the receipt secret");
        Assert.False(raw.Contains(Digest, StringComparison.Ordinal), label + " leaks the external approval digest");
    }

    private sealed class Harness : IAsyncDisposable
    {
        public required IsolatedDb Iso;
        public required BootstrapDbContext Db;
        public required PmgmDbContext Core;
        public async ValueTask DisposeAsync() { await Db.DisposeAsync(); await Core.DisposeAsync(); await Iso.DisposeAsync(); }
        public async Task<(int, int)> CountsAsync(CancellationToken ct) =>
            (await Db.Organizations.AsNoTracking().CountAsync(x => x.Origin == "initial_load", ct), await Core.People.CountAsync(ct));
    }

    private static async Task<Harness> PrepareAsync(CancellationToken ct)
    {
        var iso = await IsolatedDb.CreateAsync(Conn!, ct);
        await using (var core0 = new PmgmDbContext(new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(iso.Connection).Options))
            await core0.Database.MigrateAsync(ct);
        var db = new BootstrapDbContext(new DbContextOptionsBuilder<BootstrapDbContext>().UseNpgsql(iso.Connection).Options);
        await db.Database.MigrateAsync(ct);
        db.OfficeDefinitions.Add(new PMGM.Api.Modules.Bootstrap.Entities.OfficeDefinition
        {
            Code = "worshipful_master", Name = "Venerable Maestro (sintético)", Category = "administrative",
            OrganizationType = BootstrapCodes.WorkshopType, IsPrimary = true, IsActive = true, SortOrder = 10
        });
        await db.SaveChangesAsync(ct);
        var core = new PmgmDbContext(new DbContextOptionsBuilder<PmgmDbContext>().UseNpgsql(iso.Connection).Options);
        return new Harness { Iso = iso, Db = db, Core = core };
    }

    [Fact]
    public async Task Apply_with_missing_short_or_invalid_receipt_secret_is_503_with_zero_writes()
    {
        if (string.IsNullOrWhiteSpace(Conn)) return;
        var ct = TestContext.Current.CancellationToken;
        await using var h = await PrepareAsync(ct);
        var access = new InstitutionalAccessService();
        var good = Config(Secret);
        var files = Csv();

        var preview = await SendAsync(ctx => InitialLoadCsvPreviewEndpoints.PreviewAsync(ctx, access, h.Db, good, ct), files, Master());
        Assert.Equal(200, preview.Status);
        var receipt = Field(preview.Raw, "receipt");
        Assert.Equal(200, (await SendAsync(ctx => InitialLoadAdminEndpoints.OpenAsync(ctx, access, h.Db, good, ct),
            new { reason = "Apertura de la carga inicial sintética" }, Master())).Status);

        var shortSecret = Convert.ToBase64String(Enumerable.Range(1, 31).Select(i => (byte)i).ToArray());
        foreach (var bad in new string?[] { null, "", "   ", shortSecret, "%%%not-base64%%%" })
        {
            var cfg = Config(bad);
            var denied = await SendAsync(ctx => InitialLoadApplyEndpoint.ApplyAsync(
                ctx, access, h.Db, new InitialLoadApplyOrchestrator(h.Db), cfg, ct), new { files, receipt }, Master());
            Assert.Equal(503, denied.Status);
            Assert.Equal((0, 0), await h.CountsAsync(ct));
        }

        // Nothing was consumed by the refusals: the same receipt still applies once the secret is valid again.
        var applied = await SendAsync(ctx => InitialLoadApplyEndpoint.ApplyAsync(
            ctx, access, h.Db, new InitialLoadApplyOrchestrator(h.Db), good, ct), new { files, receipt }, Master());
        Assert.Equal(200, applied.Status);
        Assert.Equal((1, 1), await h.CountsAsync(ct));
    }

    [Fact]
    public async Task No_response_contains_the_receipt_secret_or_the_external_approval_digest()
    {
        if (string.IsNullOrWhiteSpace(Conn)) return;
        var ct = TestContext.Current.CancellationToken;
        await using var h = await PrepareAsync(ct);
        var access = new InstitutionalAccessService();
        var cfg = Config(Secret);
        var files = Csv();
        var bodies = new List<(string, string)>();

        var p1 = await SendAsync(ctx => InitialLoadCsvPreviewEndpoints.PreviewAsync(ctx, access, h.Db, cfg, ct), files, Master());
        bodies.Add(("preview-before-open", p1.Raw));
        var receipt = Field(p1.Raw, "receipt");
        var opened = await SendAsync(ctx => InitialLoadAdminEndpoints.OpenAsync(ctx, access, h.Db, cfg, ct),
            new { reason = "Apertura de la carga inicial sintética" }, Master());
        Assert.Equal(200, opened.Status);
        bodies.Add(("open", opened.Raw));
        var p2 = await SendAsync(ctx => InitialLoadCsvPreviewEndpoints.PreviewAsync(ctx, access, h.Db, cfg, ct), files, Master());
        bodies.Add(("preview-open", p2.Raw));
        var denied = await SendAsync(ctx => InitialLoadApplyEndpoint.ApplyAsync(
            ctx, access, h.Db, new InitialLoadApplyOrchestrator(h.Db), cfg, ct), new { files, receipt }, null);
        bodies.Add(("apply-denied", denied.Raw));
        var applied = await SendAsync(ctx => InitialLoadApplyEndpoint.ApplyAsync(
            ctx, access, h.Db, new InitialLoadApplyOrchestrator(h.Db), cfg, ct), new { files, receipt }, Master());
        Assert.Equal(200, applied.Status);
        bodies.Add(("apply", applied.Raw));
        var replay = await SendAsync(ctx => InitialLoadApplyEndpoint.ApplyAsync(
            ctx, access, h.Db, new InitialLoadApplyOrchestrator(h.Db), cfg, ct), new { files, receipt }, Master());
        bodies.Add(("replay", replay.Raw));
        var read = await SendAsync(ctx => InitialLoadAdminEndpoints.ResultAsync(ctx, access, h.Db, h.Core, cfg, ct), null, Master());
        Assert.Equal(200, read.Status);
        bodies.Add(("result", read.Raw));
        var closed = await SendAsync(ctx => InitialLoadAdminEndpoints.CloseAsync(ctx, access, h.Db, cfg, ct),
            new { reason = "Cierre de la carga inicial sintética" }, Master());
        Assert.Equal(200, closed.Status);
        bodies.Add(("close", closed.Raw));
        var afterClose = await SendAsync(ctx => InitialLoadApplyEndpoint.ApplyAsync(
            ctx, access, h.Db, new InitialLoadApplyOrchestrator(h.Db), cfg, ct), new { files, receipt }, Master());
        bodies.Add(("apply-after-close", afterClose.Raw));

        foreach (var (label, raw) in bodies) AssertNoSecrets(label, raw);
    }

    [Fact]
    public async Task Preview_before_the_window_opens_persists_nothing_and_never_says_can_apply()
    {
        if (string.IsNullOrWhiteSpace(Conn)) return;
        var ct = TestContext.Current.CancellationToken;
        await using var h = await PrepareAsync(ct);
        var access = new InstitutionalAccessService();
        var cfg = Config(Secret);
        var files = Csv();

        for (var i = 0; i < 2; i++)
        {
            var p = await SendAsync(ctx => InitialLoadCsvPreviewEndpoints.PreviewAsync(ctx, access, h.Db, cfg, ct), files, Master());
            Assert.Equal(200, p.Status);
            using var doc = JsonDocument.Parse(p.Raw);
            Assert.True(doc.RootElement.GetProperty("applicable").GetBoolean());
            Assert.False(doc.RootElement.GetProperty("canApply").GetBoolean());
            Assert.Equal((0, 0), await h.CountsAsync(ct));
        }
        var status = await SendAsync(ctx => InitialLoadAdminEndpoints.ResultAsync(ctx, access, h.Db, h.Core, cfg, ct), null, Master());
        Assert.Equal("not_opened", Field(status.Raw, "windowStatus"));
    }

    [Fact]
    public async Task Http_contract_and_preview_responses_do_not_contain_the_secret_or_the_digest()
    {
        if (string.IsNullOrWhiteSpace(Conn)) return;
        var ct = TestContext.Current.CancellationToken;
        await using var h = await PrepareAsync(ct);
        using var factory = new LodgeManagementWebApplicationFactory(h.Iso.Connection).WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:MainDatabase", h.Iso.Connection);
            b.UseSetting("Authentication:Authority", Issuer);
            b.UseSetting("InitialLoad:MasterSubject", MasterSub);
            b.UseSetting("InitialLoad:MasterIssuer", Issuer);
            b.UseSetting("InitialLoad:ApplyEnabled", "true");
            b.UseSetting("InitialLoad:ReceiptSecret", Secret);
            b.UseSetting("InitialLoad:ExternalApprovalDigest", Digest);
            b.ConfigureServices(services => services.Configure<Microsoft.AspNetCore.Authentication.AuthenticationOptions>(o =>
            {
                var bearer = o.Schemes.Single(x => x.Name == JwtBearerDefaults.AuthenticationScheme);
                bearer.HandlerType = typeof(LodgeManagementTestAuthenticationHandler);
            }));
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Master-Subject", MasterSub);
        client.DefaultRequestHeaders.Add("X-Test-Master-Issuer", Issuer);

        using var contract = await client.GetAsync("/api/platform/bootstrap/initial-load/contract", ct);
        Assert.Equal(200, (int)contract.StatusCode);
        AssertNoSecrets("contract", await contract.Content.ReadAsStringAsync(ct));

        using var content = new System.Net.Http.StringContent(JsonSerializer.Serialize(Csv()), Encoding.UTF8, "application/json");
        using var preview = await client.PostAsync("/api/platform/bootstrap/initial-load/preview", content, ct);
        Assert.Equal(200, (int)preview.StatusCode);
        AssertNoSecrets("preview-http", await preview.Content.ReadAsStringAsync(ct));
    }

    private sealed class IsolatedDb : IAsyncDisposable
    {
        private readonly string _admin;
        private readonly string _name;
        public string Connection { get; }
        private IsolatedDb(string admin, string name, string connection) { _admin = admin; _name = name; Connection = connection; }

        public static async Task<IsolatedDb> CreateAsync(string adminConnection, CancellationToken ct)
        {
            var name = "pmgm_secrets_" + Guid.NewGuid().ToString("N")[..12];
            await using (var conn = new NpgsqlConnection(adminConnection))
            {
                await conn.OpenAsync(ct);
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", conn);
                await create.ExecuteNonQueryAsync(ct);
            }
            var cs = new NpgsqlConnectionStringBuilder(adminConnection) { Database = name }.ConnectionString;
            return new IsolatedDb(adminConnection, name, cs);
        }

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await using var conn = new NpgsqlConnection(_admin);
            await conn.OpenAsync(CancellationToken.None);
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)", conn);
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }
}
