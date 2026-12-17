using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Core.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class CeremonyReviewDecisionHttpTests
{
    [Fact]
    public async Task GranSecretariat_decisions_are_protected_audited_and_resubmission_is_lodge_only()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connection);
        var organization = new Organization { Name = $"Taller revisión CI {Guid.NewGuid():N}", Type = "workshop" };
        var requests = new[]
        {
            new CeremonyRequest { Organization = organization, OrganizationId = organization.Id, CeremonyType = CeremonyCodes.Type.WageIncrease, Status = CeremonyCodes.RequestStatus.UnderReview },
            new CeremonyRequest { Organization = organization, OrganizationId = organization.Id, CeremonyType = CeremonyCodes.Type.Exaltation, Status = CeremonyCodes.RequestStatus.UnderReview },
            new CeremonyRequest { Organization = organization, OrganizationId = organization.Id, CeremonyType = CeremonyCodes.Type.WageIncrease, Status = CeremonyCodes.RequestStatus.UnderReview },
            new CeremonyRequest { Organization = organization, OrganizationId = organization.Id, CeremonyType = CeremonyCodes.Type.WageIncrease, Status = CeremonyCodes.RequestStatus.Observed,
                ProposedDate = new DateOnly(2027, 1, 20) }
        };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            db.Organizations.Add(organization);
            db.CeremonyRequests.AddRange(requests);
            db.CeremonyValidations.AddRange(
                new CeremonyValidation
                {
                    CeremonyRequestId = requests[3].Id,
                    ValidationType = CeremonyCodes.ValidationType.LodgeAgreement,
                    Status = CeremonyCodes.ValidationStatus.Approved,
                    AsOfDate = new DateOnly(2026, 12, 16),
                    SourceReference = "ACTA-CI-REENVIO"
                },
                new CeremonyValidation
                {
                    CeremonyRequestId = requests[3].Id,
                    ValidationType = CeremonyCodes.ValidationType.LodgeDispensation,
                    Status = CeremonyCodes.ValidationStatus.Pending,
                    AsOfDate = new DateOnly(2026, 12, 16),
                    SourceReference = "DISPENSA-CI-INFORMATIVA",
                    Notes = "Asistencia; reducción pendiente de resolución institucional"
                });
            await db.SaveChangesAsync(ct);
        }

        using var forbidden = factory.CreateClient();
        forbidden.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.TallerTesoreria);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await forbidden.PostAsJsonAsync(
                $"/api/gran-secretaria/ceremonias/{requests[0].Id}/revision",
                new { decision = "observe", notes = "Sin permiso" }, ct)).StatusCode);

        using var grand = factory.CreateClient();
        grand.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranSecretaria);
        foreach (var (request, decision) in new[]
        {
            (requests[0], "observe"),
            (requests[1], "request_antecedents"),
            (requests[2], "reject")
        })
        {
            var response = await grand.PostAsJsonAsync(
                $"/api/gran-secretaria/ceremonias/{request.Id}/revision",
                new { decision, notes = $"Decisión CI: {decision}" }, ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var statuses = await db.CeremonyRequests.AsNoTracking()
                .Where(x => requests.Take(3).Select(y => y.Id).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.Status, ct);
            Assert.Equal(CeremonyCodes.RequestStatus.Observed, statuses[requests[0].Id]);
            Assert.Equal(CeremonyCodes.RequestStatus.Observed, statuses[requests[1].Id]);
            Assert.Equal(CeremonyCodes.RequestStatus.Rejected, statuses[requests[2].Id]);
            Assert.Equal(3, await db.AuditEvents.AsNoTracking().CountAsync(
                x => requests.Take(3).Select(y => y.Id.ToString()).Contains(x.EntityId) &&
                     x.Action.StartsWith("grand_secretariat.ceremony."), ct));
        }

        var history = await grand.GetFromJsonAsync<JsonElement>(
            $"/api/gran-secretaria/ceremonias/{requests[0].Id}/historial-revision", ct);
        Assert.Equal(1, history.GetProperty("total").GetInt32());

        using var lodge = factory.CreateClient();
        lodge.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.TallerSecretaria);
        lodge.DefaultRequestHeaders.Add("X-Test-Organization", organization.Id.ToString());
        var resubmit = await lodge.PostAsync(
            $"/api/ceremonias/solicitudes/{requests[3].Id}/enviar", null, ct);
        Assert.Equal(HttpStatusCode.OK, resubmit.StatusCode);

        using var wrongRole = factory.CreateClient();
        wrongRole.DefaultRequestHeaders.Add("X-Test-Role", InstitutionalRoles.GranSecretaria);
        wrongRole.DefaultRequestHeaders.Add("X-Test-Organization", organization.Id.ToString());
        Assert.Equal(HttpStatusCode.Forbidden,
            (await wrongRole.PostAsync(
                $"/api/ceremonias/solicitudes/{requests[3].Id}/enviar", null, ct)).StatusCode);
    }
}
