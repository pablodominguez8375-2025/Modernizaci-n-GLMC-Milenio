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
using PMGM.Api.Modules.Membership.Entities;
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
        var suffix = Guid.NewGuid().ToString("N");
        var venerableSubject = $"ci-venerable-{suffix}";
        var organization = new Organization { Name = $"Taller CI Revisión Depto {Guid.NewGuid():N}", Type = "workshop" };
        var ceremony = new CeremonyRequest { Organization = organization, OrganizationId = organization.Id,
            CeremonyType = CeremonyCodes.Type.Affiliation, Status = CeremonyCodes.RequestStatus.UnderReview };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            db.Organizations.Add(organization);
            db.CeremonyRequests.Add(ceremony);
            // El Venerable del Taller (con cuenta enlazada y correo) debe recibir el aviso de devolución.
            var person = new Person { FirstNames = "Venerable", LastNames = "Demostrativo", Email = $"venerable.{suffix}@ejemplo.invalid" };
            var member = new Member { Person = person, PersonId = person.Id };
            db.People.Add(person);
            db.Members.Add(member);
            db.OfficeAssignments.Add(new OfficeAssignment { MemberId = member.Id, OrganizationId = organization.Id,
                OfficeType = "venerable_maestro", Period = "2026-2028", StartDate = new DateOnly(2026, 1, 1) });
            await db.SaveChangesAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links
                    ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject", "RevokedAtUtc")
                VALUES
                    ({Guid.NewGuid()}, {member.Id}, {"https://ci.invalid/realms/pmgm"}, {venerableSubject}, {DateTimeOffset.UtcNow}, {venerableSubject}, NULL)
                """, ct);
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

        Assert.True(json.GetProperty("noticesCreated").GetInt32() >= 1);
        await using var verify = factory.Services.CreateAsyncScope();
        var notices = verify.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var message = await notices.NotificationMessages.AsNoTracking().Include(x => x.Deliveries)
            .SingleAsync(x => x.RecipientSubject == venerableSubject && x.TypeCode == "ceremony.department.returned", ct);
        Assert.Contains("Falta pagar la cuota de noviembre.", message.Body);
        Assert.Contains(message.Deliveries, d => d.Channel == "internal");
        Assert.Contains(message.Deliveries, d => d.Channel == "email");
        var check = verify.ServiceProvider.GetRequiredService<PmgmDbContext>();
        var stored = await check.CeremonyRequests.AsNoTracking().SingleAsync(x => x.Id == ceremony.Id, ct);
        Assert.Equal(CeremonyCodes.RequestStatus.Observed, stored.Status);

        var validated = await client.PostAsJsonAsync(url, new { decision = "validate" }, ct);
        Assert.Equal(HttpStatusCode.OK, validated.StatusCode);
        var validatedJson = await validated.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        Assert.False(validatedJson.GetProperty("returnedToLodge").GetBoolean());
    }
}
