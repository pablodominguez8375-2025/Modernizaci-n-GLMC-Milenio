using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;
using PMGM.Api.Modules.DocumentManagement.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Portada personalizada de la Biblioteca: quién la gestiona, validación de la imagen y lectura.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class LibraryCoverHttpTests
{
    [Fact]
    public async Task Librarian_manages_cover_of_any_category_and_others_cannot()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        var objectStore = new InMemoryDocumentObjectStore();
        using var root = new PmgmWebApplicationFactory(cs);
        using var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDocumentObjectStore>();
                services.RemoveAll<IDocumentMalwareScanner>();
                services.AddSingleton<IDocumentObjectStore>(objectStore);
                services.AddSingleton<IDocumentMalwareScanner>(new CleanDocumentMalwareScanner());
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = SyntheticRoleAuth.Name;
                    options.DefaultChallengeScheme = SyntheticRoleAuth.Name;
                    options.DefaultForbidScheme = SyntheticRoleAuth.Name;
                }).AddScheme<AuthenticationSchemeOptions, SyntheticRoleAuth>(SyntheticRoleAuth.Name, _ => { });
            }));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<PmgmDbContext>().Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<DocumentManagementDbContext>().Database.MigrateAsync(ct);
        }
        using var client = factory.CreateClient();
        void As(string role, string subject)
        {
            client.DefaultRequestHeaders.Remove("X-Role");
            client.DefaultRequestHeaders.Remove("X-Subject");
            client.DefaultRequestHeaders.Add("X-Role", role);
            client.DefaultRequestHeaders.Add("X-Subject", subject);
        }
        static ByteArrayContent Image(byte[] bytes, string contentType)
        {
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            return content;
        }
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8 };

        As(InstitutionalRoles.Librarian, "bibliotecario-" + Guid.NewGuid().ToString("N"));
        using var draft = await client.PostAsJsonAsync("/api/biblioteca/gestion/publicaciones",
            new { categoryCode = "book", title = "Libro con portada", authorName = "Autor", topic = "Historia", edition = "1ª", description = "Abstract.", minimumDegreeRequired = 1 }, ct);
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var id = (await draft.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("documentId").GetGuid();
        var url = $"/api/biblioteca/{id}/portada";

        // Sin portada: 404. Los demás perfiles no pueden subirla ni quitarla.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url, ct)).StatusCode);
        foreach (var role in new[] { InstitutionalRoles.Communications, InstitutionalRoles.GranLogiaAdmin, InstitutionalRoles.GrandArchivist, "reader" })
        {
            As(role, "otro-" + role);
            using var body = Image(png, "image/png");
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync(url, body, ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync(url, ct)).StatusCode);
        }

        As(InstitutionalRoles.Librarian, "bibliotecario-2");
        // Tipo no permitido, firma falsa y exceso de tamaño.
        using (var pdf = Image(Encoding.ASCII.GetBytes("%PDF-1.4"), "application/pdf"))
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await client.PutAsync(url, pdf, ct)).StatusCode);
        using (var fake = Image(Encoding.ASCII.GetBytes("no soy una imagen"), "image/png"))
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await client.PutAsync(url, fake, ct)).StatusCode);
        using (var big = Image(new byte[LibraryCoverEndpoints.MaxCoverBytes + 1], "image/png"))
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PutAsync(url, big, ct)).StatusCode);

        using (var ok = Image(png, "image/png"))
        {
            var set = await client.PutAsync(url, ok, ct);
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        }
        var fetched = await client.GetAsync(url, ct);
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal("image/png", fetched.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await fetched.Content.ReadAsByteArrayAsync(ct));

        // Un lector no ve la portada de un borrador (no publicado).
        As("reader", "hermano-lector");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url, ct)).StatusCode);

        // Reemplazo y quitar: queda auditado y el objeto anterior se elimina.
        As(InstitutionalRoles.Librarian, "bibliotecario-3");
        var jpg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };
        using (var replace = Image(jpg, "image/jpeg"))
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsync(url, replace, ct)).StatusCode);
        Assert.Equal("image/jpeg", (await client.GetAsync(url, ct)).Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(url, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url, ct)).StatusCode);

        await using var check = factory.Services.CreateAsyncScope();
        var documents = check.ServiceProvider.GetRequiredService<DocumentManagementDbContext>();
        var doc = await documents.InstitutionalDocuments.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        Assert.Null(doc.CoverObjectKey);
        var actions = await documents.AuditEvents.AsNoTracking().Where(x => x.EntityId == id.ToString()).Select(x => x.Action).ToListAsync(ct);
        Assert.Contains("library.cover.set", actions);
        Assert.Contains("library.cover.removed", actions);
        Assert.Contains("library.cover.signature_rejected", actions);
    }

    private sealed class SyntheticRoleAuth(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "LibraryCoverSynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Role"].FirstOrDefault() ?? "reader";
            var subject = Request.Headers["X-Subject"].FirstOrDefault() ?? "reader";
            var identity = new ClaimsIdentity(
            [
                new Claim("sub", subject),
                new Claim("name", subject),
                new Claim(InstitutionalClaims.Scope, "order"),
                new Claim(InstitutionalClaims.Role, role)
            ], Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
