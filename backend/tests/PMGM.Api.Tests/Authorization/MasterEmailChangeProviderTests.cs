using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PMGM.Api.Modules.UserAccounts;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

/// <summary>#1306: el Máster cambia SU correo en Keycloak sin tocar el usuario de ingreso ni el id.</summary>
public sealed class MasterEmailChangeProviderTests
{
    private static KeycloakAccountIdentityProvider Provider(HttpMessageHandler handler)
        => new(new HttpClient(handler), Options.Create(new AccountIdentityOptions {
            ServerUrl = "https://identity.example.invalid",
            Issuer = "https://identity.example.invalid/realms/pmgm", ClientSecret = "synthetic-only"
        }));

    [Fact]
    public async Task Master_email_changes_keeping_username_and_id_and_closing_sessions()
    {
        using var handler = new Handler();
        var result = await Provider(handler).ChangeMasterEmailAsync(handler.Master, "Master.Real@Example.Invalid", TestContext.Current.CancellationToken);
        Assert.NotNull(result);
        Assert.False(result!.Unchanged);
        Assert.Equal("admin@pmgm.invalid", result.Previous);
        var put = Assert.Single(handler.Puts);
        Assert.Equal("admin", put.GetProperty("username").GetString());            // el usuario de ingreso no cambia
        Assert.Equal(handler.Master, put.GetProperty("id").GetString());           // ni el id
        Assert.Equal("master.real@example.invalid", put.GetProperty("email").GetString());
        Assert.Contains(handler.Calls, c => c.StartsWith("POST") && c.EndsWith("/logout", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Same_email_is_reported_without_changing_anything()
    {
        using var handler = new Handler { CurrentEmail = "master.real@example.invalid" };
        var result = await Provider(handler).ChangeMasterEmailAsync(handler.Master, "Master.Real@example.invalid", TestContext.Current.CancellationToken);
        Assert.True(result!.Unchanged);
        Assert.Empty(handler.Puts);
    }

    [Fact]
    public async Task Email_used_by_another_account_is_a_conflict_and_nothing_is_written()
    {
        using var handler = new Handler { EmailTakenBy = Guid.NewGuid().ToString() };
        await Assert.ThrowsAsync<AccountConflictException>(() => Provider(handler)
            .ChangeMasterEmailAsync(handler.Master, "ocupado@example.invalid", TestContext.Current.CancellationToken));
        Assert.Empty(handler.Puts);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Account_that_is_not_the_live_master_is_refused_without_writing(bool noMasterRole, bool disabled)
    {
        using var handler = new Handler { NoMasterRole = noMasterRole, Disabled = disabled };
        Assert.Null(await Provider(handler).ChangeMasterEmailAsync(handler.Master, "otro@example.invalid", TestContext.Current.CancellationToken));
        Assert.Empty(handler.Puts);
    }

    [Fact]
    public async Task Invalid_subject_never_queries_keycloak()
    {
        using var handler = new Handler();
        Assert.Null(await Provider(handler).ChangeMasterEmailAsync("no-es-guid", "otro@example.invalid", TestContext.Current.CancellationToken));
        Assert.Empty(handler.Calls);
    }

    private sealed class Handler : HttpMessageHandler
    {
        public string Master { get; } = Guid.NewGuid().ToString();
        public string CurrentEmail = "admin@pmgm.invalid";
        public string? EmailTakenBy;
        public bool NoMasterRole, Disabled;
        public readonly List<string> Calls = [];
        public readonly List<JsonElement> Puts = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            if (url.EndsWith("/token", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "synthetic-token" }) };
            Calls.Add(request.Method.Method + " " + url);
            if (request.Method == HttpMethod.Put)
            {
                Puts.Add(JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement.Clone());
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            if (request.Method == HttpMethod.Post) return new HttpResponseMessage(HttpStatusCode.NoContent);
            if (url.Contains("/role-mappings/", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(
                    NoMasterRole ? Array.Empty<object>() : new object[] { new { name = "platform_superadmin" } }) };
            if (url.Contains("users?email=", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(
                    EmailTakenBy is null ? Array.Empty<object>() : new object[] { new { id = EmailTakenBy } }) };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                id = Master, username = "admin", email = CurrentEmail, enabled = !Disabled, emailVerified = true,
                firstName = "Administrador", lastName = "Plataforma" }) };
        }
    }
}
