using PMGM.Api.Modules.InstitutionalCalendar;

namespace PMGM.Api.Modules.Museum;

/// <summary>
/// Enlace de las Novedades con la Agenda institucional: una novedad publicada con fecha aparece como evento de toda la Orden, para el mismo
/// grado que puede leerla. Si se retira, se elimina o se le quita la fecha, el evento queda cancelado.
/// </summary>
public static class OrderNewsCalendar
{
    public const string SourceModule = "communications";
    public const string SourceEntityType = "order-news";
    public const string EventType = "order_news_event";

    public static bool HasEvent(MuseumEntry entry)
        => entry.Kind == MuseumCodes.Kind.OrderNews && entry.Status == MuseumCodes.Status.Published &&
           entry.MeetingStartsAtUtc is not null && entry.MeetingEndsAtUtc is not null;

    public static string? Grade(MuseumEntry entry) => entry.MinimumDegree switch
    {
        <= 1 => null,
        2 => CalendarCodes.Grade.FellowCraft,
        _ => CalendarCodes.Grade.Master
    };
}
