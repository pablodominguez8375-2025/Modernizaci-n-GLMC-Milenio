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
public sealed class CandidatePublicationStartCorrectionHttpTests
{
    [Fact]
    public async Task Master_and_grand_secretariat_correct_the_publication_start_with_reason_and_audit()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new CandidatePublicationTestFactory(connection);
        using var client = factory.CreateClient();
        var workshop = new Organization { Name = "Taller inicio publicación sintético " + Guid.NewGuid().ToString("N"), Type = "workshop" };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            db.Organizations.Add(workshop);
            await db.SaveChangesAsync(ct);
        }
        client.DefaultRequestHeaders.Add("X-Publication-Test-Organization", workshop.Id.ToString("D"));
        client.DefaultRequestHeaders.Add("X-Publication-Test-Role", InstitutionalRoles.TallerSecretaria);
        using var created = await client.PostAsJsonAsync("/api/insinuados/taller/solicitudes",
            new { organizationId = workshop.Id, firstNames = "Persona", lastNames = "Inicio Sintética", rutOrInstitutionalId = Guid.NewGuid().ToString("N")[..12], originKind = "internet" }, ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var requestId = (await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)).GetProperty("ceremonyRequestId").GetGuid();

        Guid publicationId;
        var originalStart = DateTimeOffset.UtcNow.AddDays(-3);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            var ceremony = await db.CeremonyRequests.SingleAsync(x => x.Id == requestId, ct);
            var publication = new CandidatePublication
            {
                CeremonyRequestId = requestId, PersonId = ceremony.CandidatePersonId!.Value, OrganizationId = workshop.Id,
                PublishedFromUtc = originalStart, RequiredDays = 15, RuleCode = CeremonyCodes.Rules.InitiationPublicationMinimumDays,
                Status = CeremonyCodes.PublicationStatus.Published
            };
            db.CandidatePublications.Add(publication);
            await db.SaveChangesAsync(ct);
            publicationId = publication.Id;
        }

        var uri = "/api/insinuados/solicitudes/" + requestId + "/publicacion/inicio";
        var target = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-20));
        const string reason = "Expediente iniciado antes de la salida a producción; consta en el registro anterior.";

        // La Secretaría del Taller no corrige el inicio de la publicación.
        using var deniedByWorkshop = await client.PutAsJsonAsync(uri, new { newStartDate = target, reason }, ct);
        Assert.Equal(HttpStatusCode.Forbidden, deniedByWorkshop.StatusCode);

        client.DefaultRequestHeaders.Remove("X-Publication-Test-Role");
        client.DefaultRequestHeaders.Add("X-Publication-Test-Role", InstitutionalRoles.PlatformSuperAdmin);
        client.DefaultRequestHeaders.Add("X-Publication-Test-Scope", "order");

        using var shortReason = await client.PutAsJsonAsync(uri, new { newStartDate = target, reason = "corta" }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, shortReason.StatusCode);
        using var future = await client.PutAsJsonAsync(uri, new { newStartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)), reason }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);

        using var changed = await client.PutAsJsonAsync(uri, new { newStartDate = target, reason }, ct);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        await using var verify = factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PmgmDbContext>();
        var stored = await verifyDb.CandidatePublications.AsNoTracking().SingleAsync(x => x.Id == publicationId, ct);
        Assert.True(stored.PublishedFromUtc < originalStart.AddDays(-15));
        var audit = await verifyDb.AuditEvents.AsNoTracking()
            .SingleAsync(x => x.EntityId == publicationId.ToString("D") && x.Action == "candidate.publication.start_corrected", ct);
        Assert.Contains("previousStartUtc", audit.MetadataJson ?? "");
        Assert.Contains("newStartUtc", audit.MetadataJson ?? "");
    }
}
