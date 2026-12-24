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
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.DocumentManagement;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Anexos del Protocolo 2026 de una iniciación: la Secretaría del Taller sube los archivos; Gran Secretaría los descarga; otro Taller no.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class CeremonyAnnexFilesHttpTests
{
    [Fact]
    public async Task Lodge_secretary_uploads_initiation_annex_files_and_only_authorized_roles_download_them()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AnnexFilesFactory(connectionString);
        var lodgeA = Guid.NewGuid();
        var lodgeB = Guid.NewGuid();
        var requestId = Guid.NewGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var a = new Organization { Id = lodgeA, Name = $"Taller Anexos A {lodgeA:N}", Number = "ANX-A", Type = "workshop", Country = "Chile", OrienteCode = "santiago" };
            var b = new Organization { Id = lodgeB, Name = $"Taller Anexos B {lodgeB:N}", Number = "ANX-B", Type = "workshop" };
            var candidate = new Person { FirstNames = "Insinuado", LastNames = "Anexos CI" };
            db.AddRange(a, b, candidate);
            db.CeremonyRequests.Add(new CeremonyRequest
            {
                Id = requestId, Organization = a, OrganizationId = a.Id,
                CandidatePerson = candidate, CandidatePersonId = candidate.Id,
                CeremonyType = CeremonyCodes.Type.Initiation, Status = CeremonyCodes.RequestStatus.UnderReview
            });
            await db.SaveChangesAsync(ct);
        }

        using var secretaryA = Client(factory, InstitutionalRoles.TallerSecretaria, lodgeA);
        using var secretaryB = Client(factory, InstitutionalRoles.TallerSecretaria, lodgeB);
        using var grand = Client(factory, InstitutionalRoles.GranSecretaria, null);
        var form = $"/api/gran-secretaria/ceremonias/{requestId}/anexos/formulario_solicitud_ceremonias/archivo";
        var cedula = $"/api/gran-secretaria/ceremonias/{requestId}/anexos/antecedentes_cedula/archivo";

        Assert.Equal(HttpStatusCode.Forbidden, (await secretaryB.PostAsync(form, Upload("%PDF-1.7 x", "formulario.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secretaryA.PostAsync($"/api/gran-secretaria/ceremonias/{requestId}/anexos/otro/archivo", Upload("%PDF-1.7 x", "x.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await secretaryA.PostAsync(form, Upload("no es pdf", "formulario.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await secretaryA.PostAsync(form, Upload("%PDF-1.7 x", "formulario.exe", "application/octet-stream"), ct)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await secretaryA.PostAsync(form, Upload("%PDF-1.7 formulario", "formulario.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secretaryA.PostAsync(cedula, Upload("%PDF-1.7 cedula", "cedula.pdf", "application/pdf"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secretaryA.PostAsync(form, Upload("%PDF-1.7 formulario v2", "formulario2.pdf", "application/pdf"), ct)).StatusCode);

        var protocol = await secretaryA.GetFromJsonAsync<JsonElement>($"/api/gran-secretaria/ceremonias/{requestId}/protocolo", ct);
        var annexes = protocol.GetProperty("annexes").EnumerateArray().ToList();
        Assert.Contains(annexes, x => x.GetProperty("code").GetString() == "fondo_defuncion_incorporacion");
        var formulario = annexes.Single(x => x.GetProperty("code").GetString() == "formulario_solicitud_ceremonias");
        Assert.True(formulario.GetProperty("present").GetBoolean());
        Assert.Equal("formulario2.pdf", formulario.GetProperty("file").GetProperty("fileName").GetString());
        Assert.DoesNotContain("formulario_solicitud_ceremonias", protocol.GetProperty("missingAnnexes").EnumerateArray().Select(x => x.GetString()));

        var download = await secretaryA.GetAsync(form, ct);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("%PDF-1.7 formulario v2", await download.Content.ReadAsStringAsync(ct));
        Assert.Equal(HttpStatusCode.OK, (await grand.GetAsync(cedula, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await secretaryB.GetAsync(form, ct)).StatusCode);
    }

    private static MultipartFormDataContent Upload(string text, string name, string contentType)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", name);
        return form;
    }

    private static HttpClient Client(AnnexFilesFactory factory, string role, Guid? organizationId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Synthetic-Role", role);
        if (organizationId is not null) client.DefaultRequestHeaders.Add("X-Synthetic-Lodge", organizationId.Value.ToString());
        return client;
    }

    private sealed class AnnexFilesFactory(string connectionString) : WebApplicationFactory<Program>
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
