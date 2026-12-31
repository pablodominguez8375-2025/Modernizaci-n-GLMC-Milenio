using Microsoft.EntityFrameworkCore;
using PMGM.Api.Modules.Audit.Entities;
using PMGM.Api.Modules.DocumentManagement.Entities;

namespace PMGM.Api.Data;

public sealed class DocumentManagementDbContext(DbContextOptions<DocumentManagementDbContext> options) : DbContext(options)
{
    public DbSet<DocumentCollection> DocumentCollections => Set<DocumentCollection>();
    public DbSet<InstitutionalDocument> InstitutionalDocuments => Set<InstitutionalDocument>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<LibraryCategory> LibraryCategories => Set<LibraryCategory>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("core");

        modelBuilder.Entity<DocumentCollection>(entity =>
        {
            entity.ToTable("document_collections");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.Scope).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.Scope, x.OrganizationId, x.Status });
        });

        modelBuilder.Entity<LibraryCategory>(entity =>
        {
            entity.ToTable("library_categories");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Label).HasMaxLength(60).IsRequired();
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.Property(x => x.ParentCode).HasMaxLength(40);
            entity.Property(x => x.AudienceRoles).HasMaxLength(900);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ParentCode);
        });

        modelBuilder.Entity<InstitutionalDocument>(entity =>
        {
            entity.ToTable("institutional_documents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(500).IsRequired();
            entity.Property(x => x.DocumentType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Classification).HasMaxLength(40).IsRequired();
            entity.Property(x => x.AccessPolicy).HasMaxLength(80).IsRequired();
            entity.Property(x => x.MinimumDegreeRequired);
            entity.Property(x => x.AuthorMemberId);
            entity.Property(x => x.AuthorName).HasMaxLength(320);
            entity.Property(x => x.AuthorLodgeName).HasMaxLength(320);
            entity.Property(x => x.DocumentDate).HasColumnType("date");
            entity.Property(x => x.Topic).HasMaxLength(240);
            entity.Property(x => x.Edition).HasMaxLength(120);
            entity.Property(x => x.DeweyNumber).HasMaxLength(20);
            entity.Property(x => x.ShortDescription).HasMaxLength(1000);
            entity.Property(x => x.AbstractText).HasMaxLength(4000);
            entity.Property(x => x.OfficialDocumentType).HasMaxLength(120);
            entity.Property(x => x.PublisherProfile).HasMaxLength(20);
            entity.Property(x => x.ReviewStatus).HasMaxLength(20);
            entity.Property(x => x.ReviewReason).HasMaxLength(500);
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.HasIndex(x => x.ReviewStatus);
            entity.Property(x => x.CoverObjectKey).HasMaxLength(400);
            entity.Property(x => x.CoverContentType).HasMaxLength(40);
            entity.Property(x => x.CoverSha256).HasMaxLength(64);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Collection).WithMany().HasForeignKey(x => x.CollectionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CollectionId, x.Status });
            entity.HasIndex(x => new { x.OrganizationId, x.Status });
            entity.HasIndex(x => x.PublishedVersionId);
            entity.HasIndex(x => new { x.Status, x.MinimumDegreeRequired });
            entity.HasIndex(x => new { x.DocumentType, x.MinimumDegreeRequired });
            entity.HasIndex(x => new { x.DocumentType, x.AuthorMemberId });
        });

        modelBuilder.Entity<DocumentVersion>(entity =>
        {
            entity.ToTable("document_versions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OriginalFileName).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64);
            entity.Property(x => x.ObjectKey).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ProcessingStatus).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ScanReference).HasMaxLength(500);
            entity.Property(x => x.AuthorEffectiveDegreeAtUpload);
            entity.Property(x => x.SubmittedTitle).HasMaxLength(240);
            entity.Property(x => x.SubmittedShortDescription).HasMaxLength(300);
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Document).WithMany(x => x.Versions).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.DocumentId, x.VersionNumber }).IsUnique();
            entity.HasIndex(x => x.ObjectKey).IsUnique();
            entity.HasIndex(x => new { x.DocumentId, x.ProcessingStatus });
        });

        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.ToTable("audit_events");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(160).IsRequired();
            entity.Property(x => x.EntityType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.EntityId).HasMaxLength(160).IsRequired();
            entity.Property(x => x.ActorSubject).HasMaxLength(320);
            entity.Property(x => x.ActorDisplayName).HasMaxLength(320);
            entity.Property(x => x.Result).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(160).IsRequired();
            entity.Property(x => x.MetadataJson).HasColumnType("jsonb");
            entity.Property(x => x.OccurredAtUtc).IsRequired();
        });
    }
}
