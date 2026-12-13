using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Hospitalaria.Entities;
using PMGM.Api.Modules.LodgeManagement;
using PMGM.Api.Modules.LodgeManagement.Entities;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.Treasury.Entities;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class MemberSelfServicePostgreSqlTests
{
    private const string TestIssuer = "urn:pmgm:unspecified-issuer";
    private const string TestSubject = "ci-http-admin";

    [Fact]
    public async Task Authenticated_member_can_read_operational_history_and_update_only_own_contact_with_audit()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();

        Guid memberId;
        Guid organizationId;
        string institutionalNumber;
        // Identificador ficticio único para no chocar con el índice único de personas.
        var syntheticRut = "QA-" + Guid.NewGuid().ToString("N")[..12];
        // Match the institutional accounting period, including UTC/local month boundaries.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Santiago")).DateTime);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(cancellationToken);

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM core.member_identity_links WHERE \"Issuer\" = {TestIssuer} AND \"Subject\" = {TestSubject}",
                cancellationToken);

            var organization = new Organization
            {
                Name = $"Taller Autoservicio {Guid.NewGuid():N}"[..45],
                Number = Guid.NewGuid().ToString("N")[..8],
                Type = "workshop"
            };
            var person = new Person
            {
                FirstNames = "Hermano",
                LastNames = "Autoservicio",
                Rut = syntheticRut,
                Email = "antes@example.test",
                Phone = "+56 9 1111 1111",
                Address = "Domicilio anterior"
            };
            institutionalNumber = $"SELF-{Guid.NewGuid():N}"[..24];
            var member = new Member
            {
                Person = person,
                PersonId = person.Id,
                InstitutionalNumber = institutionalNumber
            };
            var membership = new Membership
            {
                Member = member,
                MemberId = member.Id,
                Organization = organization,
                OrganizationId = organization.Id,
                MembershipType = "regular",
                StartDate = new DateOnly(2020, 1, 10),
                Status = MembershipCodes.MembershipStatus.Active
            };
            var initiation = new DegreeEvent
            {
                Member = member,
                MemberId = member.Id,
                Organization = organization,
                OrganizationId = organization.Id,
                Degree = "1",
                EventType = MembershipCodes.DegreeEvent.Initiation,
                EffectiveDate = new DateOnly(2020, 1, 10)
            };
            var exaltation = new DegreeEvent
            {
                Member = member,
                MemberId = member.Id,
                Organization = organization,
                OrganizationId = organization.Id,
                Degree = "3",
                EventType = MembershipCodes.DegreeEvent.Exaltation,
                EffectiveDate = new DateOnly(2022, 6, 18)
            };
            var status = new InstitutionalStatusEvent
            {
                Member = member,
                MemberId = member.Id,
                Organization = organization,
                OrganizationId = organization.Id,
                EventType = MembershipCodes.InstitutionalStatus.Active,
                EffectiveDate = new DateOnly(2020, 1, 10)
            };
            var financial = new FinancialRegularitySnapshot
            {
                Organization = organization,
                OrganizationId = organization.Id,
                Member = member,
                MemberId = member.Id,
                Scope = "member",
                Status = "up_to_date",
                AsOfDate = today
            };
            var hospitalaria = new HospitalariaRegularitySnapshot
            {
                Organization = organization,
                OrganizationId = organization.Id,
                Status = "up_to_date",
                AsOfDate = today
            };

            var feePlan = new LodgeFeePlan
            {
                Organization = organization,
                OrganizationId = organization.Id,
                FeeType = "normal",
                MemberAmount = 25_000m,
                GrandTreasuryAmount = 20_000m,
                EffectiveFrom = new DateOnly(today.Year, today.Month, 1)
            };
            var charge = new LodgeMemberCharge
            {
                Organization = organization,
                OrganizationId = organization.Id,
                Member = member,
                MemberId = member.Id,
                FeePlan = feePlan,
                FeePlanId = feePlan.Id,
                PeriodYear = today.Year,
                PeriodMonth = today.Month,
                MemberAmount = 25_000m,
                GrandTreasuryAmount = 20_000m,
                Status = "partial"
            };
            var payment = new LodgeMemberPayment
            {
                Charge = charge,
                ChargeId = charge.Id,
                Amount = 10_000m,
                PaymentMethod = "transfer",
                PaymentDate = today,
                ReceiptNumber = "REC-SELF-001",
                Reference = "TRX-SELF-001",
                RecordedBySubject = "treasury-test"
            };

            var oldPeriod = today.AddMonths(-2);
            var priorCharge = new LodgeMemberCharge
            {
                Organization = organization, OrganizationId = organization.Id, Member = member, MemberId = member.Id,
                FeePlan = feePlan, FeePlanId = feePlan.Id, PeriodYear = oldPeriod.Year, PeriodMonth = oldPeriod.Month,
                MemberAmount = 25_000m, GrandTreasuryAmount = 20_000m, Status = "pending"
            };
            var futurePeriod = today.AddMonths(2);
            var futureCharge = new LodgeMemberCharge
            {
                Organization = organization, OrganizationId = organization.Id, Member = member, MemberId = member.Id,
                FeePlan = feePlan, FeePlanId = feePlan.Id, PeriodYear = futurePeriod.Year, PeriodMonth = futurePeriod.Month,
                MemberAmount = 6m, GrandTreasuryAmount = 6m, Currency = "USD", Status = "paid"
            };
            var futurePayment = new LodgeMemberPayment
            {
                Charge = futureCharge, ChargeId = futureCharge.Id, Amount = 6m, Currency = "USD", PaymentMethod = "transfer",
                PaymentDate = today, ReceiptNumber = "REC-SELF-ADV-001", Reference = "TRX-SELF-ADV-001",
                RecordedBySubject = "treasury-test"
            };

            db.AddRange(organization, person, member, membership, initiation, exaltation, status, financial, hospitalaria,
                feePlan, charge, payment, priorCharge, futureCharge, futurePayment);
            await db.SaveChangesAsync(cancellationToken);

            memberId = member.Id;
            organizationId = organization.Id;
            var linkId = Guid.NewGuid();
            var createdAt = DateTimeOffset.UtcNow;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links
                    ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject", "RevokedAtUtc")
                VALUES
                    ({linkId}, {member.Id}, {TestIssuer}, {TestSubject}, {createdAt}, {TestSubject}, NULL)
                """, cancellationToken);

            var lodgeDb = scope.ServiceProvider.GetRequiredService<LodgeManagementDbContext>();
            var attendedMeeting = new LodgeMeeting
            {
                OrganizationId = organizationId,
                MeetingDate = today.AddDays(-20),
                MeetingType = LodgeManagementCodes.MeetingType.Regular,
                Grade = LodgeManagementCodes.Grade.Master,
                Title = "Tenida de prueba asistida",
                Status = LodgeManagementCodes.MeetingStatus.Closed,
                ClosedAtUtc = DateTimeOffset.UtcNow.AddDays(-20)
            };
            var absentMeeting = new LodgeMeeting
            {
                OrganizationId = organizationId,
                MeetingDate = today.AddDays(-40),
                MeetingType = LodgeManagementCodes.MeetingType.Regular,
                Grade = LodgeManagementCodes.Grade.Master,
                Title = "Tenida de prueba inasistencia",
                Status = LodgeManagementCodes.MeetingStatus.Closed,
                ClosedAtUtc = DateTimeOffset.UtcNow.AddDays(-40)
            };
            var futureMeeting = new LodgeMeeting
            {
                OrganizationId = organizationId,
                MeetingDate = today.AddDays(15),
                MeetingType = LodgeManagementCodes.MeetingType.Solemn,
                Grade = LodgeManagementCodes.Grade.Master,
                Title = "Tenida solemne futura",
                Status = LodgeManagementCodes.MeetingStatus.Scheduled
            };
            var attended = new LodgeAttendanceRecord
            {
                Meeting = attendedMeeting,
                MeetingId = attendedMeeting.Id,
                MemberId = memberId,
                Status = LodgeManagementCodes.AttendanceStatus.Present
            };
            var absent = new LodgeAttendanceRecord
            {
                Meeting = absentMeeting,
                MeetingId = absentMeeting.Id,
                MemberId = memberId,
                Status = LodgeManagementCodes.AttendanceStatus.Absent
            };
            var instruction = new LodgeInstructionSession
            {
                OrganizationId = organizationId,
                InstructionDate = today.AddDays(-10),
                Grade = LodgeManagementCodes.Grade.Master,
                Topic = "Historia y simbolismo de prueba",
                ResponsibleOffice = LodgeManagementCodes.InstructionOffice.ImmediatePastMaster,
                Status = LodgeManagementCodes.InstructionStatus.Held,
                CreatedBySubject = TestSubject
            };
            var instructionAttendance = new LodgeInstructionAttendanceRecord
            {
                InstructionSession = instruction,
                InstructionSessionId = instruction.Id,
                MemberId = memberId,
                Status = LodgeManagementCodes.InstructionAttendanceStatus.Present,
                RecordedBySubject = TestSubject
            };

            lodgeDb.AddRange(attendedMeeting, absentMeeting, futureMeeting, attended, absent, instruction, instructionAttendance);
            await lodgeDb.SaveChangesAsync(cancellationToken);
        }

        var profileResponse = await client.GetAsync("/api/member-self/profile", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        Assert.Contains("private", profileResponse.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no-store", profileResponse.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var profileJson = await profileResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        Assert.Equal(memberId, profileJson.GetProperty("member").GetProperty("id").GetGuid());
        Assert.Equal(institutionalNumber, profileJson.GetProperty("member").GetProperty("institutionalNumber").GetString());
        Assert.Equal(syntheticRut, profileJson.GetProperty("member").GetProperty("rut").GetString());
        Assert.False(profileJson.GetProperty("contact").TryGetProperty("rut", out _));

        // La misma persona en fichas consultadas por terceros NUNCA entrega
        // el dato original de identificación, incluso a un usuario administrativo.
        foreach (var route in new[] {
            $"/api/members/{memberId}/profile",
            $"/api/members/{memberId}/history"
        })
        {
            using var thirdPartyResponse = await client.GetAsync(route, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, thirdPartyResponse.StatusCode);
            Assert.Contains("no-store", thirdPartyResponse.Headers.CacheControl?.ToString());
            var body = await thirdPartyResponse.Content.ReadFromJsonAsync<JsonElement>(
                cancellationToken: cancellationToken);
            var thirdPartyMember = body.GetProperty("member");
            Assert.False(thirdPartyMember.TryGetProperty("rut", out _));
            Assert.Equal(JsonValueKind.Null, thirdPartyMember.GetProperty("rutMasked").ValueKind);
            Assert.DoesNotContain(syntheticRut, body.GetRawText(), StringComparison.Ordinal);
        }
        Assert.Equal("antes@example.test", profileJson.GetProperty("contact").GetProperty("email").GetString());
        Assert.Equal(organizationId, profileJson.GetProperty("current").GetProperty("membership").GetProperty("organizationId").GetGuid());
        Assert.Equal(3, profileJson.GetProperty("current").GetProperty("effectiveDegree").GetInt32());
        Assert.Equal("up_to_date", profileJson.GetProperty("regularity").GetProperty("financial").GetProperty("status").GetString());

        var treasuryAccount = profileJson.GetProperty("treasuryAccount");
        Assert.Equal(JsonValueKind.Null, treasuryAccount.GetProperty("totalCharged").ValueKind);
        var books = treasuryAccount.GetProperty("currencies").EnumerateArray().ToList();
        Assert.Equal(2, books.Count);
        var clpBook = books.Single(x => x.GetProperty("currency").GetString() == "CLP");
        Assert.Equal(50_000m, clpBook.GetProperty("totalCharged").GetDecimal());
        Assert.Equal(10_000m, clpBook.GetProperty("totalPaid").GetDecimal());
        Assert.Equal(40_000m, clpBook.GetProperty("balance").GetDecimal());
        Assert.Equal(25_000m, clpBook.GetProperty("overdueBalance").GetDecimal());
        Assert.Equal(15_000m, clpBook.GetProperty("currentPeriodBalance").GetDecimal());
        var usdBook = books.Single(x => x.GetProperty("currency").GetString() == "USD");
        Assert.Equal(6m, usdBook.GetProperty("totalCharged").GetDecimal());
        Assert.Equal(6m, usdBook.GetProperty("futurePaidAmount").GetDecimal());
        var treasuryItems = treasuryAccount.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, treasuryItems.Count);
        var overdueItem = treasuryItems.Single(x => x.GetProperty("periodStatus").GetString() == "overdue");
        Assert.Equal(25_000m, overdueItem.GetProperty("balance").GetDecimal());
        var currentItem = treasuryItems.Single(x => x.GetProperty("periodStatus").GetString() == "partial");
        Assert.Equal(today.Year, currentItem.GetProperty("periodYear").GetInt32());
        Assert.Equal(today.Month, currentItem.GetProperty("periodMonth").GetInt32());
        Assert.Equal("REC-SELF-001", currentItem.GetProperty("payments").EnumerateArray().Single().GetProperty("receiptNumber").GetString());
        var advanceItem = treasuryItems.Single(x => x.GetProperty("periodStatus").GetString() == "advance_paid");
        Assert.Equal(0m, advanceItem.GetProperty("balance").GetDecimal());
        Assert.Equal("USD", advanceItem.GetProperty("currency").GetString());
        Assert.Equal("REC-SELF-ADV-001", advanceItem.GetProperty("payments").EnumerateArray().Single().GetProperty("receiptNumber").GetString());

        var activity = profileJson.GetProperty("activity");
        var attendance = activity.GetProperty("attendance");
        Assert.Equal(2, attendance.GetProperty("total").GetInt32());
        Assert.Equal(1, attendance.GetProperty("present").GetInt32());
        Assert.Equal(1, attendance.GetProperty("absent").GetInt32());
        Assert.Equal(0, attendance.GetProperty("excused").GetInt32());
        Assert.Equal(50, attendance.GetProperty("percentage").GetInt32());
        Assert.Equal(2, attendance.GetProperty("history").GetArrayLength());

        var instructionActivity = activity.GetProperty("instruction");
        Assert.Equal(1, instructionActivity.GetProperty("total").GetInt32());
        var instructionItem = instructionActivity.GetProperty("history").EnumerateArray().Single();
        Assert.Equal("Historia y simbolismo de prueba", instructionItem.GetProperty("topic").GetString());
        Assert.Equal(LodgeManagementCodes.InstructionAttendanceStatus.Present, instructionItem.GetProperty("attendanceStatus").GetString());
        Assert.Equal(LodgeManagementCodes.InstructionOffice.ImmediatePastMaster, instructionItem.GetProperty("responsibleOffice").GetString());

        var upcoming = activity.GetProperty("upcomingMeetings").EnumerateArray().ToList();
        Assert.Single(upcoming);
        Assert.Equal("Tenida solemne futura", upcoming[0].GetProperty("title").GetString());

        var updateResponse = await client.PutAsJsonAsync(
            "/api/member-self/contact",
            new
            {
                email = "nuevo@example.test",
                phone = "+56 9 2222 2222",
                address = "Domicilio actualizado",
                institutionalNumber = "NO-DEBE-CAMBIAR",
                degree = "99"
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        await using var verificationScope = factory.Services.CreateAsyncScope();
        var verificationDb = verificationScope.ServiceProvider.GetRequiredService<PmgmDbContext>();
        var stored = await verificationDb.Members
            .AsNoTracking()
            .Where(x => x.Id == memberId)
            .Select(x => new
            {
                x.InstitutionalNumber,
                x.Person.Rut,
                x.Person.Email,
                x.Person.Phone,
                x.Person.Address
            })
            .SingleAsync(cancellationToken);

        Assert.Equal(institutionalNumber, stored.InstitutionalNumber);
        Assert.Equal(syntheticRut, stored.Rut);
        Assert.Equal("nuevo@example.test", stored.Email);
        Assert.Equal("+56 9 2222 2222", stored.Phone);
        Assert.Equal("Domicilio actualizado", stored.Address);

        var latestDegree = await verificationDb.DegreeEvents
            .AsNoTracking()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.EffectiveDate)
            .Select(x => x.Degree)
            .FirstAsync(cancellationToken);
        Assert.Equal("3", latestDegree);

        var audit = await verificationDb.AuditEvents
            .AsNoTracking()
            .Where(x => x.EntityType == "member" && x.EntityId == memberId.ToString() && x.Action == "member.self.contact.updated")
            .OrderByDescending(x => x.OccurredAtUtc)
            .FirstAsync(cancellationToken);
        Assert.Equal("success", audit.Result);
        Assert.Contains("ChangedFields", audit.MetadataJson ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("nuevo@example.test", audit.MetadataJson ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("Domicilio actualizado", audit.MetadataJson ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Linked_member_without_a_recorded_degree_gets_a_specific_reason_instead_of_the_generic_unlinked_message()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM core.member_identity_links WHERE \"Issuer\" = {TestIssuer} AND \"Subject\" = {TestSubject}",
                cancellationToken);
            var person = new Person { FirstNames = "Hermano", LastNames = "SinGrado", Rut = "QA-" + Guid.NewGuid().ToString("N")[..12] };
            var member = new Member { Person = person, PersonId = person.Id, InstitutionalNumber = $"NOGR-{Guid.NewGuid():N}"[..24] };
            db.AddRange(person, member);
            await db.SaveChangesAsync(cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links
                    ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject", "RevokedAtUtc")
                VALUES
                    ({Guid.NewGuid()}, {member.Id}, {TestIssuer}, {TestSubject}, {DateTimeOffset.UtcNow}, {TestSubject}, NULL)
                """, cancellationToken);
        }

        var response = await client.GetAsync("/api/member-self/profile", cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("grado", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Member_loaded_with_only_a_current_degree_and_no_degree_event_can_read_own_profile()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM core.member_identity_links WHERE \"Issuer\" = {TestIssuer} AND \"Subject\" = {TestSubject}",
                cancellationToken);
            var person = new Person { FirstNames = "Hermano", LastNames = "Cargado", Rut = "QA-" + Guid.NewGuid().ToString("N")[..12] };
            // Como deja la Carga inicial: grado en la ficha, sin evento de grado con fecha.
            var member = new Member { Person = person, PersonId = person.Id, InstitutionalNumber = $"LOAD-{Guid.NewGuid():N}"[..24], CurrentDegree = "2" };
            db.AddRange(person, member);
            await db.SaveChangesAsync(cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links
                    ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject", "RevokedAtUtc")
                VALUES
                    ({Guid.NewGuid()}, {member.Id}, {TestIssuer}, {TestSubject}, {DateTimeOffset.UtcNow}, {TestSubject}, NULL)
                """, cancellationToken);
        }

        var response = await client.GetAsync("/api/member-self/profile", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
    [Fact]
    public async Task Loaded_member_sees_active_status_and_edits_own_birth_date_and_profession_but_not_the_institutional_number()
    {
        var connectionString = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connectionString);
        using var client = factory.CreateClient();
        var number = $"LOAD-{Guid.NewGuid():N}"[..24];

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
            await db.Database.MigrateAsync(cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM core.member_identity_links WHERE \"Issuer\" = {TestIssuer} AND \"Subject\" = {TestSubject}",
                cancellationToken);
            var organization = new Organization { Name = $"Taller Cargado {Guid.NewGuid():N}"[..40], Number = Guid.NewGuid().ToString("N")[..8], Type = "workshop" };
            var person = new Person { FirstNames = "Hermano", LastNames = "Cargado", Rut = "QA-" + Guid.NewGuid().ToString("N")[..12] };
            // Como deja la Carga inicial: grado en la ficha, membresía vigente, sin eventos de grado ni de estado.
            var member = new Member { Person = person, PersonId = person.Id, InstitutionalNumber = number, CurrentDegree = "3" };
            var membership = new Membership
            {
                Member = member, MemberId = member.Id, Organization = organization, OrganizationId = organization.Id,
                MembershipType = "regular", StartDate = new DateOnly(2026, 12, 1), Status = MembershipCodes.MembershipStatus.Active
            };
            db.AddRange(organization, person, member, membership);
            await db.SaveChangesAsync(cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links
                    ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject", "RevokedAtUtc")
                VALUES
                    ({Guid.NewGuid()}, {member.Id}, {TestIssuer}, {TestSubject}, {DateTimeOffset.UtcNow}, {TestSubject}, NULL)
                """, cancellationToken);
        }

        using (var before = JsonDocument.Parse(await client.GetStringAsync("/api/member-self/profile", cancellationToken)))
        {
            var status = before.RootElement.GetProperty("current").GetProperty("institutionalStatus");
            Assert.Equal(MembershipCodes.InstitutionalStatus.Active, status.GetProperty("eventType").GetString());
            Assert.Equal(JsonValueKind.Null, status.GetProperty("effectiveDate").ValueKind);
            Assert.Equal(JsonValueKind.Null, before.RootElement.GetProperty("contact").GetProperty("birthDate").ValueKind);
        }

        var bad = await client.PutAsJsonAsync("/api/member-self/contact", new { birthDate = "2999-01-01" }, cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var update = await client.PutAsJsonAsync("/api/member-self/contact",
            new { birthDate = "1980-05-17", profession = "Ingeniero", institutionalNumber = "NO-DEBE-CAMBIAR" }, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        using var after = JsonDocument.Parse(await client.GetStringAsync("/api/member-self/profile", cancellationToken));
        var contact = after.RootElement.GetProperty("contact");
        Assert.Equal("1980-05-17", contact.GetProperty("birthDate").GetString());
        Assert.Equal("Ingeniero", contact.GetProperty("profession").GetString());
        Assert.Equal(number, after.RootElement.GetProperty("member").GetProperty("institutionalNumber").GetString());
    }
}
