using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

/// <summary>De punta a punta: cuenta vinculada a un Hermano + cargo cargado en office_assignments → rol de Taller y capacidades del menú.</summary>
[Collection(PostgresIntegrationCollection.Name)]
public sealed class OfficeRoleConferralPostgreSqlTests
{
    [Fact]
    public async Task Loaded_current_office_confers_lodge_role_and_menu_but_expired_and_sensitive_offices_do_not()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connectionString);
        var subject = "office-" + Guid.NewGuid().ToString("N");
        var otherSubject = "office-" + Guid.NewGuid().ToString("N");
        var orderSubject = "office-" + Guid.NewGuid().ToString("N");
        var abuseSubject = "office-" + Guid.NewGuid().ToString("N");
        Guid organizationId;
        Guid grandLodgeId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(ct);
            var organization = new Organization { Name = $"Taller Cargo {Guid.NewGuid():N}"[..40], Number = Guid.NewGuid().ToString("N")[..8], Type = "workshop" };
            Member NewMember(string tag)
            {
                var person = new Person { FirstNames = "Hermano", LastNames = tag, Rut = "QA-" + Guid.NewGuid().ToString("N")[..12] };
                return new Member { Person = person, PersonId = person.Id, InstitutionalNumber = $"OFF-{Guid.NewGuid():N}"[..24] };
            }
            var grandLodge = new Organization { Name = $"Gran Logia Cargo {Guid.NewGuid():N}"[..40], Number = Guid.NewGuid().ToString("N")[..8], Type = "grand_lodge" };
            var orator = NewMember("GranOrador");
            var abuser = NewMember("Abuso");
            var master = NewMember("Venerable");
            var treasurer = NewMember("Tesorero");
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            db.AddRange(grandLodge, orator.Person, orator, abuser.Person, abuser,
                new OfficeAssignment { Member = orator, MemberId = orator.Id, Organization = grandLodge, OrganizationId = grandLodge.Id, OfficeType = "grand_orator", Period = "2026" },
                // Abuso: «Gran Maestro» registrado en un TALLER no debe conceder permisos de la Orden.
                new OfficeAssignment { Member = abuser, MemberId = abuser.Id, Organization = organization, OrganizationId = organization.Id, OfficeType = "grand_master", Period = "2026" });
            db.AddRange(organization, master.Person, master, treasurer.Person, treasurer,
                new OfficeAssignment { Member = master, MemberId = master.Id, Organization = organization, OrganizationId = organization.Id, OfficeType = "worshipful_master", Period = "2026" },
                new OfficeAssignment { Member = master, MemberId = master.Id, Organization = organization, OrganizationId = organization.Id, OfficeType = "first_warden", Period = "2020", StartDate = new DateOnly(2020, 1, 1), EndDate = today.AddYears(-3) },
                new OfficeAssignment { Member = treasurer, MemberId = treasurer.Id, Organization = organization, OrganizationId = organization.Id, OfficeType = "treasurer", Period = "2026" });
            await db.SaveChangesAsync(ct);
            organizationId = organization.Id;
            grandLodgeId = grandLodge.Id;
            var now = DateTimeOffset.UtcNow;
            foreach (var (m, s) in new[] { (master.Id, subject), (treasurer.Id, otherSubject), (orator.Id, orderSubject), (abuser.Id, abuseSubject) })
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO core.member_identity_links ("Id","MemberId","Issuer","Subject","CreatedAtUtc","CreatedBySubject","RevokedAtUtc")
                    VALUES ({Guid.NewGuid()}, {m}, {"urn:pmgm:unspecified-issuer"}, {s}, {now}, {s}, NULL)
                    """, ct);
        }

        async Task<(ClaimsPrincipal User, IInstitutionalAccessService Access)> RunAsync(string sub)
        {
            var scope = factory.Services.CreateAsyncScope();
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", sub) }, "Test"));
            var http = new DefaultHttpContext { User = user, RequestServices = scope.ServiceProvider };
            await OfficeRoleConferral.ApplyAsync(http);
            return (http.User, scope.ServiceProvider.GetRequiredService<IInstitutionalAccessService>());
        }

        var (venerable, access) = await RunAsync(subject);
        Assert.True(venerable.HasClaim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable));
        Assert.True(venerable.HasClaim(InstitutionalClaims.Organization, organizationId.ToString()));
        Assert.False(venerable.HasClaim(InstitutionalClaims.Role, InstitutionalRoles.TallerPrimerVigilante)); // cargo vencido
        Assert.True(access.CanViewLodgeManagement(venerable));
        Assert.True(access.CanReadLodgeOperations(venerable, organizationId));
        Assert.False(access.CanManageOrganization(venerable, organizationId)); // las escrituras siguen en Secretaría/administración

        var (tesorero, _) = await RunAsync(otherSubject);
        Assert.True(tesorero.HasClaim(InstitutionalClaims.Role, InstitutionalRoles.TallerTesoreria)); // Tesorería de Taller confiere su rol al registrarse como cargo (Sponsor 15-12-2026)
        var (granOrador, orderAccess) = await RunAsync(orderSubject);
        // La base de pruebas se comparte con InstitutionalBootstrapPostgreSqlTests, que exige a lo más una
        // Gran Logia: se retira la que creó esta prueba apenas se obtuvieron los permisos (salen del token).
        await using (var cleanup = factory.Services.CreateAsyncScope())
        {
            var cdb = cleanup.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await cdb.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM core.office_assignments WHERE \"OrganizationId\" = {grandLodgeId}", ct);
            await cdb.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM core.organizations WHERE \"Id\" = {grandLodgeId}", ct);
        }
        Assert.True(granOrador.HasClaim(InstitutionalClaims.Role, InstitutionalRoles.GranOrador));
        Assert.True(orderAccess.HasOrderScope(granOrador));
        Assert.True(orderAccess.CanViewLodgeManagement(granOrador));
        Assert.True(orderAccess.CanReadLodgeOperations(granOrador, organizationId));   // consulta en cualquier Taller
        Assert.False(orderAccess.CanManageOrganization(granOrador, organizationId));   // sin escritura
        Assert.False(orderAccess.CanManageDocuments(granOrador, null));

        var (abusador, abuseAccess) = await RunAsync(abuseSubject);
        Assert.False(abusador.HasClaim(InstitutionalClaims.Role, InstitutionalRoles.GranMaestria));
        Assert.False(abuseAccess.HasOrderScope(abusador));

        var (sinVinculo, _) = await RunAsync("sin-vinculo-" + Guid.NewGuid().ToString("N"));
        Assert.Empty(sinVinculo.FindAll(InstitutionalClaims.Role));
    }
}
