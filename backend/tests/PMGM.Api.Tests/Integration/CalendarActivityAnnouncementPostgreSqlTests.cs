using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMGM.Api.Data;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.InstitutionalCalendar;
using PMGM.Api.Modules.InstitutionalCalendar.Entities;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.Notifications;
using Xunit;

namespace PMGM.Api.Tests.Integration;

[Collection(PostgresIntegrationCollection.Name)]
public sealed class CalendarActivityAnnouncementPostgreSqlTests
{
    [Fact]
    public async Task Announcement_reaches_only_brothers_whose_grade_and_lodge_allow_it_and_is_idempotent()
    {
        var connection = Environment.GetEnvironmentVariable("PMGM_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection)) return;
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PmgmWebApplicationFactory(connection);
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
        var calendar = scope.ServiceProvider.GetRequiredService<CalendarDbContext>();
        await db.Database.MigrateAsync(ct);
        await calendar.Database.MigrateAsync(ct);
        await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync(ct);

        var tag = Guid.NewGuid().ToString("N")[..8];
        var lodgeA = new Organization { Name = $"Taller A {tag}", Type = "lodge" };
        var lodgeB = new Organization { Name = $"Taller B {tag}", Type = "lodge" };
        db.Organizations.AddRange(lodgeA, lodgeB);
        await db.SaveChangesAsync(ct);

        var apprentice = await SeedAsync(db, lodgeA, "apprentice", linked: true, tag + "a", ct);
        var master = await SeedAsync(db, lodgeA, "master", linked: true, tag + "m", ct);
        var otherLodgeApprentice = await SeedAsync(db, lodgeB, "apprentice", linked: true, tag + "b", ct);
        var noAccount = await SeedAsync(db, lodgeA, "apprentice", linked: false, tag + "n", ct);

        var announcer = scope.ServiceProvider.GetRequiredService<ICalendarActivityAnnouncer>();
        var notifications = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();

        // Obediencia, grado Maestro: sólo el Maestro lo recibe (el Aprendiz no lo ve, la guardia lo impide).
        var order = Event(null, CalendarCodes.ScopeType.Order, CalendarCodes.Visibility.Institutional, CalendarCodes.Grade.Master);
        calendar.CalendarEvents.Add(order);
        await calendar.SaveChangesAsync(ct);
        var result = await announcer.AnnounceAsync(order, ct);
        // La base de pruebas se comparte: se verifica por destinatario, no por total.
        Assert.Equal(result.Eligible, result.Queued);
        var recipients = await RecipientsAsync(notifications, order.Id, ct);
        Assert.Contains(master, recipients);
        Assert.DoesNotContain(apprentice, recipients);
        Assert.DoesNotContain(otherLodgeApprentice, recipients);
        Assert.DoesNotContain(noAccount, recipients);

        // Repetir no duplica.
        var again = await announcer.AnnounceAsync(order, ct);
        Assert.Equal((result.Eligible, 0, result.Eligible), (again.Eligible, again.Queued, again.AlreadyNotified));
        Assert.Equal(recipients, await RecipientsAsync(notifications, order.Id, ct));

        // Obediencia, todos los grados: ambos Talleres con cuenta; el hermano sin cuenta no recibe nada.
        var general = Event(null, CalendarCodes.ScopeType.Order, CalendarCodes.Visibility.Institutional, CalendarCodes.Grade.All);
        calendar.CalendarEvents.Add(general);
        await calendar.SaveChangesAsync(ct);
        await announcer.AnnounceAsync(general, ct);
        var all = await RecipientsAsync(notifications, general.Id, ct);
        Assert.Contains(apprentice, all);
        Assert.Contains(master, all);
        Assert.Contains(otherLodgeApprentice, all);
        Assert.DoesNotContain(noAccount, all);

        // Un solo Taller: sólo los de ese Taller.
        var lodgeOnly = Event(lodgeA.Id, CalendarCodes.ScopeType.Lodge, CalendarCodes.Visibility.Lodge, CalendarCodes.Grade.Apprentice);
        calendar.CalendarEvents.Add(lodgeOnly);
        await calendar.SaveChangesAsync(ct);
        await announcer.AnnounceAsync(lodgeOnly, ct);
        var lodgeRecipients = await RecipientsAsync(notifications, lodgeOnly.Id, ct);
        Assert.Contains(apprentice, lodgeRecipients);
        Assert.DoesNotContain(otherLodgeApprentice, lodgeRecipients);

        // Borrador, cancelada o restringida: nadie recibe aviso.
        var draft = Event(null, CalendarCodes.ScopeType.Order, CalendarCodes.Visibility.Institutional, CalendarCodes.Grade.All);
        draft.Status = CalendarCodes.Status.Draft;
        Assert.Equal(0, (await announcer.AnnounceAsync(draft, ct)).Eligible);
        var restricted = Event(null, CalendarCodes.ScopeType.Order, CalendarCodes.Visibility.Restricted, CalendarCodes.Grade.All);
        Assert.Equal(0, (await announcer.AnnounceAsync(restricted, ct)).Eligible);
    }

    private static InstitutionalCalendarEvent Event(Guid? org, string scope, string visibility, string grade) => new()
    {
        Title = "Actividad de prueba", EventType = "activity", Grade = grade, OrganizationId = org,
        ScopeType = scope, Visibility = visibility, Status = CalendarCodes.Status.Confirmed,
        StartsAtUtc = DateTimeOffset.UtcNow.AddDays(5), EndsAtUtc = DateTimeOffset.UtcNow.AddDays(5).AddHours(2),
        SourceModule = "qa", SourceEntityType = "activity", SourceEntityId = Guid.NewGuid().ToString("N")
    };

    private static async Task<string> SeedAsync(PmgmDbContext db, Organization lodge, string degree, bool linked, string key, CancellationToken ct)
    {
        var person = new Person { FirstNames = "Prueba", LastNames = key };
        var member = new Member { Person = person, PersonId = person.Id, CurrentDegree = degree };
        db.Members.Add(member);
        db.Memberships.Add(new Membership { MemberId = member.Id, OrganizationId = lodge.Id, MembershipType = "regular", Status = "active", StartDate = new DateOnly(2020, 1, 1) });
        db.DegreeEvents.Add(new DegreeEvent { MemberId = member.Id, OrganizationId = lodge.Id, Degree = degree, EventType = "initiation", EffectiveDate = new DateOnly(2020, 1, 1) });
        await db.SaveChangesAsync(ct);
        var subject = $"qa-announce-{key}";
        if (linked)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO core.member_identity_links ("Id", "MemberId", "Issuer", "Subject", "CreatedAtUtc", "CreatedBySubject")
                VALUES ({Guid.NewGuid()}, {member.Id}, {"https://identity.example.invalid/qa"}, {subject}, {DateTimeOffset.UtcNow}, {"qa"})
                """, ct);
        }

        return subject;
    }

    private static async Task<List<string>> RecipientsAsync(NotificationDbContext db, Guid eventId, CancellationToken ct)
        => await db.NotificationMessages.AsNoTracking()
            .Where(x => x.RelatedResourceId == eventId.ToString() && x.TypeCode == "calendar.activity.published")
            .Select(x => x.RecipientSubject).OrderBy(x => x).ToListAsync(ct);
}
