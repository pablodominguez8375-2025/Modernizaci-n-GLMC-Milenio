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
public sealed class CeremonyDepartmentReviewHttpTests
{
    [Fact]
    public async Task DepartmentCorrectionReturnsRequestToLodgeAndOnlyTheOwningRoleCanDecide()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new CandidatePublicationTestFactory(connection);
        using var client = factory.CreateClient();
        var organization = new Organization { Name = $"Taller CI Revisión Depto {Guid.NewGuid():N}", Type = "workshop" };
        var ceremony = new CeremonyRequest { Organization = organization, OrganizationId = organization.Id,
            CeremonyType = CeremonyCodes.Type.Affiliation, Status = CeremonyCodes.RequestStatus.UnderReview };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            db.Organizations.Add(organization);
            db.CeremonyRequests.Add(ceremony);
            await db.SaveChangesAsync(ct);
        }

        client.DefaultRequestHeaders.Add("X-Publication-Test-Organization", organization.Id.ToString());
        client.DefaultRequestHeaders.Add("X-Publication-Test-Scope", "order");
        var url = $"/api/ceremonias/solicitudes/{ceremony.Id}/validaciones/gran-tesoreria";

        client.DefaultRequestHeaders.Remove("X-Publication-Test-Role");
        client.DefaultRequestHeaders.Add("X-Publication-Test-Role", InstitutionalRoles.GranHospitalaria);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync(url, new { decision = "validate" }, ct)).StatusCode);

        client.DefaultRequestHeaders.Remove("X-Publication-Test-Role");
        client.DefaultRequestHeaders.Add("X-Publication-Test-Role", InstitutionalRoles.GranTesoreria);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url, new { decision = "request_correction" }, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url, new { decision = "aprobar" }, ct)).StatusCode);

        var correction = await client.PostAsJsonAsync(url, new { decision = "request_correction", notes = "Falta pagar la cuota de noviembre." }, ct);
        Assert.Equal(HttpStatusCode.OK, correction.StatusCode);
        var json = await correction.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        Assert.True(json.GetProperty("returnedToLodge").GetBoolean());
        Assert.Equal(CeremonyCodes.RequestStatus.Observed, json.GetProperty("requestStatus").GetString());

        await using var verify = factory.Services.CreateAsyncScope();
        var check = verify.ServiceProvider.GetRequiredService<PmgmDbContext>();
        var stored = await check.CeremonyRequests.AsNoTracking().SingleAsync(x => x.Id == ceremony.Id, ct);
        Assert.Equal(CeremonyCodes.RequestStatus.Observed, stored.Status);

        var validated = await client.PostAsJsonAsync(url, new { decision = "validate" }, ct);
        Assert.Equal(HttpStatusCode.OK, validated.StatusCode);
        var validatedJson = await validated.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        Assert.False(validatedJson.GetProperty("returnedToLodge").GetBoolean());
    }
}
