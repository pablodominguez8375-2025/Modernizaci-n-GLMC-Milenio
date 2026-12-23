using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.DocumentManagement;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Cartas de retiro: la Secretaría del Taller sube la solicitud del Hermano y la carta del Taller; Régimen Interior las descarga; otro Taller no.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class WithdrawalLettersHttpTests
{
    [Fact]
    public async Task Lodge_secretary_uploads_letters_and_only_authorized_roles_download_them()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new WithdrawalLettersFactory(connectionString);
        var lodgeA = Guid.NewGuid();
        var lodgeB = Guid.NewGuid();
        var withdrawalId = Guid.NewGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var a = new Organization { Id = lodgeA, Name = $"Taller Retiro A {lodgeA:N}", Number = "RET-A", Type = "workshop" };
            var b = new Organization { Id = lodgeB, Name = $"Taller Retiro B {lodgeB:N}", Number = "RET-B", Type = "workshop" };
            var person = new Person { FirstNames = "Prueba", LastNames = "Retiro" };
            var member = new Member { Person = person, PersonId = person.Id };
            db.AddRange(a, b, person, member);
            db.Memberships.Add(new Membership
            {
                Member = member, MemberId = member.Id, Organization = a, OrganizationId = a.Id,
                MembershipType = "member", Status = MembershipCodes.MembershipStatus.Active, StartDate = new DateOnly(2020, 1, 1)
            });
            db.MemberWithdrawalRequests.Add(new MemberWithdrawalRequest
            {
                Id = withdrawalId, MemberId = member.Id, OriginOrganizationId = a.Id,
                WithdrawalType = MembershipCodes.WithdrawalType.Voluntary, RequestedEffectiveDate = new DateOnly(2026, 12, 1),
                Reason = "Retiro voluntario de prueba", EvidenceReference = "CARTA-CI-001",
                Status = MembershipCodes.WithdrawalRequestStatus.Pending, RequestedBySubject = "ci"
            });
            await db.SaveChangesAsync(ct);
        }

        using var secretaryA = Client(factory, InstitutionalRoles.TallerSecretaria, lodgeA);
        using var secretaryB = Client(factory, InstitutionalRoles.TallerSecretaria, lodgeB);
        using var grand = Client(factory, InstitutionalRoles.GranSecretaria, null);
        var lodgeLetter = $"/api/gestion-logial/retiros/{withdrawalId}/cartas/carta_taller";
        var memberLetter = $"/api/gestion-logial/retiros/{withdrawalId}/cartas/solicitud_hermano";

        Assert.Equal(HttpStatusCode.Forbidden, (await secretaryB.PostAsync(lodgeLetter, Upload("%PDF-1.7 x", "carta.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secretaryA.PostAsync($"/api/gestion-logial/retiros/{withdrawalId}/cartas/otra", Upload("%PDF-1.7 x", "carta.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await secretaryA.PostAsync(lodgeLetter, Upload("no es pdf", "carta.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await secretaryA.PostAsync(lodgeLetter, Upload("%PDF-1.7 x", "carta.exe", "application/octet-stream"), ct)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await secretaryA.PostAsync(lodgeLetter, Upload("%PDF-1.7 carta del taller", "carta.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secretaryA.PostAsync(memberLetter, Upload("%PDF-1.7 solicitud del hermano", "solicitud.pdf", "application/pdf"), ct)).StatusCode);
        // Reemplazar deja una sola carta vigente por tipo.
        Assert.Equal(HttpStatusCode.OK, (await secretaryA.PostAsync(lodgeLetter, Upload("%PDF-1.7 carta del taller v2", "carta2.pdf", "application/pdf"), ct)).StatusCode);

        var list = await secretaryA.GetFromJsonAsync<JsonElement>($"/api/gestion-logial/retiros?organizationId={lodgeA}", ct);
        var item = list.GetProperty("items").EnumerateArray().Single();
        Assert.True(item.GetProperty("hasLodgeLetter").GetBoolean());
        Assert.True(item.GetProperty("hasMemberRequestLetter").GetBoolean());

        var download = await secretaryA.GetAsync(lodgeLetter, ct);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("%PDF-1.7 carta del taller v2", await download.Content.ReadAsStringAsync(ct));
        Assert.Equal(HttpStatusCode.OK, (await grand.GetAsync(memberLetter, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await secretaryB.GetAsync(lodgeLetter, ct)).StatusCode);
    }

    private static MultipartFormDataContent Upload(string text, string name, string contentType)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", name);
        return form;
    }

    private static HttpClient Client(WithdrawalLettersFactory factory, string role, Guid? organizationId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Synthetic-Role", role);
        if (organizationId is not null) client.DefaultRequestHeaders.Add("X-Synthetic-Lodge", organizationId.Value.ToString());
        return client;
    }

    private sealed class WithdrawalLettersFactory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<PmgmDbContext>();
                services.RemoveAll<DbContextOptions<PmgmDbContext>>();
                services.RemoveAll<GrandSecretariatDbContext>();
                services.RemoveAll<DbContextOptions<GrandSecretariatDbContext>>();
                services.AddDbContext<PmgmDbContext>(options => options.UseNpgsql(connectionString));
                services.AddDbContext<GrandSecretariatDbContext>(options => options.UseNpgsql(connectionString));
                services.RemoveAll<IDocumentObjectStore>();
                services.RemoveAll<IDocumentMalwareScanner>();
                services.AddSingleton<IDocumentObjectStore, InMemoryDocumentObjectStore>();
                services.AddSingleton<IDocumentMalwareScanner, CleanDocumentMalwareScanner>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = SyntheticHeaderAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = SyntheticHeaderAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = SyntheticHeaderAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, SyntheticHeaderAuthenticationHandler>(
                    SyntheticHeaderAuthenticationHandler.SchemeName, _ => { });
            });
        }
    }
}
