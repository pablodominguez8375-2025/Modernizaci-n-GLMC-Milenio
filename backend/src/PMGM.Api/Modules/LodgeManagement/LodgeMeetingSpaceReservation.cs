using System.Data;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.GrandSecretariat;
using PMGM.Api.Modules.GrandSecretariat.Entities;

namespace PMGM.Api.Modules.LodgeManagement;

/// <summary>
/// Horario de la Tenida y reserva automática del templo elegido. La reserva es directa (sin aprobación de la Gran
/// Secretaría): el Taller solo puede elegir templos activos y libres en el horario; el choque se verifica dentro de una
/// transacción serializable, igual que las reservas de la Gran Secretaría. Se libera al cancelar la Tenida.
/// </summary>
public static class LodgeMeetingSpaceReservation
{
    public const int DefaultDurationMinutes = 180;
    public const int MinDurationMinutes = 30;
    public const int MaxDurationMinutes = 720;
    public const string ReservationPurpose = "tenida";

    /// <summary>Hora de inicio «HH:mm» (Chile) y duración → período UTC. Duración por defecto: 3 horas.</summary>
    public static bool TryBuildPeriod(
        DateOnly meetingDate, string? startTime, int? durationMinutes,
        out DateTimeOffset startsAtUtc, out DateTimeOffset endsAtUtc, out string? error)
    {
        startsAtUtc = default; endsAtUtc = default; error = null;
        if (!TimeOnly.TryParseExact(startTime?.Trim(), "HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var time))
        {
            error = "La hora de inicio debe tener el formato HH:mm (hora de Chile).";
            return false;
        }

        var minutes = durationMinutes ?? DefaultDurationMinutes;
        if (minutes is < MinDurationMinutes or > MaxDurationMinutes)
        {
            error = $"La duración debe estar entre {MinDurationMinutes} y {MaxDurationMinutes} minutos.";
            return false;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");
        var local = meetingDate.ToDateTime(time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            error = "Esa hora no existe en Chile el día indicado (cambio de horario). Elija otra hora de inicio.";
            return false;
        }

        startsAtUtc = new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
        endsAtUtc = startsAtUtc.AddMinutes(minutes);
        return true;
    }

    public sealed record ReserveResult(IResult? Error, InstitutionalSpace? Space, InstitutionalSpaceReservation? Reservation);

    public static async Task<ReserveResult> ReserveAsync(
        GrandSecretariatDbContext db, HttpContext httpContext, Guid organizationId, Guid spaceId,
        DateOnly meetingDate, DateTimeOffset startsAtUtc, DateTimeOffset endsAtUtc, CancellationToken cancellationToken,
        string? organizationCity = null)
    {
        var space = await db.InstitutionalSpaces.AsNoTracking().SingleOrDefaultAsync(x => x.Id == spaceId, cancellationToken);
        if (space is null || space.Status != GrandSecretariatCodes.SpaceStatus.Active)
            return new ReserveResult(Results.NotFound(new { message = "El templo elegido no existe o no está disponible." }), null, null);
        if (!SpaceCityPolicy.IsVisibleTo(space.City, organizationCity))
            return new ReserveResult(Results.BadRequest(new { message = "El templo elegido no está en la ciudad de su Taller." }), null, null);
        if (space.SpaceType != GrandSecretariatCodes.SpaceType.Temple)
            return new ReserveResult(Results.BadRequest(new { message = "La Tenida solo puede reservar templos. Las salas de Secretaría se piden a la Gran Secretaría." }), null, null);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var conflict = await db.SpaceReservations.AnyAsync(
            x => x.SpaceId == spaceId &&
                 x.Status == GrandSecretariatCodes.ReservationStatus.Reserved &&
                 x.StartsAtUtc < endsAtUtc && x.EndsAtUtc > startsAtUtc, cancellationToken);
        if (conflict)
        {
            db.AuditEvents.Add(AuditEventFactory.Create(httpContext, "lodge.meeting.space_reservation.rejected",
                nameof(InstitutionalSpaceReservation), Guid.Empty.ToString(), organizationId, AuditResults.Rejected,
                new { spaceId, reason = "schedule_conflict" }));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ReserveResult(Results.Conflict(new { message = "Ese templo ya fue reservado en el horario elegido. Elija otro templo u otro horario." }), null, null);
        }

        var reservation = new InstitutionalSpaceReservation
        {
            SpaceId = spaceId,
            OrganizationId = organizationId,
            Purpose = ReservationPurpose,
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            Status = GrandSecretariatCodes.ReservationStatus.Reserved,
            Notes = $"Tenida del {meetingDate:dd-MM-yyyy} (reserva automática al registrar la Tenida)"
        };
        db.SpaceReservations.Add(reservation);
        db.AuditEvents.Add(AuditEventFactory.Create(httpContext, "lodge.meeting.space_reservation.created",
            nameof(InstitutionalSpaceReservation), reservation.Id.ToString(), organizationId, AuditResults.Success,
            new { spaceId, reservation.StartsAtUtc, reservation.EndsAtUtc }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ReserveResult(null, space, reservation);
    }

    /// <summary>Libera la reserva (idempotente: si ya estaba cancelada o no existe, no hace nada).</summary>
    public static async Task ReleaseAsync(
        GrandSecretariatDbContext db, HttpContext httpContext, Guid reservationId, string reason, CancellationToken cancellationToken)
    {
        var reservation = await db.SpaceReservations.SingleOrDefaultAsync(x => x.Id == reservationId, cancellationToken);
        if (reservation is null || reservation.Status == GrandSecretariatCodes.ReservationStatus.Cancelled) return;
        reservation.Status = GrandSecretariatCodes.ReservationStatus.Cancelled;
        db.AuditEvents.Add(AuditEventFactory.Create(httpContext, "lodge.meeting.space_reservation.released",
            nameof(InstitutionalSpaceReservation), reservation.Id.ToString(), reservation.OrganizationId, AuditResults.Success,
            new { reservation.SpaceId, reason }));
        await db.SaveChangesAsync(cancellationToken);
    }
}
