namespace PMGM.Api.Modules.DocumentManagement.Entities;

public sealed class DocumentCollection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Scope { get; set; } = DocumentManagementCodes.Scope.Order;
    public Guid? OrganizationId { get; set; }
    public string Status { get; set; } = DocumentManagementCodes.CollectionStatus.Active;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBySubject { get; set; } = string.Empty;
}

public sealed class InstitutionalDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CollectionId { get; set; }
    public DocumentCollection Collection { get; set; } = null!;
    public Guid? OrganizationId { get; set; }
    public Guid? AuthorMemberId { get; set; }
    public ICollection<DocumentVersion> Versions { get; set; } = new List<DocumentVersion>();
    public string Title { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string Classification { get; set; } = DocumentManagementCodes.Classification.Internal;
    public string AccessPolicy { get; set; } = DocumentManagementCodes.AccessPolicy.LibraryAuthenticated;
    public int? MinimumDegreeRequired { get; set; }

    // Metadatos de catálogo. Son opcionales a nivel de entidad para conservar
    // compatibilidad con documentos históricos; el endpoint de metadatos aplica
    // reglas específicas según el tipo de publicación.
    public string? AuthorName { get; set; }
    public string? AuthorLodgeName { get; set; }
    public DateOnly? DocumentDate { get; set; }
    public string? Topic { get; set; }
    public string? Edition { get; set; }
    /// <summary>Número de clasificación Dewey (opcional), por ejemplo 297.4. Solo lo llevan los libros; la clase se deduce de su primer dígito.</summary>
    public string? DeweyNumber { get; set; }
    public string? ShortDescription { get; set; }
    public string? AbstractText { get; set; }
    public string? OfficialDocumentType { get; set; }

    /// <summary>
    /// Perfil institucional (librarian | communications) que creó la publicación
    /// editorial. La titularidad es por perfil/cargo, no por persona. Null en
    /// documentos históricos: se comportan como antes.
    /// </summary>
    public string? PublisherProfile { get; set; }

    /// <summary>
    /// #588 — revisión del Bibliotecario sobre planchas: pending_review | returned | approved.
    /// Null en documentos que no pasan por revisión (y planchas históricas ya publicadas).
    /// </summary>
    public string? ReviewStatus { get; set; }
    public Guid? ReviewVersionId { get; set; }
    public DateTimeOffset? ReviewSubmittedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewedBySubject { get; set; }

    /// <summary>
    /// Portada personalizada (imagen PNG/JPEG) elegida por el Bibliotecario o Comunicaciones. Null = sin portada:
    /// la tarjeta muestra el ícono de la categoría. El objeto vive en el almacén documental, no en la base.
    /// </summary>
    public string? CoverObjectKey { get; set; }
    public string? CoverContentType { get; set; }
    public string? CoverSha256 { get; set; }
    public DateTimeOffset? CoverUpdatedAtUtc { get; set; }

    public string Status { get; set; } = DocumentManagementCodes.DocumentStatus.Draft;
    public Guid? PublishedVersionId { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBySubject { get; set; } = string.Empty;
}

public sealed class DocumentVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public InstitutionalDocument Document { get; set; } = null!;
    public int VersionNumber { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public string ObjectKey { get; set; } = string.Empty;
    public string ProcessingStatus { get; set; } = DocumentManagementCodes.ProcessingStatus.PendingUpload;
    public string? ScanReference { get; set; }
    public int? AuthorEffectiveDegreeAtUpload { get; set; }
    public string? SubmittedTitle { get; set; }
    public string? SubmittedShortDescription { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBySubject { get; set; } = string.Empty;
}

/// <summary>
/// #588 — categorías de la Biblioteca Virtual administradas por el Bibliotecario. El código
/// (`DocumentType`) es estable; el rótulo, el orden y la vigencia son editables. Las categorías
/// base no se eliminan ni se desactivan.
/// </summary>
public sealed class LibraryCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int Position { get; set; }
    public bool Active { get; set; } = true;
    public bool IsBase { get; set; }
    /// <summary>Código de la categoría padre. Solo un nivel: una subcategoría no tiene subcategorías.</summary>
    public string? ParentCode { get; set; }
    /// <summary>Cargos (códigos de rol separados por coma) que ven esta categoría; vacío = todos.</summary>
    public string? AudienceRoles { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBySubject { get; set; }
}
