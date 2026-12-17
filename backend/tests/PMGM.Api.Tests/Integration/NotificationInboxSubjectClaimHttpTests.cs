using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>
/// Regresión QA 17-dic-2026: con JwtBearer el claim «sub» llega como ClaimTypes.NameIdentifier y la bandeja
/// de Avisos respondía 403 a todos. Un principal con solo NameIdentifier debe poder leer su bandeja.
/// </summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class NotificationInboxSubjectClaimHttpTests
{
    private static readonly string? Connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");

    [Fact]
    public async Task Inbox_and_mark_read_accept_a_principal_whose_subject_is_only_the_mapped_name_identifier()
    {
        if (string.IsNullOrWhiteSpace(Connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(Connection).WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddAuthentication(o =>
            {
                o.DefaultAuthenticateScheme = MappedSubjectAuth.Name;
                o.DefaultChallengeScheme = MappedSubjectAuth.Name;
                o.DefaultForbidScheme = MappedSubjectAuth.Name;
            }).AddScheme<AuthenticationSchemeOptions, MappedSubjectAuth>(MappedSubjectAuth.Name, _ => { })));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
        }
        using var client = factory.CreateClient();

        using var inbox = await client.GetAsync("/api/notifications/me?unreadOnly=false&limit=50", ct);
        Assert.Equal(HttpStatusCode.OK, inbox.StatusCode);

        using var read = await client.PostAsync($"/api/notifications/{Guid.NewGuid()}/read", null, ct);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
    }

    private sealed class MappedSubjectAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Notification-Subject-CI";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            // Principal con forma de JWT validado: sin «sub» crudo, solo el sujeto mapeado.
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "mapped-subject-" + Guid.NewGuid().ToString("N")),
                new Claim(InstitutionalClaims.Scope, "order"),
                new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
            };
            return Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims, Name)), Name)));
        }
    }
}
