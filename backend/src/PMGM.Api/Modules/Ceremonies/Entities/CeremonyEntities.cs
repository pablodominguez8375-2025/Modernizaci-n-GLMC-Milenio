using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Membership.Entities;

namespace PMGM.Api.Modules.Ceremonies.Entities;

public sealed class CeremonyRequest
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public required string CeremonyType { get; set; }
    public Guid? MemberId { get; set; }
    public Member? Member { get; set; }
    public Guid? CandidatePersonId { get; set; }
    // Origen confidencial del candidato; NULL = expediente histórico sin registrar.
    public string? CandidateOriginKind { get; set; }
    public Guid? CandidateRecommenderMemberId { get; set; }
    // Patrocinador/presentador FORMAL: debe ser miembro activo del Taller receptor.
    // NULL implica presentación sin acreditar (legado o borrador pendiente).
    public Guid? CandidateSponsorMemberId { get; set; }
    public string? CandidateOriginOtherDescription { get; set; }
    // Exp. nuevos requieren designación real; históricos anteriores conservan trazabilidad previa.
    public bool RequiresFormalInterviewAssignments { get; set; }
    public Person? CandidatePerson { get; set; }
    public Guid? AdmissionCaseId { get; set; }
    public DateOnly? ProposedDate { get; set; }
    public required string Status { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class CeremonyValidation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CeremonyRequestId { get; set; }
    public CeremonyRequest CeremonyRequest { get; set; } = null!;
    public required string ValidationType { get; set; }
    public required string Status { get; set; }
    public DateOnly AsOfDate { get; set; }
    public string? SourceReference { get; set; }
    public string? Notes { get; set; }
    /// <summary>Votación de la Cámara del Medio (Reglamento 3.3): Maestros presentes y votos. Nulos si no aplica.</summary>
    public int? PresentVoters { get; set; }
    public int? VotesInFavor { get; set; }
    public int? VotesAgainst { get; set; }
    public DateTimeOffset RecordedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Archivo de un anexo del Protocolo 2026 subido por la Secretaría del Taller (uno vigente por solicitud y anexo).</summary>
public sealed class CeremonyAnnexDocument
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CeremonyRequestId { get; set; }
    public required string AnnexCode { get; set; }
    public required string ObjectKey { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public required string Sha256 { get; set; }
    public string UploadedBySubject { get; set; } = string.Empty;
    public DateTimeOffset UploadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CeremonyRightPayment
{
    public Guid? TariffVersionId { get; set; }
    public decimal? RightAmount { get; set; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CeremonyRequestId { get; set; }
    public CeremonyRequest CeremonyRequest { get; set; } = null!;
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public required string PaymentMethod { get; set; }
    public DateOnly PaymentDate { get; set; }
    public required string ReceiptNumber { get; set; }
    public required string IdempotencyKey { get; set; }
    public string? Reference { get; set; }
    public required string RecordedBySubject { get; set; }
    public DateTimeOffset RecordedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class CandidatePublication
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CeremonyRequestId { get; set; }
    public CeremonyRequest CeremonyRequest { get; set; } = null!;
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public DateTimeOffset PublishedFromUtc { get; set; }
    public DateTimeOffset? PublishedUntilUtc { get; set; }
    public int RequiredDays { get; set; }
    public required string RuleCode { get; set; }
    public required string Status { get; set; }
    public string? SuspensionReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class InstitutionalRuleSetting
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Code { get; set; }
    public required string Value { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public required string Status { get; set; }
    public string? SourceReference { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class AdvancementPaperAttestation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CeremonyRequestId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public Guid WorkPaperDocumentId { get; set; }
    public Guid WorkPaperVersionId { get; set; }
    public Guid MeetingId { get; set; }
    public Guid ExtractVersionId { get; set; }
    public Guid FullMinuteVersionId { get; set; }
    public required string WorkKind { get; set; }
    public DateOnly PresentationDate { get; set; }
    public required string Status { get; set; }
    public string? CouncilApprovalReference { get; set; }
    public required string PresentedBySubject { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedBySubject { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
}

public sealed class AdvancementDispensationCase
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CeremonyRequestId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public Guid InstitutionalRuleId { get; set; }
    public Guid AdvancementRuleId { get; set; }
    public Guid SeniorityRuleId { get; set; }
    public required string Foundation { get; set; }
    public Guid MeetingId { get; set; }
    public Guid FullMinuteId { get; set; }
    public Guid BallotId { get; set; }
    public required string EligibleMasterIdsJson { get; set; }
    public required string ReductionsJson { get; set; }
    public int EligibleCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public required string Status { get; set; }
    public required string SubmittedBySubject { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ResolvedBySubject { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public string? ResolutionReference { get; set; }
    public string? ResolutionNotes { get; set; }
    /// <summary>Venerable Maestro que ratificó el acuerdo a mano alzada de la Cámara del Medio (Art. 3.4).</summary>
    public string? RatifiedBySubject { get; set; }
    public DateTimeOffset? RatifiedAtUtc { get; set; }
}
