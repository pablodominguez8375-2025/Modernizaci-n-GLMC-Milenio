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
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Notifications;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Novedades de Comunicaciones: comparten el motor del Museo, pero cada área solo ve y administra lo suyo.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class OrderNewsHttpTests
{
    [Fact]
    public async Task Communications_publishes_news_and_museum_stays_separate()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        var tag = Guid.NewGuid().ToString("N")[..6];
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
            await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<CalendarDbContext>().Database.MigrateAsync(ct);
            // El grado se guarda como texto: un aprendiz solo con el grado de su ficha y un maestro con su evento de grado.
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var workshop = new Organization { Name = $"Taller novedades {tag}", Number = $"NV-{tag}", Type = "workshop" };
            db.Organizations.Add(workshop);
            foreach (var (name, current, degreeEvent) in new[] { ("aprendiz", "apprentice", (string?)null), ("maestro", "apprentice", "3° grado") })
            {
                var member = new Member { Person = new Person { FirstNames = name, LastNames = "Sintético" }, CurrentDegree = current };
                db.Members.Add(member);
                db.Memberships.Add(new Membership { Member = member, Organization = workshop, MembershipType = "regular", Status = "active" });
                if (degreeEvent is not null) db.DegreeEvents.Add(new DegreeEvent { MemberId = member.Id, OrganizationId = workshop.Id, Degree = degreeEvent, EventType = "exaltation", EffectiveDate = new DateOnly(2020, 1, 1) });
                await db.SaveChangesAsync(ct);
                await db.Database.ExecuteSqlAsync($"INSERT INTO core.member_identity_links (\"Id\",\"MemberId\",\"Issuer\",\"Subject\",\"CreatedAtUtc\",\"CreatedBySubject\") VALUES ({Guid.NewGuid()},{member.Id},{"urn:pmgm:unspecified-issuer"},{name + tag},{DateTimeOffset.UtcNow},{"qa"})", ct);
            }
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


        async Task<HttpStatusCode> StatusAsync(HttpMethod method, string url, object? json = null)
        {
            using var request = new HttpRequestMessage(method, url) { Content = json is null ? null : JsonContent.Create(json) };
            using var response = await client.SendAsync(request, ct);
            return response.StatusCode;
        }
        async Task<string> JsonAsync(string url) => await (await client.GetAsync(url, ct)).Content.ReadAsStringAsync(ct);
        const string news = "/api/comunicaciones/novedades";
        const string museum = "/api/museo";
        var title = "Novedad " + Guid.NewGuid().ToString("N");

        // Solo Comunicaciones escribe; ni el Museo, ni el Bibliotecario, ni un lector.
        foreach (var role in new[] { InstitutionalRoles.MuseumAdmin, InstitutionalRoles.Librarian, "reader" })
        {
            As(role, "sin-permiso-" + role);
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, news, new { title }));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, news + "/gestion"));
        }

        As(InstitutionalRoles.Communications, "comunicaciones");
        using var created = await client.PostAsJsonAsync(news, new { kind = "museum_history", title, summary = "Resumen", body = "Texto", imagePlacement = "left", minimumDegree = 3,
            meetingStartsAtUtc = "2027-01-16T22:30:00Z", meetingEndsAtUtc = "2027-01-17T00:00:00Z", meetingPlace = "Templo Principal" }, ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var entry = await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        Assert.Equal("order_news", entry.GetProperty("kind").GetString());
        Assert.Equal("draft", entry.GetProperty("status").GetString());
        var id = entry.GetProperty("id").GetGuid();
        Assert.Equal("Templo Principal", entry.GetProperty("meetingPlace").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(HttpMethod.Post, news, new { title = "ab" }));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(HttpMethod.Post, news, new { title, meetingStartsAtUtc = "2027-01-16T22:30:00Z" }));

        using var uploaded = await client.PostAsync($"{news}/{id}/archivos?titulo=Foto", Image(png, "image/png"), ct);
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var fileId = (await uploaded.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("id").GetGuid();
        using var fake = await client.PostAsync($"{news}/{id}/archivos?titulo=Foto", Image(Encoding.UTF8.GetBytes("no es una imagen"), "image/png"), ct);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, fake.StatusCode);

        // El borrador no lo ve un lector, ni sus fotografías.
        As("reader", "lector");
        Assert.DoesNotContain(title, await JsonAsync(news));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{news}/{id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{news}/archivos/{fileId}"));

        // El Museo no ve ni toca la novedad, ni siquiera conociendo su identificador; y no puede crear una desde su ruta.
        As(InstitutionalRoles.MuseumAdmin, "museo");
        Assert.DoesNotContain(title, await JsonAsync(museum + "/gestion"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{museum}/{id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Put, $"{museum}/{id}", new { title = "Cambio indebido" }));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Post, $"{museum}/{id}/publicar", new { notify = false }));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Delete, $"{museum}/{id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{museum}/archivos/{fileId}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Delete, $"{museum}/archivos/{fileId}"));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(HttpMethod.Post, museum, new { kind = "order_news", title }));
        using var museumCreated = await client.PostAsJsonAsync(museum, new { kind = "news", title = "Noticia del Museo " + title, minimumDegree = 3 }, ct);
        var museumId = (await museumCreated.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Post, $"{museum}/{museumId}/publicar", new { notify = true }));

        // Y Comunicaciones tampoco toca el Museo.
        As(InstitutionalRoles.Communications, "comunicaciones");
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{news}/{museumId}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Put, $"{museum}/{museumId}", new { title = "Cambio indebido" }));

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Post, $"{news}/{id}/publicar", new { notify = true }));
        Assert.Contains(title, await JsonAsync(news));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, $"{news}/archivos/{fileId}"));
        Assert.DoesNotContain(id.ToString(), await JsonAsync(museum));
        // Publicada solo para Maestros: el aprendiz no la ve ni recibe aviso; el maestro sí. El aviso del Museo sigue la misma regla.
        As("reader", "aprendiz" + tag);
        Assert.DoesNotContain(title, await JsonAsync(news));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{news}/archivos/{fileId}"));
        As("reader", "maestro" + tag);
        Assert.Contains(title, await JsonAsync(news));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var messages = scope.ServiceProvider.GetRequiredService<NotificationDbContext>().NotificationMessages.AsNoTracking();
            async Task<string[]> RecipientsAsync(Guid entryId) => await messages.Where(x => x.RelatedResourceId == entryId.ToString() && x.RecipientSubject != null && x.RecipientSubject.EndsWith(tag))
                .Select(x => x.TypeCode + "|" + x.RecipientSubject + "|" + x.ActionUrl).ToArrayAsync(ct);
            Assert.Equal([$"communications.news.published|maestro{tag}|/novedades/{id}"], await RecipientsAsync(id));
            var body = await messages.Where(x => x.RelatedResourceId == id.ToString()).Select(x => x.Body).FirstAsync(ct);
            Assert.Contains("Evento presencial: sábado 16 de enero, 19:30 h (hora de Chile), Templo Principal.", body);
            Assert.Equal([$"museum.entry.published|maestro{tag}|/museo"], await RecipientsAsync(museumId));
        }
        // Con fecha y publicada: queda en la Agenda de toda la Orden, para el mismo grado; al cambiar el lugar se actualiza sin duplicar.
        async Task<PMGM.Api.Modules.InstitutionalCalendar.Entities.InstitutionalCalendarEvent?> AgendaAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<CalendarDbContext>().CalendarEvents.AsNoTracking()
                .SingleOrDefaultAsync(x => x.SourceEntityType == "order-news" && x.SourceEntityId == id.ToString("N"), ct);
        }
        var agenda = await AgendaAsync();
        Assert.NotNull(agenda);
        Assert.Equal(("order", "institutional", "confirmed", "master", "Templo Principal"), (agenda.ScopeType, agenda.Visibility, agenda.Status, agenda.Grade, agenda.LocationDisplay));
        Assert.Null(agenda.OrganizationId);
        As(InstitutionalRoles.Communications, "comunicaciones");
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Put, $"{news}/{id}", new { title, minimumDegree = 1, meetingStartsAtUtc = "2027-01-16T22:30:00Z", meetingEndsAtUtc = "2027-01-17T00:00:00Z", meetingPlace = "Salón de honor" }));
        agenda = await AgendaAsync();
        Assert.Equal(("Salón de honor", null), (agenda!.LocationDisplay, agenda.Grade));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Put, $"{news}/{id}", new { title, minimumDegree = 1 }));
        Assert.Equal("cancelled", (await AgendaAsync())!.Status);
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(HttpMethod.Delete, $"{news}/{id}"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Post, $"{news}/{id}/despublicar"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Delete, $"{news}/{id}"));

        await using var check = factory.Services.CreateAsyncScope();
        var actions = await check.ServiceProvider.GetRequiredService<PmgmDbContext>().AuditEvents.AsNoTracking()
            .Where(x => x.EntityId == id.ToString()).Select(x => x.Action).ToListAsync(ct);
        Assert.Contains("comunicaciones.novedades.contenido.creado", actions);
        Assert.Contains("comunicaciones.novedades.contenido.publicado", actions);
        Assert.Contains("comunicaciones.novedades.contenido.eliminado", actions);
        Assert.DoesNotContain(actions, x => x.StartsWith("museo.", StringComparison.Ordinal));
    }

    /// <summary>Comunicaciones nombra colaborador a un Hermano: prepara borradores sin publicar y conserva todos sus demás menús.</summary>
    [Fact]
    public async Task Communications_names_a_collaborator_who_prepares_drafts_and_keeps_own_access()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        var tag = Guid.NewGuid().ToString("N")[..6];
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
            await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<CalendarDbContext>().Database.MigrateAsync(ct);
            // El grado se guarda como texto: un aprendiz solo con el grado de su ficha y un maestro con su evento de grado.
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var workshop = new Organization { Name = $"Taller novedades {tag}", Number = $"NV-{tag}", Type = "workshop" };
            db.Organizations.Add(workshop);
            foreach (var (name, current, degreeEvent) in new[] { ("aprendiz", "apprentice", (string?)null), ("maestro", "apprentice", "3° grado") })
            {
                var member = new Member { Person = new Person { FirstNames = name, LastNames = "Sintético" }, CurrentDegree = current };
                db.Members.Add(member);
                db.Memberships.Add(new Membership { Member = member, Organization = workshop, MembershipType = "regular", Status = "active" });
                if (degreeEvent is not null) db.DegreeEvents.Add(new DegreeEvent { MemberId = member.Id, OrganizationId = workshop.Id, Degree = degreeEvent, EventType = "exaltation", EffectiveDate = new DateOnly(2020, 1, 1) });
                await db.SaveChangesAsync(ct);
                await db.Database.ExecuteSqlAsync($"INSERT INTO core.member_identity_links (\"Id\",\"MemberId\",\"Issuer\",\"Subject\",\"CreatedAtUtc\",\"CreatedBySubject\") VALUES ({Guid.NewGuid()},{member.Id},{"urn:pmgm:unspecified-issuer"},{name + tag},{DateTimeOffset.UtcNow},{"qa"})", ct);
            }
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


        async Task<HttpStatusCode> StatusAsync(HttpMethod method, string url, object? json = null)
        {
            using var request = new HttpRequestMessage(method, url) { Content = json is null ? null : JsonContent.Create(json) };
            using var response = await client.SendAsync(request, ct);
            return response.StatusCode;
        }
        async Task<string> JsonAsync(string url) => await (await client.GetAsync(url, ct)).Content.ReadAsStringAsync(ct);
        const string news = "/api/comunicaciones/novedades";
        const string collaborators = "/api/comunicaciones/colaboradores";
        const string magazines = "/api/biblioteca/editorial/revistas";
        var brother = "maestro" + tag;
        void AsBrother() { As("reader", brother); client.DefaultRequestHeaders.Remove("X-Lodge"); client.DefaultRequestHeaders.Add("X-Lodge", "1"); }
        void AsRole(string role) { client.DefaultRequestHeaders.Remove("X-Lodge"); As(role, "cargo-" + role); }

        AsBrother();
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, news, new { title = "Sin permiso" }));
        var agendaBefore = await StatusAsync(HttpMethod.Get, "/api/notifications/me");

        AsRole(InstitutionalRoles.Librarian);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, collaborators));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, magazines));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, magazines, new { title = "Revista del Bibliotecario", documentType = "magazine" }));
        var libraryVersion = JsonDocument.Parse(await JsonAsync("/api/biblioteca/colaboradores")).RootElement.GetProperty("version").GetInt32();
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(HttpMethod.Post, "/api/biblioteca/colaboradores",
            new { subject = brother, category = "bulletin", actions = new[] { "view", "edit" }, effectiveFrom = "2026-01-01", expectedVersion = libraryVersion }));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Put, "/api/biblioteca/categorias/magazine", new { label = "Otra revista" }));

        AsRole(InstitutionalRoles.Communications);
        // Comunicaciones crea su boletín sin elegir colección: no tiene Gestión Documental.
        Assert.Equal(HttpStatusCode.Created, await StatusAsync(HttpMethod.Post, magazines, new { title = "Boletín " + tag, documentType = "bulletin" }));
        foreach (var (category, actions) in new[] { ("order_news", new[] { "view", "create", "write", "edit" }), ("bulletin", ["view", "create", "edit"]) })
        {
            var version = JsonDocument.Parse(await JsonAsync(collaborators)).RootElement.GetProperty("version").GetInt32();
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Post, collaborators,
                new { subject = brother, category, actions, effectiveFrom = "2026-01-01", expectedVersion = version }));
        }

        AsBrother();
        using var created = await client.PostAsJsonAsync(news, new { title = "Borrador del colaborador " + tag, minimumDegree = 3 }, ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("id").GetGuid();
        Assert.Contains(id.ToString(), await JsonAsync(news + "/gestion"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Put, $"{news}/{id}", new { title = "Borrador corregido " + tag }));
        using var photo = await client.PostAsync($"{news}/{id}/archivos?titulo=Foto", Image(png, "image/png"), ct);
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, $"{news}/{id}/publicar", new { notify = true }));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Delete, $"{news}/{id}")); // no se le delegó eliminar
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, collaborators)); // no puede dar acceso a otros
        Assert.Equal(HttpStatusCode.Created, await StatusAsync(HttpMethod.Post, magazines, new { title = "Boletín del colaborador " + tag, documentType = "bulletin" }));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, magazines, new { title = "Revista del colaborador", documentType = "magazine" }));
        // Conserva lo suyo: la Biblioteca y su bandeja responden igual que antes de ser colaborador.
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/biblioteca/buscar"));
        Assert.Equal(agendaBefore, await StatusAsync(HttpMethod.Get, "/api/notifications/me"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/museo"));

        AsRole(InstitutionalRoles.Communications);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Post, $"{news}/{id}/publicar", new { notify = false }));
        AsBrother();
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Put, $"{news}/{id}", new { title = "Cambio a lo publicado" }));

        // Un aprendiz colaborador no prepara ni ve novedades de un grado superior al suyo.
        AsRole(InstitutionalRoles.Communications);
        var next = JsonDocument.Parse(await JsonAsync(collaborators)).RootElement.GetProperty("version").GetInt32();
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Post, collaborators,
            new { subject = "aprendiz" + tag, category = "order_news", actions = new[] { "view", "create" }, effectiveFrom = "2026-01-01", expectedVersion = next }));
        using var masters = await client.PostAsJsonAsync(news, new { title = "Solo Maestros " + tag, minimumDegree = 3 }, ct);
        var mastersId = (await masters.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("id").GetGuid();
        As("reader", "aprendiz" + tag); client.DefaultRequestHeaders.Add("X-Lodge", "1");
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(HttpMethod.Post, news, new { title = "Para Maestros", minimumDegree = 3 }));
        Assert.DoesNotContain(mastersId.ToString(), await JsonAsync(news + "/gestion"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(HttpMethod.Get, $"{news}/{mastersId}"));
    }

    private sealed class SyntheticRoleAuth(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "OrderNewsSynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Role"].FirstOrDefault() ?? "reader";
            var subject = Request.Headers["X-Subject"].FirstOrDefault() ?? "reader";
            var identity = new ClaimsIdentity(
            [
                new Claim("sub", subject),
                new Claim("name", subject),
                // X-Lodge: Hermano sin cargo de la Orden, solo con su Taller.
                Request.Headers.ContainsKey("X-Lodge") ? new Claim(InstitutionalClaims.Organization, Guid.NewGuid().ToString()) : new Claim(InstitutionalClaims.Scope, "order"),
                new Claim(InstitutionalClaims.Role, role)
            ], Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
