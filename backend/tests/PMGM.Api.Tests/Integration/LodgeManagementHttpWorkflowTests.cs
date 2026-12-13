using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PMGM.Api.Data;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.LodgeManagement;
using PMGM.Api.Modules.LodgeManagement.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.SecretariatOperations;
using PMGM.Api.Modules.SecretariatOperations.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class LodgeManagementHttpWorkflowTests
{
    [Fact]
    public async Task Meeting_attendance_correction_and_minute_versions_preserve_history()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();

        Guid organizationId;
        Guid memberId;
        Guid visitorMemberId;
        Guid visitorOriginOrganizationId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(cancellationToken);

            var organization = new Organization
            {
                Name = $"Taller Gestión Logial CI {Guid.NewGuid():N}",
                Number = "GL-CI",
                Type = "workshop"
            };
            var person = new Person { FirstNames = "Hermana", LastNames = "Gestión Logial" };
            var member = new Member
            {
                Person = person,
                PersonId = person.Id,
                InstitutionalNumber = $"GL-{Guid.NewGuid():N}"
            };
            var membership = new Membership
            {
                Member = member,
                MemberId = member.Id,
                Organization = organization,
                OrganizationId = organization.Id,
                MembershipType = "regular",
                StartDate = new DateOnly(2026, 1, 1),
                Status = MembershipCodes.MembershipStatus.Active
            };

            var visitorOrigin = new Organization
            {
                Name = $"Taller Origen Visitante CI {Guid.NewGuid():N}",
                Number = "GL-ORIGEN-CI",
                Type = "workshop"
            };
            var visitorPerson = new Person { FirstNames = "Hermano", LastNames = "Visitante CI" };
            var visitorMember = new Member
            {
                Person = visitorPerson,
                PersonId = visitorPerson.Id,
                InstitutionalNumber = $"VIS-{Guid.NewGuid():N}"
            };
            var visitorMembership = new Membership
            {
                Member = visitorMember,
                MemberId = visitorMember.Id,
                Organization = visitorOrigin,
                OrganizationId = visitorOrigin.Id,
                MembershipType = "regular",
                StartDate = new DateOnly(2026, 1, 1),
                Status = MembershipCodes.MembershipStatus.Active
            };

            db.AddRange(organization, person, member, membership, visitorOrigin, visitorPerson, visitorMember, visitorMembership);
            await db.SaveChangesAsync(cancellationToken);
            organizationId = organization.Id;
            memberId = member.Id;
            visitorMemberId = visitorMember.Id;
            visitorOriginOrganizationId = visitorOrigin.Id;
        }

        var memberOptions = await client.GetAsync($"/api/gestion-logial/talleres/{organizationId}/miembros/opciones", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, memberOptions.StatusCode);
        var memberOptionsText = await memberOptions.Content.ReadAsStringAsync(cancellationToken);
        Assert.Contains("Hermana Gestión Logial", memberOptionsText);
        Assert.DoesNotContain("institutionalNumber", memberOptionsText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", memberOptionsText, StringComparison.OrdinalIgnoreCase);

        var visitorOptions = await client.GetAsync($"/api/gestion-logial/talleres/{organizationId}/visitantes/opciones", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, visitorOptions.StatusCode);
        var visitorOptionsJson = await visitorOptions.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        var visitorOption = visitorOptionsJson.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == visitorMemberId);
        Assert.Equal(visitorOriginOrganizationId, visitorOption.GetProperty("originOrganizationId").GetGuid());
        Assert.DoesNotContain("email", visitorOptionsJson.ToString(), StringComparison.OrdinalIgnoreCase);

        // Reproduce exactly the three initial GET requests made by the QA
        // LodgeManagementPage. One failure in Promise.all surfaces as HTTP 500
        // in the shared banner, even before clicking "Crear Tenida".
        var initialLoads = await Task.WhenAll(
            client.GetAsync($"/api/gestion-logial/talleres/{organizationId}/tenidas", cancellationToken),
            client.GetAsync($"/api/gestion-logial/talleres/{organizationId}/miembros/opciones", cancellationToken),
            client.GetAsync($"/api/gestion-logial/talleres/{organizationId}/instrucciones", cancellationToken));
        foreach (var response in initialLoads)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }
        }

        var meetingResponse = await client.PostAsJsonAsync(
            $"/api/gestion-logial/talleres/{organizationId}/tenidas",
            new
            {
                meetingDate = new DateOnly(2026, 9, 8),
                meetingType = LodgeManagementCodes.MeetingType.Regular,
                grade = LodgeManagementCodes.Grade.Master,
                ceremonyType = (string?)null,
                modality = LodgeManagementCodes.MeetingModality.InPerson,
                locationReference = "Templo CI",
                virtualAccessReference = (string?)null,
                title = "Tenida ordinaria de integración"
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, meetingResponse.StatusCode);
        var meetingJson = await meetingResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        var meetingId = meetingJson.GetProperty("id").GetGuid();

        // Read-after-write must include the created meeting exactly once.
        // This must not be mistaken for proof of glmdch deployment/UAT.
        var listedResponse = await client.GetAsync(
            $"/api/gestion-logial/talleres/{organizationId}/tenidas", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, listedResponse.StatusCode);
        var listedJson = await listedResponse.Content.ReadFromJsonAsync<JsonElement>(
            cancellationToken: cancellationToken);
        Assert.Equal(1, listedJson.GetProperty("items").EnumerateArray()
            .Count(item => item.GetProperty("id").GetGuid() == meetingId));

        var loadedInstructions = await client.GetAsync(
            $"/api/gestion-logial/talleres/{organizationId}/instrucciones", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, loadedInstructions.StatusCode);


        var prematureAttendance = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/asistencia",
            new { memberId, status = LodgeManagementCodes.AttendanceStatus.Present, excuseReason = (string?)null },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, prematureAttendance.StatusCode);

        var prematureClose = await client.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/cerrar", null, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, prematureClose.StatusCode);

        var heldResponse = await client.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/realizar", null, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, heldResponse.StatusCode);
        var heldJson = await heldResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        Assert.Equal(LodgeManagementCodes.MeetingStatus.Held, heldJson.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, heldJson.GetProperty("heldAtUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, heldJson.GetProperty("closedAtUtc").ValueKind);

        var presentResponse = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/asistencia",
            new { memberId, status = LodgeManagementCodes.AttendanceStatus.Present, excuseReason = (string?)null },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, presentResponse.StatusCode);

        var visitorResponse = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/asistencia",
            new
            {
                memberId = visitorMemberId,
                status = LodgeManagementCodes.AttendanceStatus.Present,
                excuseReason = (string?)null,
                attendanceType = LodgeManagementCodes.AttendanceType.Visitor,
                originOrganizationId = visitorOriginOrganizationId
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, visitorResponse.StatusCode);
        var visitorJson = await visitorResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        Assert.Equal("visitor", visitorJson.GetProperty("attendanceType").GetString());
        Assert.Equal(visitorOriginOrganizationId, visitorJson.GetProperty("originOrganizationId").GetGuid());

        var invalidVisitorOrigin = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/asistencia",
            new
            {
                memberId = visitorMemberId,
                status = LodgeManagementCodes.AttendanceStatus.Present,
                excuseReason = (string?)null,
                attendanceType = LodgeManagementCodes.AttendanceType.Visitor,
                originOrganizationId = organizationId
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidVisitorOrigin.StatusCode);

        var correctedResponse = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/asistencia",
            new { memberId, status = LodgeManagementCodes.AttendanceStatus.Excused, excuseReason = "Rectificación CI" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, correctedResponse.StatusCode);

        var attendanceResponse = await client.GetAsync($"/api/gestion-logial/tenidas/{meetingId}/asistencia", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, attendanceResponse.StatusCode);
        var attendanceJson = await attendanceResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        Assert.Equal(2, attendanceJson.GetProperty("total").GetInt32());
        var attendanceItem = attendanceJson.GetProperty("items")[0];
        Assert.Equal(LodgeManagementCodes.AttendanceStatus.Excused, attendanceItem.GetProperty("status").GetString());
        Assert.Equal("Rectificación CI", attendanceItem.GetProperty("excuseReason").GetString());
        var visitorAttendanceItem = attendanceJson.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("memberId").GetGuid() == visitorMemberId);
        Assert.Equal("visitor", visitorAttendanceItem.GetProperty("attendanceType").GetString());
        Assert.Equal(visitorOriginOrganizationId, visitorAttendanceItem.GetProperty("originOrganizationId").GetGuid());

        var minuteV1Response = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/actas",
            new { content = "Texto original del acta CI." },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, minuteV1Response.StatusCode);
        var minuteV1Json = await minuteV1Response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        var minuteV1Id = minuteV1Json.GetProperty("id").GetGuid();
        Assert.Equal(1, minuteV1Json.GetProperty("version").GetInt32());

        var approveV1 = await client.PostAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/actas/{minuteV1Id}/aprobar",
            null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, approveV1.StatusCode);

        var minuteV2Response = await client.PostAsJsonAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/actas",
            new { content = "Texto corregido del acta CI, conservando la versión anterior." },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, minuteV2Response.StatusCode);
        var minuteV2Json = await minuteV2Response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        var minuteV2Id = minuteV2Json.GetProperty("id").GetGuid();
        Assert.Equal(2, minuteV2Json.GetProperty("version").GetInt32());

        var approveV2 = await client.PostAsync(
            $"/api/gestion-logial/tenidas/{meetingId}/actas/{minuteV2Id}/aprobar",
            null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, approveV2.StatusCode);

        var minutesResponse = await client.GetAsync($"/api/gestion-logial/tenidas/{meetingId}/actas", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, minutesResponse.StatusCode);
        var minutesJson = await minutesResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        Assert.Equal(2, minutesJson.GetProperty("total").GetInt32());

        var closeWithoutExtract = await client.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/cerrar", null, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, closeWithoutExtract.StatusCode);

        await using (var closureScope = factory.Services.CreateAsyncScope())
        {
            var institutionalDb = closureScope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            institutionalDb.LodgeSecretariatRecords.Add(new LodgeSecretariatRecord
            {
                OrganizationId = organizationId,
                RecordType = SecretariatOperationsCodes.RecordType.LodgeMeeting,
                SourceRecordId = meetingId,
                EventDate = new DateOnly(2026, 9, 8),
                Title = "Tenida ordinaria de integración",
                ExtractDocumentVersionId = Guid.NewGuid(),
                Status = SecretariatOperationsCodes.SubmissionStatus.Draft,
                CreatedBySubject = "ci-lodge-admin"
            });
            await institutionalDb.SaveChangesAsync(cancellationToken);
        }

        var finalClose = await client.PostAsync($"/api/gestion-logial/tenidas/{meetingId}/cerrar", null, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, finalClose.StatusCode);
        var finalCloseJson = await finalClose.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        Assert.Equal(LodgeManagementCodes.MeetingStatus.Closed, finalCloseJson.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, finalCloseJson.GetProperty("closedAtUtc").ValueKind);

        await using var verificationScope = factory.Services.CreateAsyncScope();
        var lodgeDb = verificationScope.ServiceProvider.GetRequiredService<LodgeManagementDbContext>();

        var persistedAttendance = await lodgeDb.LodgeAttendanceRecords
            .AsNoTracking()
            .Where(x => x.MeetingId == meetingId && x.MemberId == memberId)
            .OrderBy(x => x.RecordedAtUtc)
            .ToListAsync(cancellationToken);
        Assert.Equal(2, persistedAttendance.Count);
        Assert.Contains(persistedAttendance, x => x.Status == LodgeManagementCodes.AttendanceStatus.Present);
        Assert.Contains(persistedAttendance, x => x.Status == LodgeManagementCodes.AttendanceStatus.Excused);

        var persistedMinutes = await lodgeDb.LodgeMinutes
            .AsNoTracking()
            .Where(x => x.MeetingId == meetingId)
            .OrderBy(x => x.Version)
            .ToListAsync(cancellationToken);
        Assert.Equal(2, persistedMinutes.Count);
        Assert.Equal("Texto original del acta CI.", persistedMinutes[0].Content);
        Assert.Equal(LodgeManagementCodes.MinuteStatus.Superseded, persistedMinutes[0].Status);
        Assert.Equal("Texto corregido del acta CI, conservando la versión anterior.", persistedMinutes[1].Content);
        Assert.Equal(LodgeManagementCodes.MinuteStatus.Approved, persistedMinutes[1].Status);

        var auditActions = await lodgeDb.AuditEvents
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .Select(x => x.Action)
            .ToListAsync(cancellationToken);
        Assert.Contains("lodge.meeting.created", auditActions);
        Assert.Contains("lodge.meeting.held", auditActions);
        Assert.Contains("lodge.meeting.closed", auditActions);
        // La asistencia del visitante también genera su propio evento de auditoría.
        Assert.Equal(3, auditActions.Count(x => x == "lodge.attendance.recorded"));
        Assert.Equal(2, auditActions.Count(x => x == "lodge.minute.version_created"));
        Assert.Equal(2, auditActions.Count(x => x == "lodge.minute.approved"));
    }

    // #752: las migraciones de votaciones deben formar parte del migrador oficial BD2.
    [Fact]
    public async Task Lodge_ballot_migrations_are_repeatable_and_get_reads_empty_and_existing_ballots()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new LodgeManagementWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();

        Guid meetingId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var institutional = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await institutional.Database.MigrateAsync(cancellationToken);

            var lodge = scope.ServiceProvider.GetRequiredService<LodgeManagementDbContext>();
            var knownMigrations = (lodge.Database.GetMigrations()).ToArray();
            Assert.Contains("20260912140000_AddAnonymousLodgeBallots", knownMigrations);
            Assert.Contains("20260912141000_AddBallotProcedureNumber", knownMigrations);

            await lodge.Database.MigrateAsync(cancellationToken);
            await lodge.Database.MigrateAsync(cancellationToken); // repeatable, no DDL duplicate
            Assert.Empty(await lodge.Database.GetPendingMigrationsAsync(cancellationToken));

            var organization = new Organization
            {
                Name = "Taller CI votaciones",
                Number = $"CI-{Guid.NewGuid():N}",
                Type = "workshop"
            };
            institutional.Organizations.Add(organization);
            await institutional.SaveChangesAsync(cancellationToken);

            var meeting = new LodgeMeeting
            {
                OrganizationId = organization.Id,
                MeetingDate = new DateOnly(2026, 10, 26),
                MeetingType = LodgeManagementCodes.MeetingType.Regular,
                Grade = LodgeManagementCodes.Grade.Master,
                Status = LodgeManagementCodes.MeetingStatus.Scheduled
            };
            lodge.LodgeMeetings.Add(meeting);
            await lodge.SaveChangesAsync(cancellationToken);
            meetingId = meeting.Id;
        }

        var path = $"/api/gestion-logial/tenidas/{meetingId}/votaciones";
        using (var empty = await client.GetAsync(path, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            Assert.Contains("no-store", empty.Headers.CacheControl?.ToString() ?? "", StringComparison.OrdinalIgnoreCase);
            var json = await empty.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
            Assert.Equal(0, json.GetProperty("total").GetInt32());
            Assert.Empty(json.GetProperty("items").EnumerateArray());
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var lodge = scope.ServiceProvider.GetRequiredService<LodgeManagementDbContext>();
            lodge.LodgeAnonymousBallots.Add(new LodgeAnonymousBallot
            {
                MeetingId = meetingId,
                Version = 1,
                BallotType = LodgeManagementCodes.BallotType.WhiteBlack,
                ProcedureNumber = 1,
                Subject = "Votación sintética CI",
                AttendeeCount = 3,
                EligibleCount = 3,
                PositiveCount = 2,
                NegativeCount = 1,
                Status = LodgeManagementCodes.BallotStatus.Closed,
                RecordedBySubject = "ci-votaciones"
            });
            await lodge.SaveChangesAsync(cancellationToken);
        }

        using (var persisted = await client.GetAsync(path, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, persisted.StatusCode);
            var json = await persisted.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
            Assert.Equal(1, json.GetProperty("total").GetInt32());
            var entry = Assert.Single(json.GetProperty("items").EnumerateArray());
            Assert.Equal("Votación sintética CI", entry.GetProperty("subject").GetString());
            Assert.Equal(1, entry.GetProperty("procedureNumber").GetInt32());
            Assert.Equal(2, entry.GetProperty("positiveCount").GetInt32());
        }

        using var unauthorized = new HttpRequestMessage(HttpMethod.Get, path);
        unauthorized.Headers.Add("X-Test-Role", InstitutionalRoles.TallerTesoreria);
        using var denied = await client.SendAsync(unauthorized, cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }
}

internal sealed class LodgeManagementWebApplicationFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<PmgmDbContext>();
            services.RemoveAll<DbContextOptions<PmgmDbContext>>();
            services.RemoveAll<LodgeManagementDbContext>();
            services.RemoveAll<DbContextOptions<LodgeManagementDbContext>>();
            services.AddDbContext<PmgmDbContext>(options => options.UseNpgsql(connectionString));
            services.AddDbContext<LodgeManagementDbContext>(options => options.UseNpgsql(connectionString));

            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = LodgeManagementTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = LodgeManagementTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = LodgeManagementTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, LodgeManagementTestAuthenticationHandler>(
                    LodgeManagementTestAuthenticationHandler.SchemeName,
                    _ => { });
        });
    }
}

internal sealed class LodgeManagementTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PMGM-Lodge-CI-Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // #694: a validated-JWT-shaped Master principal (issuer + mapped subject only, no raw "sub"), opt-in per request.
        var master = Request.Headers["X-Test-Master-Subject"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(master))
        {
            var masterIdentity = new ClaimsIdentity(new[]
            {
                new Claim("iss", Request.Headers["X-Test-Master-Issuer"].FirstOrDefault() ?? string.Empty),
                new Claim(ClaimTypes.NameIdentifier, master),
                new Claim("preferred_username", "admin"),
                new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
                new Claim(InstitutionalClaims.Scope, "order")
            }, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(masterIdentity), SchemeName)));
        }
        var claims = new[]
        {
            new Claim("sub", "ci-lodge-admin"),
            new Claim(ClaimTypes.NameIdentifier, "ci-lodge-admin"),
            new Claim(ClaimTypes.Name, "CI Lodge Admin"),
            new Claim(InstitutionalClaims.Scope, "order")
        }.ToList();
        var requestedRole = Request.Headers["X-Test-Role"].FirstOrDefault();
        claims.Add(new Claim(InstitutionalClaims.Role, string.IsNullOrWhiteSpace(requestedRole) ? InstitutionalRoles.GranLogiaAdmin : requestedRole));
        if (Guid.TryParse(Request.Headers["X-Test-Organization"].FirstOrDefault(), out var organizationId))
        {
            claims.Add(new Claim(InstitutionalClaims.Organization, organizationId.ToString()));
            claims.Add(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSegundoVigilante));
        }
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
