using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using MembershipEntity = PMGM.Api.Modules.Membership.Entities.Membership;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>Solicitud de ceremonia de Aumento de Salario / Exaltación por la Secretaría (Sponsor 16-dic-2026): borrador, confirmación del Venerable y envío.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class AdvancementCeremonyRequestHttpTests
{
    [Fact]
    public async Task Secretary_drafts_venerable_confirms_and_submit_waits_for_taller_requirements()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);

        Guid organizationId, apprenticeId, fellowId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var organization = new Organization { Name = $"Taller Ascenso CI {Guid.NewGuid():N}", Number = $"AS-{Guid.NewGuid():N}"[..10], Type = "workshop" };
            db.Organizations.Add(organization);
            Member Add(string first, string degree)
            {
                var member = new Member { Person = new Person { FirstNames = first, LastNames = "Ascenso CI" }, CurrentDegree = degree };
                db.Members.Add(member);
                db.Memberships.Add(new MembershipEntity { Member = member, Organization = organization, MembershipType = "regular", Status = MembershipCodes.MembershipStatus.Active });
                db.DegreeEvents.Add(new DegreeEvent { Member = member, OrganizationId = organization.Id, Degree = degree, EventType = "initiation", EffectiveDate = new DateOnly(2020, 1, 1) });
                return member;
            }
            var apprentice = Add("Aprendiz", "apprentice");
            var fellow = Add("Companero", "fellowcraft");
            await db.SaveChangesAsync(ct);
            organizationId = organization.Id; apprenticeId = apprentice.Id; fellowId = fellow.Id;
        }

        HttpClient As(string role)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
            client.DefaultRequestHeaders.Add("X-Test-Organization", organizationId.ToString());
            return client;
        }
        using var secretary = As(InstitutionalRoles.TallerSecretaria);
        using var venerable = As(InstitutionalRoles.TallerVenerable);
        using var treasurer = As(InstitutionalRoles.TallerTesoreria);
        const string url = "/api/ceremonias/solicitudes";
        object Body(Guid member, string type, string? agreement = "Acta 12/2026") => new
        { organizationId, ceremonyType = type, memberId = member, proposedDate = new DateOnly(2027, 1, 20), notes = "CI", draft = true, lodgeAgreementReference = agreement, chamberApprovalDate = new DateOnly(2026, 12, 1), presentMasters = 9, votesInFavor = 7, votesAgainst = 2 };

        // Quien no es Secretaría no crea; el Venerable tampoco (confirma, no solicita).
        Assert.Equal(HttpStatusCode.Forbidden, (await treasurer.PostAsJsonAsync(url, Body(apprenticeId, "wage_increase"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await venerable.PostAsJsonAsync(url, Body(apprenticeId, "wage_increase"), ct)).StatusCode);
        // Acuerdo del Taller obligatorio; secuencia de grados válida.
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(url, Body(apprenticeId, "wage_increase", null), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(url, Body(apprenticeId, "exaltation"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(url, Body(fellowId, "wage_increase"), ct)).StatusCode);
        // Reglamento 3.3: sin conteo de votos no se crea; con menos de 2/3 de los Maestros asistentes tampoco (5 de 9 no alcanza).
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(url, new { organizationId, ceremonyType = "wage_increase", memberId = apprenticeId, draft = true, lodgeAgreementReference = "Acta 12/2026", chamberApprovalDate = new DateOnly(2026, 12, 1) }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await secretary.PostAsJsonAsync(url, new { organizationId, ceremonyType = "wage_increase", memberId = apprenticeId, draft = true, lodgeAgreementReference = "Acta 12/2026", chamberApprovalDate = new DateOnly(2026, 12, 1), presentMasters = 9, votesInFavor = 5, votesAgainst = 4 }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(url, new { organizationId, ceremonyType = "wage_increase", memberId = apprenticeId, draft = true, lodgeAgreementReference = "Acta 12/2026", chamberApprovalDate = new DateOnly(2026, 12, 1), presentMasters = 3, votesInFavor = 3, votesAgainst = 2 }, ct)).StatusCode);

        // Sin fecha de Cámara del Medio se rechaza.
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(url, new { organizationId, ceremonyType = "wage_increase", memberId = apprenticeId, draft = true, lodgeAgreementReference = "Acta CI" }, ct)).StatusCode);
        var created = await secretary.PostAsJsonAsync(url, Body(apprenticeId, "wage_increase"), ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var json = await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        Assert.Equal("draft", json.GetProperty("status").GetString());
        var id = json.GetProperty("id").GetGuid();
        // Una segunda solicitud activa del mismo hermano y ceremonia se rechaza.
        Assert.Equal(HttpStatusCode.Conflict, (await secretary.PostAsJsonAsync(url, Body(apprenticeId, "wage_increase"), ct)).StatusCode);

        // Sin confirmación del Venerable no se envía; la Secretaría no puede confirmar.
        var early = await secretary.PostAsync($"{url}/{id}/enviar", null, ct);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("lodge_agreement_pending", (await early.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await secretary.PostAsync($"{url}/{id}/confirmacion-venerable", null, ct)).StatusCode);

        // El Venerable confirma (una sola vez); el envío queda detenido por los requisitos del Taller y el borrador se conserva.
        Assert.Equal(HttpStatusCode.OK, (await venerable.PostAsync($"{url}/{id}/confirmacion-venerable", null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await venerable.PostAsync($"{url}/{id}/confirmacion-venerable", null, ct)).StatusCode);
        var blocked = await secretary.PostAsync($"{url}/{id}/enviar", null, ct);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("advancement_requirements_pending", (await blocked.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("code").GetString());
        // La Secretaría y el Venerable ven el borrador en su Taller; Tesorería no; Gran Secretaría no lo ve hasta el envío.
        var listUrl = $"/api/ceremonias/talleres/{organizationId}/solicitudes-ascenso";
        var mine = await secretary.GetFromJsonAsync<JsonElement>(listUrl, ct);
        var item = mine.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == id);
        Assert.Equal("draft", item.GetProperty("status").GetString());
        Assert.True(item.GetProperty("venerableConfirmed").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await venerable.GetAsync(listUrl, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await treasurer.GetAsync(listUrl, ct)).StatusCode);
        using var grand = factory.CreateClient();
        var queue = await grand.GetFromJsonAsync<JsonElement>("/api/institutional/ceremonias/bandeja", ct);
        Assert.DoesNotContain(queue.GetProperty("items").EnumerateArray(), x => x.GetProperty("id").GetGuid() == id);
        await using var verify = factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PmgmDbContext>();
        Assert.Equal("draft", (await verifyDb.CeremonyRequests.AsNoTracking().SingleAsync(x => x.Id == id, ct)).Status);
        Assert.Equal("not_requested", item.GetProperty("dispensationStatus").GetString());

        // Una declaración libre no habilita el envío; un expediente de dispensa real (Cámara de Maestros) sí.
        verifyDb.AdvancementDispensationCases.Add(new AdvancementDispensationCase
        {
            CeremonyRequestId = id, OrganizationId = organizationId, MemberId = apprenticeId,
            Foundation = "Dispensa de prueba con fundamento suficiente", EligibleMasterIdsJson = "[]", ReductionsJson = "[]",
            Status = AdvancementDispensationCaseStatuses.CouncilApproved, SubmittedBySubject = "test"
        });
        await verifyDb.SaveChangesAsync(ct);
        var withCase = (await secretary.GetFromJsonAsync<JsonElement>(listUrl, ct)).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("id").GetGuid() == id);
        Assert.Equal("council_approved", withCase.GetProperty("dispensationStatus").GetString());
        Assert.Equal(HttpStatusCode.OK, (await secretary.PostAsync($"{url}/{id}/enviar", null, ct)).StatusCode);
        Assert.Equal("under_review", (await verifyDb.CeremonyRequests.AsNoTracking().SingleAsync(x => x.Id == id, ct)).Status);

        // Anexos del protocolo: solo la Secretaría del Taller los registra; códigos desconocidos se rechazan.
        var annexUrl = $"/api/gran-secretaria/ceremonias/{id}/anexos";
        object Annexes(string code) => new { annexes = new[] { new { code, present = true, reference = "Comprobante CI" } } };
        Assert.Equal(HttpStatusCode.Forbidden, (await treasurer.PostAsJsonAsync(annexUrl, Annexes("taller_ultimo_pago_cuota"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await secretary.PostAsJsonAsync(annexUrl, Annexes("anexo_inventado"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secretary.PostAsJsonAsync(annexUrl, Annexes("taller_ultimo_pago_cuota"), ct)).StatusCode);
        var afterAnnex = (await secretary.GetFromJsonAsync<JsonElement>(listUrl, ct)).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("id").GetGuid() == id);
        Assert.Equal("pending", afterAnnex.GetProperty("annexesStatus").GetString());
        Assert.Contains(afterAnnex.GetProperty("annexes").EnumerateArray(), a =>
            a.GetProperty("code").GetString() == "taller_ultimo_pago_cuota" && a.GetProperty("present").GetBoolean());

        // La verificación de anexos conserva su motivo (el auditor descarta «Notes») y aparece en el historial de revisión.
        using var verifier = factory.CreateClient();
        verifier.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranSecretaria);
        Assert.Equal(HttpStatusCode.OK, (await verifier.PostAsJsonAsync(
            $"/api/gran-secretaria/ceremonias/{id}/anexos/verificar", new { approved = false, notes = "Revisar la referencia del comprobante de cuota" }, ct)).StatusCode);
        var verificationHistory = await verifier.GetFromJsonAsync<JsonElement>($"/api/gran-secretaria/ceremonias/{id}/historial-revision", ct);
        Assert.Contains(verificationHistory.GetProperty("notes").EnumerateArray(), n =>
            n.GetProperty("notes").GetString() == "Revisar la referencia del comprobante de cuota");

        // Gran Secretaría observa: el Taller ve el motivo y puede corregir y reenviar la misma solicitud.
        using var grandSecretary = factory.CreateClient();
        grandSecretary.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranSecretaria);
        Assert.Equal(HttpStatusCode.OK, (await grandSecretary.PostAsJsonAsync(
            $"/api/gran-secretaria/ceremonias/{id}/revision", new { decision = "observe", notes = "Falta el comprobante del derecho de ceremonia" }, ct)).StatusCode);
        var observed = (await secretary.GetFromJsonAsync<JsonElement>(listUrl, ct)).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("id").GetGuid() == id);
        Assert.Equal("observed", observed.GetProperty("status").GetString());
        Assert.Equal("Falta el comprobante del derecho de ceremonia", observed.GetProperty("reviewNote").GetString());
        Assert.Equal(HttpStatusCode.OK, (await secretary.PostAsJsonAsync(annexUrl, Annexes("derecho_ceremonia_beneficiario"), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secretary.PostAsync($"{url}/{id}/enviar", null, ct)).StatusCode);
        verifyDb.ChangeTracker.Clear();
        Assert.Equal("under_review", (await verifyDb.CeremonyRequests.AsNoTracking().SingleAsync(x => x.Id == id, ct)).Status);
    }
}
