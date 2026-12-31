using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.LodgeManagement;
using PMGM.Api.Modules.LodgeManagement.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using Xunit;
namespace PMGM.Api.Tests.Integration;

public sealed class MemberDataExportFileNameTests
{
    [Fact]
    public void File_name_carries_the_date_and_no_personal_data() =>
        Assert.Equal("mis-datos-GLMCH-2026-12-31.json", MemberDataExportEndpoints.FileNameFor(new DateOnly(2026, 12, 31)));
}

[Collection(PostgresIntegrationCollection.Name)]
public sealed class MemberDataExportHttpTests
{
    [Fact]
    public async Task Member_downloads_only_own_data_and_the_download_is_audited()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES"); if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connection); using var client = factory.CreateClient();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var org = new Organization { Name = "Taller portabilidad sintético", Type = "workshop" };
        var own = new Member { Person = new Person { FirstNames = "Propio", LastNames = "Sintético", Email = "propio@example.invalid", Rut = "11.111.111-1" }, CurrentDegree = "3" };
        var other = new Member { Person = new Person { FirstNames = "Ajeno", LastNames = "Sintético", Email = "PRIVATE-OTHER@example.invalid" }, CurrentDegree = "3" };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>(); await db.Database.MigrateAsync(ct);
            var lodge = scope.ServiceProvider.GetRequiredService<LodgeManagementDbContext>(); await lodge.Database.MigrateAsync(ct);
            db.AddRange(org, own, other,
                new Membership { Member = own, Organization = org, Status = "active", MembershipType = "regular", StartDate = today.AddYears(-2) },
                new Membership { Member = other, Organization = org, Status = "active", MembershipType = "regular", StartDate = today.AddYears(-2) },
                new DegreeEvent { Member = own, Organization = org, Degree = "3", EventType = "exaltation", EffectiveDate = today.AddYears(-1) },
                new OfficeAssignment { Member = own, Organization = org, OfficeType = "secretary", Period = "2025", StartDate = today.AddYears(-1) },
                new OfficeAssignment { Member = other, Organization = org, OfficeType = "PRIVATE-OTHER-OFFICE", Period = "2025" });
            await db.SaveChangesAsync(ct);
            const string issuer = "urn:pmgm:unspecified-issuer", subject = "ci-http-admin";
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM core.member_identity_links WHERE \"Issuer\"={issuer} AND \"Subject\"={subject}", ct);
            var now = DateTimeOffset.UtcNow;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links ("Id","MemberId","Issuer","Subject","CreatedAtUtc","CreatedBySubject","RevokedAtUtc")
                VALUES ({Guid.NewGuid()},{own.Id},{issuer},{subject},{now},{subject},NULL)
                """, ct);
            var meeting = new LodgeMeeting { OrganizationId = org.Id, MeetingDate = today, MeetingType = "ordinary", Grade = "apprentice", Title = "Tenida propia", Status = "held" };
            lodge.AddRange(meeting, new LodgeAttendanceRecord { Meeting = meeting, MemberId = own.Id, Status = "present" },
                new LodgeAttendanceRecord { Meeting = meeting, MemberId = other.Id, Status = "present", ExcuseReason = "PRIVATE-EXCUSE" });
            await lodge.SaveChangesAsync(ct);
        }

        // El selector de miembro no existe: pedir los datos de otro Hermano devuelve igualmente solo los propios.
        var response = await client.GetAsync($"/api/member-self/data-export?memberId={other.Id}", ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.StartsWith("mis-datos-GLMCH-", response.Content.Headers.ContentDisposition.FileName!.Trim('"'));
        Assert.True(response.Headers.CacheControl!.Private); Assert.True(response.Headers.CacheControl.NoStore);
        var text = await response.Content.ReadAsStringAsync(ct);
        using var json = JsonDocument.Parse(text);
        Assert.Equal(MemberDataExportEndpoints.FormatVersion, json.RootElement.GetProperty("formato").GetString());
        Assert.Equal("Propio", json.RootElement.GetProperty("titular").GetProperty("nombres").GetString());
        Assert.Contains("Tenida propia", text); Assert.Contains("secretary", text);
        Assert.DoesNotContain("PRIVATE-OTHER", text); Assert.DoesNotContain("PRIVATE-EXCUSE", text); Assert.DoesNotContain("Ajeno", text);

        await using var check = factory.Services.CreateAsyncScope();
        var audit = await check.ServiceProvider.GetRequiredService<PmgmDbContext>().AuditEvents.AsNoTracking()
            .FirstAsync(x => x.Action == "member.data.exported" && x.EntityId == own.Id.ToString(), ct);
        Assert.DoesNotContain("11.111.111-1", audit.MetadataJson ?? "");
        Assert.DoesNotContain("propio@example.invalid", audit.MetadataJson ?? "");
    }
}
