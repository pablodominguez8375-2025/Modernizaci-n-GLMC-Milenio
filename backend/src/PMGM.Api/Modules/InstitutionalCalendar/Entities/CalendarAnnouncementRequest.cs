namespace PMGM.Api.Modules.InstitutionalCalendar.Entities;

/// <summary>
/// Solicitud de aviso de una actividad publicada (bandeja de salida). Se guarda junto con la actividad para que un fallo
/// o un reinicio no pierda el aviso: un proceso en segundo plano la reintenta con espera creciente.
/// </summary>
public sealed class CalendarAnnouncementRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public string Status { get; set; } = CalendarAnnouncementStatus.Pending;
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public static class CalendarAnnouncementStatus
{
    public const string Pending = "pending";
    public const string Completed = "completed";
    public const string Abandoned = "abandoned";
}
