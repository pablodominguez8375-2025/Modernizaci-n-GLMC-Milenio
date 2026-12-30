namespace PMGM.Api.Modules.PhysicalLibrary;

/// <summary>Códigos de la Biblioteca física (#1323): condición, origen y motivo de baja de cada ejemplar.</summary>
public static class PhysicalLibraryCodes
{
    public static readonly string[] Conditions = ["good", "regular", "deteriorated"];
    /// <summary>initial: libro que ya existía al comenzar el registro (sin fecha de ingreso; no se inventa).</summary>
    public static readonly string[] Origins = ["purchase", "donation", "transfer", "initial"];
    public static readonly string[] WithdrawalKinds = ["damage", "loss", "transfer", "obsolete"];
    public const string Initial = "initial";
    public const string Active = "active";
    public const string Withdrawn = "withdrawn";

    /// <summary>Número fijo visible y contenido exacto del código de barras Code 128 de la etiqueta.</summary>
    public static string Label(int number) => $"LIB-{number:D6}";
}

/// <summary>Ubicación: una biblioteca física de la Orden (por ejemplo, Valparaíso).</summary>
public sealed class PhysicalLibraryPlace
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    /// <summary>Nombre en minúsculas: impide dos ubicaciones iguales aun con altas simultáneas.</summary>
    public required string NameKey { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

/// <summary>Obra (título). El grado mínimo decide qué Hermanos la ven: 1 Aprendiz, 2 Compañero, 3 Maestro.</summary>
public sealed class PhysicalBook
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Author { get; set; }
    /// <summary>Título y autor en minúsculas: una obra existe una sola vez aunque tenga varios ejemplares.</summary>
    public required string WorkKey { get; set; }
    public string? Description { get; set; }
    public string? Isbn { get; set; }
    /// <summary>Número de clasificación Dewey (opcional), por ejemplo 297.4. La clase principal se deduce de su primer dígito.</summary>
    public string? DeweyNumber { get; set; }
    public string? Publisher { get; set; }
    public int? PublicationYear { get; set; }
    public int MinimumDegree { get; set; } = 1;
    /// <summary>Portada opcional (PNG o JPG de hasta 1 MB). Sin portada el listado muestra el icono del libro.</summary>
    public string? CoverObjectKey { get; set; }
    public string? CoverContentType { get; set; }
    public string? CoverSha256 { get; set; }
    public string? CoverAlt { get; set; }
    public int CoverVersion { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

/// <summary>Ejemplar físico, con número fijo, ubicación y estante. La baja es lógica: nunca se borra.</summary>
public sealed class PhysicalBookCopy
{
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Lo asigna la base de datos (secuencia); no se reutiliza.</summary>
    public int Number { get; init; }
    public Guid BookId { get; init; }
    public PhysicalBook Book { get; init; } = null!;
    public Guid PlaceId { get; set; }
    public PhysicalLibraryPlace Place { get; set; } = null!;
    public string? Shelf { get; set; }
    public required string Condition { get; set; }
    public required string Origin { get; init; }
    public DateOnly? AcquiredOn { get; init; }
    /// <summary>Donante, proveedor, factura o acta. Solo lo ve el Bibliotecario.</summary>
    public string? OriginReference { get; init; }
    public string Status { get; set; } = PhysicalLibraryCodes.Active;
    public DateOnly? WithdrawnOn { get; set; }
    public string? WithdrawalKind { get; set; }
    public string? WithdrawalNote { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? CreatedBySubject { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

public sealed record BookFields(string? Title, string? Author, int? MinimumDegree, string? Description = null, string? Isbn = null, string? Publisher = null, int? PublicationYear = null, string? DeweyNumber = null);

public sealed record NewBookRequest(
    string? Title, string? Author, int? MinimumDegree, Guid? PlaceId, string? Shelf, string? Condition, string? Origin,
    DateOnly? AcquiredOn, string? OriginReference, int? Quantity, string? Description, string? Isbn, string? Publisher, int? PublicationYear, string? DeweyNumber = null)
{
    public BookFields Fields => new(Title, Author, MinimumDegree, Description, Isbn, Publisher, PublicationYear, DeweyNumber);
}

public sealed record UpdateCopyRequest(Guid? PlaceId, string? Shelf, string? Condition);
public sealed record WithdrawCopyRequest(string? Kind, DateOnly? On, string? Note);
public sealed record PlaceRequest(string? Name, bool? Active);

/// <summary>Fila de la carga por planilla. Los textos llegan como los escribió el Bibliotecario.</summary>
public sealed record ImportRow(string? Title, string? Author, string? Degree, string? Place, string? Shelf, string? Quantity, string? Origin, string? AcquiredOn);
public sealed record ImportRequest(ImportRow[]? Rows, bool Apply);

public static class PhysicalLibraryRules
{
    public const int MaxQuantity = 50;
    public const int MaxImportRows = 1000;

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    public static string Key(string value) => Clean(value)!.ToLowerInvariant();
    public static string WorkKey(string title, string author) => Key(title) + "|" + Key(author);

    /// <returns>null si es válida; si no, el mensaje en español para el Bibliotecario.</returns>
    public static string? ValidateBook(BookFields r)
    {
        if (Clean(r.Title) is not { Length: >= 2 and <= 200 }) return "Escriba el título (2 a 200 caracteres).";
        if (Clean(r.Author) is not { Length: >= 2 and <= 200 }) return "Escriba el autor (2 a 200 caracteres). Si no se conoce, escriba «Sin autor».";
        if (r.MinimumDegree is not (>= 1 and <= 3)) return "Elija el grado que puede verlo: Aprendiz, Compañero o Maestro.";
        if ((r.Description?.Length ?? 0) > 1000) return "La descripción admite hasta 1.000 caracteres.";
        if ((r.Isbn?.Length ?? 0) > 20) return "El ISBN admite hasta 20 caracteres.";
        if ((r.Publisher?.Length ?? 0) > 200) return "La editorial admite hasta 200 caracteres.";
        if (r.PublicationYear is < 1400 or > 2100) return "El año de publicación no es válido.";
        if (DeweyClassification.Validate(r.DeweyNumber) is { } dewey) return dewey;
        return null;
    }

    public static string? ValidateCopy(string? shelf, string? condition)
    {
        if ((shelf?.Trim().Length ?? 0) > 60) return "El estante admite hasta 60 caracteres.";
        if (condition is null || !PhysicalLibraryCodes.Conditions.Contains(condition)) return "Elija el estado del libro: bueno, regular o deteriorado.";
        return null;
    }

    public static string? ValidateAcquisition(string? origin, DateOnly? on, string? reference, int quantity, DateOnly today)
    {
        if (origin is null || !PhysicalLibraryCodes.Origins.Contains(origin)) return "Elija el origen: compra, donación, transferencia o ya existía.";
        if (origin == PhysicalLibraryCodes.Initial && on is not null) return "Un libro que ya existía se registra sin fecha de ingreso.";
        if (origin != PhysicalLibraryCodes.Initial && (on is null || on > today || on < new DateOnly(1900, 1, 1))) return "Indique la fecha de ingreso (no futura).";
        if ((reference?.Length ?? 0) > 300) return "El respaldo admite hasta 300 caracteres.";
        if (quantity is < 1 or > MaxQuantity) return $"La cantidad debe estar entre 1 y {MaxQuantity}.";
        return null;
    }

    public static string? ValidateWithdrawal(WithdrawCopyRequest r, DateOnly? acquiredOn, DateOnly today)
    {
        if (r.Kind is null || !PhysicalLibraryCodes.WithdrawalKinds.Contains(r.Kind)) return "Elija el motivo de la baja: dañado, perdido, entregado a otra institución o en desuso.";
        if (r.On is not { } on || on > today || on < new DateOnly(1900, 1, 1)) return "Indique la fecha de la baja (no futura).";
        if (acquiredOn is { } acquired && on < acquired) return "La baja no puede ser anterior al ingreso del libro.";
        if (Clean(r.Note) is not { Length: >= 3 and <= 300 }) return "Explique la baja (3 a 300 caracteres).";
        return null;
    }

    public static int? ParseDegree(string? value) => Fold(value) switch
    {
        "aprendiz" or "1" or "todos" => 1,
        "companero" or "2" => 2,
        "maestro" or "3" => 3,
        _ => null
    };

    public static string? ParseOrigin(string? value) => Fold(value) switch
    {
        "" or "ya existia" or "existente" => PhysicalLibraryCodes.Initial,
        "compra" => "purchase",
        "donacion" => "donation",
        "transferencia" => "transfer",
        _ => null
    };

    /// <summary>Fecha chilena (dd-mm-aaaa o dd/mm/aaaa) o aaaa-mm-dd.</summary>
    public static bool TryParseDate(string? value, out DateOnly? date)
    {
        date = null;
        if (Clean(value) is not { } text) return true;
        if (!DateOnly.TryParseExact(text, ["d-M-yyyy", "d/M/yyyy", "yyyy-MM-dd"], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed)) return false;
        date = parsed;
        return true;
    }

    private static string Fold(string? value)
    {
        var text = (Clean(value) ?? "").ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        return new string(text.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
    }
}
