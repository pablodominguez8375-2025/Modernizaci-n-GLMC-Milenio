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
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.PhysicalLibrary;
using Xunit;
using MembershipEntity = PMGM.Api.Modules.Membership.Entities.Membership;

namespace PMGM.Api.Tests.Integration;

/// <summary>#1323 parte 2 — pedido, préstamo, renovación, devolución, parámetros y avisos, con el Hermano y su grado reales de la base.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class PhysicalLoanHttpTests
{
    private const string Base = "/api/biblioteca-fisica";

    [Fact]
    public async Task A_book_goes_from_request_to_return_under_the_librarians_parameters()
    {
        var cs = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs)) return;
        var ct = TestContext.Current.CancellationToken;
        using var root = new PmgmWebApplicationFactory(cs);
        using var factory = root.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddAuthentication(o => { o.DefaultAuthenticateScheme = SyntheticAuth.Name; o.DefaultChallengeScheme = SyntheticAuth.Name; o.DefaultForbidScheme = SyntheticAuth.Name; })
                .AddScheme<AuthenticationSchemeOptions, SyntheticAuth>(SyntheticAuth.Name, _ => { })));
        var tag = Guid.NewGuid().ToString("N")[..8];
        async Task InDb(Func<PmgmDbContext, IServiceProvider, Task> run) { await using var scope = factory.Services.CreateAsyncScope(); await run(scope.ServiceProvider.GetRequiredService<PmgmDbContext>(), scope.ServiceProvider); }
        var ids = new Dictionary<string, Guid>();
        await InDb(async (db, sp) =>
        {
            await db.Database.MigrateAsync(ct); await sp.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);
            await db.PhysicalLoanSettings.ExecuteDeleteAsync(ct);
            var workshop = new Organization { Name = $"Taller préstamos {tag}", Number = $"BF-{tag}"[..10], Type = "workshop" };
            db.Organizations.Add(workshop);
            foreach (var (name, degree, active) in new[] { ("aprendiz", "apprentice", true), ("maestro", "master", true), ("inactivo", "master", false) })
            {
                var member = new Member { Person = new Person { FirstNames = $"{name} {tag}", LastNames = "Sintético" }, CurrentDegree = degree };
                db.Members.Add(member);
                db.Memberships.Add(new MembershipEntity { Member = member, Organization = workshop, MembershipType = "regular", Status = MembershipCodes.MembershipStatus.Active });
                if (!active) db.InstitutionalStatusEvents.Add(new InstitutionalStatusEvent { Member = member, EventType = MembershipCodes.InstitutionalStatus.Inactive, EffectiveDate = new DateOnly(2026, 1, 1) });
                ids[name] = member.Id;
            }
            await db.SaveChangesAsync(ct);
            foreach (var (name, id) in ids)
                await db.Database.ExecuteSqlAsync($"INSERT INTO core.member_identity_links (\"Id\",\"MemberId\",\"Issuer\",\"Subject\",\"CreatedAtUtc\",\"CreatedBySubject\") VALUES ({Guid.NewGuid()},{id},{"urn:pmgm:unspecified-issuer"},{name + tag},{DateTimeOffset.UtcNow},{"test"})", ct);
        });
        using var client = factory.CreateClient();
        void As(string who)
        {
            client.DefaultRequestHeaders.Remove("X-Sub"); client.DefaultRequestHeaders.Add("X-Sub", who + tag);
            client.DefaultRequestHeaders.Remove("X-Role"); client.DefaultRequestHeaders.Add("X-Role", who == "bibliotecario" ? InstitutionalRoles.Librarian : "reader");
        }
        async Task<JsonElement> Get(string url) => await client.GetFromJsonAsync<JsonElement>(Base + url, ct);
        async Task<(HttpStatusCode Status, JsonElement Body)> Send(HttpMethod method, string url, object? body = null)
        {
            using var request = new HttpRequestMessage(method, Base + url) { Content = JsonContent.Create(body ?? new { }) };
            var r = await client.SendAsync(request, ct); var text = await r.Content.ReadAsStringAsync(ct);
            return (r.StatusCode, text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text));
        }
        Task<(HttpStatusCode Status, JsonElement Body)> Post(string url, object? body = null) => Send(HttpMethod.Post, url, body);
        async Task Refused(string because, HttpStatusCode status, string url, object? body = null)
        { var r = await Post(url, body); Assert.Equal(status, r.Status); Assert.Contains(because, r.Body.GetProperty("message").GetString()); }

        As("bibliotecario");
        var place = (await Post("/ubicaciones", new { name = "Valparaíso " + tag })).Body.GetProperty("id").GetGuid();
        async Task<(Guid Id, string[] Labels)> Book(string title, int degree, int quantity)
        {
            var r = (await Post("/libros", new { title = $"{title} {tag}", author = "Autor", minimumDegree = degree, placeId = place, condition = "good", origin = "initial", quantity })).Body;
            return (r.GetProperty("id").GetGuid(), r.GetProperty("labels").EnumerateArray().Select(x => x.GetString()!).ToArray());
        }
        var one = await Book("Uno", 1, 1); var two = await Book("Dos", 1, 2); var three = await Book("Tres", 1, 1); var secret = await Book("Reservado", 3, 1);
        var member = (await Get($"/hermanos?q=aprendiz {tag}")).GetProperty("items")[0];
        Assert.Equal(ids["aprendiz"], member.GetProperty("id").GetGuid());
        Assert.False(member.TryGetProperty("rut", out _));

        // El Hermano pide: grado, repetido, cupo y membresía.
        As("aprendiz");
        await Refused("no está", HttpStatusCode.NotFound, "/pedidos", new { bookId = secret.Id, placeId = place });
        var request = (await Post("/pedidos", new { bookId = one.Id, placeId = place })).Body.GetProperty("id").GetGuid();
        await Refused("Ya tiene", HttpStatusCode.Conflict, "/pedidos", new { bookId = one.Id, placeId = place });
        Assert.Equal(HttpStatusCode.OK, (await Post("/pedidos", new { bookId = two.Id, placeId = place })).Status);
        await Refused("máximo de 2", HttpStatusCode.Conflict, "/pedidos", new { bookId = three.Id, placeId = place });
        foreach (var url in new[] { "/mesa", "/hermanos?q=aprendiz", "/parametros", "/reportes/prestamos" }) Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Base + url, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post("/prestamos", new { memberId = ids["aprendiz"], label = one.Labels[0] })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, "/parametros", new { loanDays = 99, renewalDays = 9, maxRenewals = 9, maxLoans = 9, noticeDaysBefore = 3, holdDays = 7, blockWhenOverdue = false })).Status);
        As("inactivo"); await Refused("activo", HttpStatusCode.Conflict, "/pedidos", new { bookId = one.Id, placeId = place });
        As("maestro"); await Refused("no existe", HttpStatusCode.NotFound, $"/mis-libros/{request}/anular");

        // Varios pedidos del mismo título en la misma biblioteca: la Mesa informa el orden de llegada.
        var second = (await Post("/pedidos", new { bookId = two.Id, placeId = place })).Body.GetProperty("id").GetGuid();
        As("bibliotecario");
        var queue = (await Get($"/mesa?ubicacion={place}")).GetProperty("items").EnumerateArray().Where(x => x.GetProperty("title").GetString()!.StartsWith("Dos")).ToArray();
        Assert.Equal([(1, 2), (2, 2)], queue.Select(x => (x.GetProperty("queuePosition").GetInt32(), x.GetProperty("queueSize").GetInt32())));
        Assert.StartsWith("aprendiz", queue[0].GetProperty("member").GetString());
        Assert.Equal(second, queue[1].GetProperty("id").GetGuid());
        As("maestro"); Assert.Equal(HttpStatusCode.OK, (await Post($"/mis-libros/{second}/anular")).Status);

        // Se aparta, se entrega y el catálogo muestra la disponibilidad sin decir quién lo tiene.
        As("bibliotecario");
        Assert.Equal(2, (await Get($"/mesa?ubicacion={place}")).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await Post($"/pedidos/{request}/apartar")).Status);
        await Refused("apartado para otro", HttpStatusCode.Conflict, "/prestamos", new { memberId = ids["maestro"], label = one.Labels[0] });
        Assert.Equal(HttpStatusCode.OK, (await Post($"/pedidos/{request}/entregar")).Status);
        await Refused("ya está prestado", HttpStatusCode.Conflict, "/prestamos", new { memberId = ids["maestro"], label = one.Labels[0] });
        await Refused("grado", HttpStatusCode.Conflict, "/prestamos", new { memberId = ids["aprendiz"], label = secret.Labels[0] });
        As("maestro");
        var catalog = await Get($"?q=Uno {tag}");
        Assert.Equal("loaned", catalog.GetProperty("items")[0].GetProperty("copies")[0].GetProperty("availability").GetString());
        Assert.DoesNotContain("aprendiz", catalog.ToString());

        // Una baja no puede quitar un libro prestado.
        As("bibliotecario");
        var copy = catalog.GetProperty("items")[0].GetProperty("copies")[0].GetProperty("id").GetGuid();
        await Refused("prestado", HttpStatusCode.Conflict, $"/ejemplares/{copy}/baja", new { kind = "loss", on = "2026-12-30", note = "Prueba" });

        // Renovación: se niega si otro espera; se permite una vez.
        As("maestro"); var waiting = (await Post("/pedidos", new { bookId = one.Id, placeId = place })).Body.GetProperty("id").GetGuid();
        As("aprendiz"); await Refused("espera", HttpStatusCode.Conflict, $"/mis-libros/{request}/renovar");
        As("maestro"); Assert.Equal(HttpStatusCode.OK, (await Post($"/mis-libros/{waiting}/anular")).Status);
        As("aprendiz"); Assert.Equal(HttpStatusCode.OK, (await Post($"/mis-libros/{request}/renovar")).Status);
        await Refused("renovaciones", HttpStatusCode.Conflict, $"/mis-libros/{request}/renovar");
        Assert.Equal("active", (await Get("/mis-libros")).GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == request).GetProperty("status").GetString());

        // Parámetros: los cambia el Bibliotecario y rigen de inmediato para lo nuevo.
        As("bibliotecario");
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, "/parametros", new { loanDays = 0, renewalDays = 5, maxRenewals = 0, maxLoans = 1, noticeDaysBefore = 3, holdDays = 7, blockWhenOverdue = true })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, "/parametros", new { loanDays = 10, renewalDays = 5, maxRenewals = 0, maxLoans = 1, noticeDaysBefore = 3, holdDays = 7, blockWhenOverdue = true })).Status);
        var lent = (await Post("/prestamos", new { memberId = ids["maestro"], label = three.Labels[0].Replace("LIB-", "lib ") })).Body;
        Assert.Equal(DynamicAccessEndpoints.Today().AddDays(10).ToString("yyyy-MM-dd"), lent.GetProperty("dueOn").GetString());
        await Refused("máximo de 1", HttpStatusCode.Conflict, "/prestamos", new { memberId = ids["maestro"], label = secret.Labels[0] });
        await Send(HttpMethod.Put, "/parametros", new { loanDays = 30, renewalDays = 15, maxRenewals = 1, maxLoans = 5, noticeDaysBefore = 3, holdDays = 7, blockWhenOverdue = true });

        // Atraso: bloquea nuevos préstamos, se avisa una sola vez y encabeza el reporte.
        await InDb(async (db, sp) =>
        {
            var overdue = DynamicAccessEndpoints.Today().AddDays(-2);
            await db.PhysicalBookLoans.Where(x => x.Id == request).ExecuteUpdateAsync(s => s.SetProperty(x => x.DueOn, overdue), ct);
            for (var i = 0; i < 2; i++) await PhysicalLoanNotices.RunAsync(db, sp.GetRequiredService<PhysicalLoanNotifier>(), DynamicAccessEndpoints.Today(), ct);
            var bodies = await sp.GetRequiredService<NotificationDbContext>().NotificationMessages.Where(x => x.RecipientSubject == "aprendiz" + tag).Select(x => x.Subject).ToListAsync(ct);
            Assert.Single(bodies, x => x == "Biblioteca física: libro atrasado");
            Assert.Contains("Biblioteca física: libro listo para retirar", bodies);
            Assert.Contains("Biblioteca física: préstamo registrado", bodies);
        });
        await Refused("atrasado", HttpStatusCode.Conflict, "/prestamos", new { memberId = ids["aprendiz"], label = two.Labels[0] });
        var report = await Get($"/reportes/prestamos?ubicacion={place}");
        Assert.Equal(2, report.GetProperty("items")[0].GetProperty("overdueDays").GetInt32());
        Assert.StartsWith("aprendiz", report.GetProperty("items")[0].GetProperty("member").GetString());

        // Devolución: siempre se recibe, libera el ejemplar y queda en «últimos préstamos».
        Assert.Equal(HttpStatusCode.OK, (await Post($"/prestamos/{request}/devolver", new { condition = "regular" })).Status);
        await Refused("ya fue devuelto", HttpStatusCode.Conflict, $"/prestamos/{request}/devolver", new { condition = "good" });
        Assert.Equal("available", (await Get($"?q=Uno {tag}")).GetProperty("items")[0].GetProperty("copies")[0].GetProperty("availability").GetString());
        var last = await Get($"/reportes/ultimos?ubicacion={place}");
        Assert.Equal(2, last.GetProperty("items").GetArrayLength());
        Assert.Equal(1, last.GetProperty("counts").GetProperty("prestamos").GetInt32());

        // Un libro apartado que nadie retira se libera solo.
        var held = (await Get($"/mesa?ubicacion={place}")).GetProperty("items").EnumerateArray().Single(x => x.GetProperty("status").GetString() == "requested").GetProperty("id").GetGuid();
        await Post($"/pedidos/{held}/apartar");
        await InDb(async (db, sp) =>
        {
            await PhysicalLoanNotices.RunAsync(db, sp.GetRequiredService<PhysicalLoanNotifier>(), DynamicAccessEndpoints.Today().AddDays(8), ct);
            Assert.Equal("expired", (await db.PhysicalBookLoans.AsNoTracking().SingleAsync(x => x.Id == held, ct)).CancelledBy);
        });

        // Dos entregas simultáneas del mismo ejemplar: gana una sola.
        var race = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => client.PostAsJsonAsync(Base + "/prestamos", new { memberId = ids[i % 2 == 0 ? "aprendiz" : "maestro"], label = two.Labels[1] }, ct)));
        Assert.Single(race, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(race, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, r.StatusCode.ToString()));
        await InDb((db, _) => db.PhysicalLoanSettings.ExecuteDeleteAsync(ct));
    }

    private sealed class SyntheticAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "PhysicalLoanSynthetic";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Role"].FirstOrDefault() ?? "reader"; var sub = Request.Headers["X-Sub"].FirstOrDefault() ?? "nadie";
            var identity = new ClaimsIdentity([new Claim("sub", sub), new Claim("name", sub), new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, role)], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
