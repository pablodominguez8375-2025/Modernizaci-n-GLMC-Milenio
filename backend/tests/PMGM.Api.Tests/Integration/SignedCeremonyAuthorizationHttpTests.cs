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
using PMGM.Api.Modules.Audit.Entities;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.DocumentManagement;
using PMGM.Api.Modules.GrandSecretariat;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Plancha de Autorización firmada: Gran Secretaría sube el PDF; solo ella y el Taller de la ceremonia lo descargan.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class SignedCeremonyAuthorizationHttpTests
{
    [Fact]
    public async Task Grand_secretariat_uploads_signed_pdf_and_only_the_ceremony_lodge_can_download_it()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new SignedAuthorizationFactory(connectionString);
        var lodgeA = Guid.NewGuid();
        var lodgeB = Guid.NewGuid();
        var ceremonyId = Guid.NewGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var a = new Organization { Id = lodgeA, Name = $"Taller PDF A {lodgeA:N}", Number = "PDF-A", Type = "workshop" };
            var b = new Organization { Id = lodgeB, Name = $"Taller PDF B {lodgeB:N}", Number = "PDF-B", Type = "workshop" };
            var ceremony = new CeremonyRequest
            {
                Id = ceremonyId, OrganizationId = a.Id, Organization = a,
                CeremonyType = CeremonyCodes.Type.WageIncrease, ProposedDate = new DateOnly(2026, 11, 20),
                Status = CeremonyCodes.RequestStatus.Authorized
            };
            db.AddRange(a, b, ceremony);
            db.CeremonyValidations.Add(new CeremonyValidation
            {
                CeremonyRequestId = ceremonyId, ValidationType = CeremonyProtocolPolicy.AnnexValidationType,
                Status = CeremonyCodes.ValidationStatus.Approved, AsOfDate = new DateOnly(2026, 11, 10),
                SourceReference = "pdf-firmado-ci",
                Notes = JsonSerializer.Serialize(new[]
                {
                    new ProtocolAnnexState("taller_ultimo_pago_cuota", true, "D1"),
                    new ProtocolAnnexState("derecho_ceremonia_beneficiario", true, "D2"),
                    new ProtocolAnnexState("fondo_defuncion_reposiciones", true, "D3"),
                    new ProtocolAnnexState("cuota_hospitalidad", true, "D4"),
                    new ProtocolAnnexState("antecedentes_cedula", true, "D5"),
                    new ProtocolAnnexState("decreto_1719_extranjero", true, "D6")
                })
            });
            db.AuditEvents.Add(new AuditEvent
            {
                Action = "ceremony.authorization.approved", EntityType = nameof(CeremonyRequest),
                EntityId = ceremonyId.ToString(), OrganizationId = a.Id, Result = "success",
                CorrelationId = Guid.NewGuid().ToString("D"), ActorSubject = "ci-authorizer",
                MetadataJson = JsonSerializer.Serialize(new { evaluatedAsOf = "2026-11-10", approved = true })
            });
            await db.SaveChangesAsync(ct);
        }

        using var grand = Client(factory, InstitutionalRoles.GranSecretaria, null);
        using var secretaryA = Client(factory, InstitutionalRoles.TallerSecretaria, lodgeA);
        using var secretaryB = Client(factory, InstitutionalRoles.TallerSecretaria, lodgeB);
        var route = $"/api/gran-secretaria/ceremonias/{ceremonyId}/autorizacion-firmada";

        // El Taller no puede emitirla.
        Assert.Equal(HttpStatusCode.Forbidden, (await secretaryA.PostAsync(route, Pdf("%PDF-1.7 firmado"), ct)).StatusCode);
        // Un archivo que no es PDF se rechaza.
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await grand.PostAsync(route, Pdf("no es un pdf"), ct)).StatusCode);

        var upload = await grand.PostAsync(route, Pdf("%PDF-1.7 firmado por Gran Secretaría"), ct);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var json = await upload.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.True(json.GetProperty("hasFile").GetBoolean());
        Assert.Equal("plancha.pdf", json.GetProperty("fileName").GetString());
        var documentId = json.GetProperty("id").GetGuid();

        // Una sola Plancha vigente por ceremonia.
        Assert.Equal(HttpStatusCode.Conflict, (await grand.PostAsync(route, Pdf("%PDF-1.7 otra"), ct)).StatusCode);

        // El Taller dueño de la ceremonia la ve y la descarga; el contenido es el mismo.
        var options = await secretaryA.GetFromJsonAsync<JsonElement>($"/api/secretaria/talleres/{lodgeA}/autorizaciones-ceremonia", ct);
        Assert.True(options.GetProperty("items").EnumerateArray().Single().GetProperty("hasFile").GetBoolean());
        var download = await secretaryA.GetAsync($"/api/gran-secretaria/documentos/{documentId}/archivo", ct);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("%PDF-1.7 firmado por Gran Secretaría", await download.Content.ReadAsStringAsync(ct));
        Assert.Equal(HttpStatusCode.OK, (await grand.GetAsync($"/api/gran-secretaria/documentos/{documentId}/archivo", ct)).StatusCode);

        // Otro Taller no accede.
        Assert.Equal(HttpStatusCode.Forbidden, (await secretaryB.GetAsync($"/api/gran-secretaria/documentos/{documentId}/archivo", ct)).StatusCode);
    }

    private static MultipartFormDataContent Pdf(string text)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "plancha.pdf");
        return form;
    }

    private static HttpClient Client(SignedAuthorizationFactory factory, string role, Guid? organizationId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Synthetic-Role", role);
        if (organizationId is not null) client.DefaultRequestHeaders.Add("X-Synthetic-Lodge", organizationId.Value.ToString());
        return client;
    }

    private sealed class SignedAuthorizationFactory(string connectionString) : WebApplicationFactory<Program>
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
