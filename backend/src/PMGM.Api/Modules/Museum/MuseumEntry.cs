namespace PMGM.Api.Modules.Museum;

/// <summary>Tipos, estados y categorías del Museo de la Orden.</summary>
public static class MuseumCodes
{
    public static class Kind
    {
        public const string News = "news";
        public const string Person = "person";
        public const string Milestone = "milestone";
        /// <summary>Galería: fotografías y documentos escaneados con su historia.</summary>
        public const string Album = "album";
        /// <summary>Historia del Museo: una sola página de texto con fotos (solo puede existir un contenido de este tipo).</summary>
        public const string MuseumHistory = "museum_history";
        /// <summary>Novedad de Comunicaciones: no pertenece al Museo (ver <see cref="PublicationArea"/>).</summary>
        public const string OrderNews = "order_news";
        /// <summary>Tipos del Museo.</summary>
        public static readonly string[] All = [News, Person, Milestone, Album, MuseumHistory];
    }

    public static class Status
    {
        public const string Draft = "draft";
        public const string Published = "published";
        public const string Unpublished = "unpublished";
    }

    /// <summary>Categorías de una persona destacada.</summary>
    /// <summary>Dónde se muestra la fotografía principal respecto del texto: arriba, a la izquierda o a la derecha.</summary>
    public static class ImagePlacement
    {
        public const string Top = "top";
        public const string Left = "left";
        public const string Right = "right";
        public static readonly string[] All = [Top, Left, Right];
    }

    public static readonly string[] PersonCategories = ["founder", "grand_master", "pioneer", "benefactor", "other"];

    public const string NotificationTemplate = "museum.entry.published";
    public const string OrderNewsNotificationTemplate = "communications.news.published";
}

/// <summary>
/// Contenido del Museo de la Orden: noticia, persona destacada (biografía), hito de la línea de tiempo, galería o la Historia del Museo.
/// Es solo lectura para los Hermanos; lo administra el perfil «Administración de Museo».
/// <see cref="MinimumDegree"/> es el grado mínimo que puede verlo (1 Aprendiz, 2 Compañero, 3 Maestro).
/// </summary>
public sealed class MuseumEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public string? Summary { get; set; }
    public string? Body { get; set; }
    public string? Sources { get; set; }
    /// <summary>Solo personas destacadas: founder, grand_master, pioneer, benefactor, other.</summary>
    public string? Category { get; set; }
    public int? BirthYear { get; set; }
    public int? DeathYear { get; set; }
    /// <summary>Hitos: año del hecho. Personas destacadas: año en que comenzó su intervención (ubica a la persona en la línea de tiempo).</summary>
    public int? EventYear { get; set; }
    /// <summary>Solo personas destacadas: año de término de la intervención (vacío si fue en un solo año o sigue vigente).</summary>
    public int? EventYearEnd { get; set; }
    /// <summary>Solo personas destacadas: en qué consistió la intervención, por ejemplo «Serenísimo Gran Maestro».</summary>
    public string? EventNote { get; set; }
    /// <summary>Solo Novedades de Comunicaciones: evento presencial. La fecha es opcional; con fecha se necesitan inicio y término, y el evento pasa a la Agenda.</summary>
    public DateTimeOffset? MeetingStartsAtUtc { get; set; }
    public DateTimeOffset? MeetingEndsAtUtc { get; set; }
    public string? MeetingPlace { get; set; }
    public int MinimumDegree { get; set; } = 1;
    /// <summary>top | left | right: ubicación de la fotografía principal al leer el contenido.</summary>
    public string ImagePlacement { get; set; } = MuseumCodes.ImagePlacement.Top;
    public string Status { get; set; } = MuseumCodes.Status.Draft;
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public DateTimeOffset? NotifiedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? CreatedBySubject { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

public sealed record MuseumEntryRequest(
    string? Kind, string? Title, string? Summary, string? Body, string? Sources,
    string? Category, int? BirthYear, int? DeathYear, int? EventYear, int? MinimumDegree, string? ImagePlacement = null,
    int? EventYearEnd = null, string? EventNote = null,
    DateTimeOffset? MeetingStartsAtUtc = null, DateTimeOffset? MeetingEndsAtUtc = null, string? MeetingPlace = null);

public static class MuseumRules
{
    public const string HistoryExists = "La Historia del Museo ya existe: edítela en lugar de crear otra.";
    public const int MinYear = 1700;
    public const int MaxYear = 2100;

    /// <returns>null si la solicitud es válida; si no, el mensaje en español para quien administra el Museo.</returns>
    public static string? Validate(MuseumEntryRequest request)
    {
        if (request.Kind is null || (request.Kind != MuseumCodes.Kind.OrderNews && !MuseumCodes.Kind.All.Contains(request.Kind))) return "Elija el tipo de contenido: noticia, persona destacada, hito, galería o historia del Museo.";
        var title = request.Title?.Trim() ?? "";
        if (title.Length is < 3 or > 200 || title.Any(char.IsControl)) return "Escriba un título de 3 a 200 caracteres.";
        if ((request.Summary?.Trim().Length ?? 0) > 500) return "El resumen admite hasta 500 caracteres.";
        if ((request.Body?.Length ?? 0) > 20000) return "El texto admite hasta 20.000 caracteres.";
        if ((request.Sources?.Length ?? 0) > 2000) return "Las fuentes admiten hasta 2.000 caracteres.";
        var degree = request.MinimumDegree ?? 1;
        if (degree is < 1 or > 3) return "El grado mínimo debe ser Aprendiz, Compañero o Maestro.";
        if (request.ImagePlacement is not null && !MuseumCodes.ImagePlacement.All.Contains(request.ImagePlacement)) return "La fotografía puede ir arriba, a la izquierda o a la derecha del texto.";

        if (ValidateMeeting(request) is { } meetingError) return meetingError;

        if (request.Kind == MuseumCodes.Kind.Person)
        {
            if (request.Category is null || !MuseumCodes.PersonCategories.Contains(request.Category)) return "Elija la categoría de la persona destacada.";
            if (!YearOk(request.BirthYear) || !YearOk(request.DeathYear)) return $"Los años deben estar entre {MinYear} y {MaxYear}.";
            if (request.BirthYear is int birth && request.DeathYear is int death && death < birth) return "El año de fallecimiento no puede ser anterior al de nacimiento.";
            if (!YearOk(request.EventYear) || !YearOk(request.EventYearEnd)) return $"Los años de la intervención deben estar entre {MinYear} y {MaxYear}.";
            if (request.EventYearEnd is not null && request.EventYear is null) return "Indique el año en que comenzó la intervención.";
            if (request.EventYear is int start && request.EventYearEnd is int end && end < start) return "El año de término de la intervención no puede ser anterior al de inicio.";
            var note = request.EventNote?.Trim() ?? "";
            if (note.Length > 200 || note.Any(char.IsControl)) return "La intervención admite hasta 200 caracteres.";
            if (note.Length > 0 && request.EventYear is null) return "Indique el año en que comenzó la intervención.";
        }
        else if (request.Kind == MuseumCodes.Kind.Milestone)
        {
            if (request.EventYear is null || !YearOk(request.EventYear)) return $"Indique el año del hito ({MinYear} a {MaxYear}).";
            if (request.Category is not null || request.BirthYear is not null || request.DeathYear is not null || request.EventYearEnd is not null || !string.IsNullOrWhiteSpace(request.EventNote)) return "Un hito solo lleva su año.";
        }
        else
        {
            if (request.Category is not null || request.BirthYear is not null || request.DeathYear is not null || request.EventYear is not null || request.EventYearEnd is not null || !string.IsNullOrWhiteSpace(request.EventNote))
                return "Una noticia o una galería no lleva categoría ni años.";
        }

        return null;
    }

    private static string? ValidateMeeting(MuseumEntryRequest request)
    {
        var place = request.MeetingPlace?.Trim() ?? "";
        if (request.MeetingStartsAtUtc is null && request.MeetingEndsAtUtc is null && place.Length == 0) return null;
        if (request.Kind != MuseumCodes.Kind.OrderNews) return "Solo una novedad de Comunicaciones lleva evento presencial.";
        if (place.Length > 0 && (place.Length is < 3 or > 200 || place.Any(char.IsControl))) return "Indique el lugar del evento en 3 a 200 caracteres.";
        if (request.MeetingStartsAtUtc is null && request.MeetingEndsAtUtc is null) return null;
        if (request.MeetingStartsAtUtc is not { } start || request.MeetingEndsAtUtc is not { } end) return "Indique la fecha, la hora de inicio y la hora de término del evento.";
        if (end <= start) return "La hora de término del evento debe ser posterior a la de inicio.";
        if (end - start > TimeSpan.FromDays(31)) return "El evento no puede durar más de 31 días.";
        return null;
    }

    private static bool YearOk(int? year) => year is null || (year >= MinYear && year <= MaxYear);

    public static void Apply(MuseumEntry entry, MuseumEntryRequest request)
    {
        entry.Title = request.Title!.Trim();
        entry.Summary = Clean(request.Summary);
        entry.Body = Clean(request.Body);
        entry.Sources = Clean(request.Sources);
        entry.Category = request.Kind == MuseumCodes.Kind.Person ? request.Category : null;
        entry.BirthYear = request.Kind == MuseumCodes.Kind.Person ? request.BirthYear : null;
        entry.DeathYear = request.Kind == MuseumCodes.Kind.Person ? request.DeathYear : null;
        var timelineKind = request.Kind is MuseumCodes.Kind.Milestone or MuseumCodes.Kind.Person;
        entry.EventYear = timelineKind ? request.EventYear : null;
        entry.EventYearEnd = request.Kind == MuseumCodes.Kind.Person ? request.EventYearEnd : null;
        entry.EventNote = request.Kind == MuseumCodes.Kind.Person ? Clean(request.EventNote) : null;
        var orderNews = request.Kind == MuseumCodes.Kind.OrderNews;
        entry.MeetingStartsAtUtc = orderNews ? request.MeetingStartsAtUtc?.ToUniversalTime() : null;
        entry.MeetingEndsAtUtc = orderNews ? request.MeetingEndsAtUtc?.ToUniversalTime() : null;
        entry.MeetingPlace = orderNews ? Clean(request.MeetingPlace) : null;
        entry.MinimumDegree = request.MinimumDegree ?? 1;
        entry.ImagePlacement = request.ImagePlacement ?? MuseumCodes.ImagePlacement.Top;
        entry.UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    private static string? Clean(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }
}

/// <summary>Fotografía o documento escaneado (PDF) de un contenido del Museo, con la historia que le pone quien administra.</summary>
public sealed class MuseumFile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid EntryId { get; init; }
    /// <summary>image | document</summary>
    public required string Kind { get; init; }
    public required string Title { get; set; }
    /// <summary>Historia o comentario de quien administra el Museo sobre esta pieza.</summary>
    public string? Story { get; set; }
    /// <summary>Crédito o fuente (autor, archivo, año).</summary>
    public string? Credit { get; set; }
    public required string ObjectKey { get; init; }
    public required string ContentType { get; init; }
    public long SizeBytes { get; init; }
    public required string Sha256 { get; init; }
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? CreatedBySubject { get; init; }
}

public sealed record MuseumFileRequest(string? Title, string? Story, string? Credit, int? SortOrder);

public static class MuseumFileRules
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const long MaxDocumentBytes = 25 * 1024 * 1024;
    public const int MaxFilesPerEntry = 40;

    /// <returns>image, document o null si el tipo no se admite.</returns>
    public static string? KindOf(string? contentType) => contentType switch
    {
        "image/png" or "image/jpeg" => "image",
        "application/pdf" => "document",
        _ => null
    };

    public static long MaxBytes(string kind) => kind == "image" ? MaxImageBytes : MaxDocumentBytes;

    public static string? Validate(MuseumFileRequest request)
    {
        var title = request.Title?.Trim() ?? "";
        if (title.Length is < 3 or > 200 || title.Any(char.IsControl)) return "Escriba un título de 3 a 200 caracteres.";
        if ((request.Story?.Length ?? 0) > 4000) return "La historia admite hasta 4.000 caracteres.";
        if ((request.Credit?.Length ?? 0) > 300) return "El crédito admite hasta 300 caracteres.";
        if (request.SortOrder is < 0 or > 1000) return "El orden debe estar entre 0 y 1000.";
        return null;
    }
}
