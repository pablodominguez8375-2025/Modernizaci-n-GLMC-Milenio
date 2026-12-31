using Microsoft.EntityFrameworkCore;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.CandidateIntake.Entities;
using PMGM.Api.Modules.Audit.Entities;
using PMGM.Api.Modules.FormConfiguration;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Core.Entities;
using PMGM.Api.Modules.Hospitalaria.Entities;
using PMGM.Api.Modules.Membership.Entities;
using PMGM.Api.Modules.Privacy.Entities;
using PMGM.Api.Modules.SecretariatOperations.Entities;
using PMGM.Api.Modules.Treasury.Entities;

namespace PMGM.Api.Data;

public sealed class PmgmDbContext(DbContextOptions<PmgmDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<PMGM.Api.Modules.SystemConfiguration.WorkshopStatusTransition> WorkshopStatusTransitions => Set<PMGM.Api.Modules.SystemConfiguration.WorkshopStatusTransition>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberPhoto> MemberPhotos => Set<MemberPhoto>();
    public DbSet<SupportViewSession> SupportViewSessions => Set<SupportViewSession>();
    public DbSet<SupportCorrectionGrant> SupportCorrectionGrants => Set<SupportCorrectionGrant>();
    public DbSet<SupportCorrection> SupportCorrections => Set<SupportCorrection>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<MemberTransfer> MemberTransfers => Set<MemberTransfer>();
    public DbSet<MemberWithdrawalRequest> MemberWithdrawalRequests => Set<MemberWithdrawalRequest>();
    public DbSet<MemberWithdrawalDocument> MemberWithdrawalDocuments => Set<MemberWithdrawalDocument>();
    public DbSet<MemberRegistrationRequest> MemberRegistrationRequests => Set<MemberRegistrationRequest>();
    public DbSet<PMGM.Api.Modules.LodgeInventory.Entities.LodgeInventoryItem> LodgeInventoryItems => Set<PMGM.Api.Modules.LodgeInventory.Entities.LodgeInventoryItem>();
    public DbSet<LodgeSummaryAccessGrant> LodgeSummaryAccessGrants => Set<LodgeSummaryAccessGrant>();
    public DbSet<InstitutionalStatusEvent> InstitutionalStatusEvents => Set<InstitutionalStatusEvent>();
    public DbSet<DegreeEvent> DegreeEvents => Set<DegreeEvent>();
    public DbSet<OfficeAssignment> OfficeAssignments => Set<OfficeAssignment>();
    public DbSet<HistoricalMemberIntake> HistoricalMemberIntakes => Set<HistoricalMemberIntake>();
    public DbSet<HistoricalMemberIntakeOffice> HistoricalMemberIntakeOffices => Set<HistoricalMemberIntakeOffice>();
    public DbSet<MemberHistoryProposal> MemberHistoryProposals => Set<MemberHistoryProposal>();
    public DbSet<MemberHistoryProposalItem> MemberHistoryProposalItems => Set<MemberHistoryProposalItem>();
    public DbSet<LodgeAdministrativeMeeting> LodgeAdministrativeMeetings => Set<LodgeAdministrativeMeeting>();
    public DbSet<LodgeSecretariatRecord> LodgeSecretariatRecords => Set<LodgeSecretariatRecord>();
    public DbSet<LodgeCorrespondence> LodgeCorrespondence => Set<LodgeCorrespondence>();
    public DbSet<LodgeSecretariatTask> LodgeSecretariatTasks => Set<LodgeSecretariatTask>();
    public DbSet<LodgeAgendaItem> LodgeAgendaItems => Set<LodgeAgendaItem>();
    public DbSet<FinancialRegularitySnapshot> FinancialRegularitySnapshots => Set<FinancialRegularitySnapshot>();
    public DbSet<TreasuryMonthlyStatement> TreasuryMonthlyStatements => Set<TreasuryMonthlyStatement>();
    public DbSet<TreasuryMonthlyStatementLine> TreasuryMonthlyStatementLines => Set<TreasuryMonthlyStatementLine>();
    public DbSet<TreasuryPayment> TreasuryPayments => Set<TreasuryPayment>();
    public DbSet<TreasuryAdjustment> TreasuryAdjustments => Set<TreasuryAdjustment>();
    public DbSet<LodgeFeePlan> LodgeFeePlans => Set<LodgeFeePlan>();
    public DbSet<GrandTreasuryTariffVersion> GrandTreasuryTariffVersions => Set<GrandTreasuryTariffVersion>();
    public DbSet<LodgeMemberCharge> LodgeMemberCharges => Set<LodgeMemberCharge>();
    public DbSet<LodgeMemberPayment> LodgeMemberPayments => Set<LodgeMemberPayment>();
    public DbSet<LodgeReceiptAdjustment> LodgeReceiptAdjustments => Set<LodgeReceiptAdjustment>();
    public DbSet<LodgeMemberReceipt> LodgeMemberReceipts => Set<LodgeMemberReceipt>();
    public DbSet<LodgeMemberPaymentAllocation> LodgeMemberPaymentAllocations => Set<LodgeMemberPaymentAllocation>();
    public DbSet<LodgeHospitalariaMovement> LodgeHospitalariaMovements => Set<LodgeHospitalariaMovement>();
    public DbSet<LodgeTreasuryExpense> LodgeTreasuryExpenses => Set<LodgeTreasuryExpense>();
    public DbSet<LodgeTreasuryIncome> LodgeTreasuryIncomes => Set<LodgeTreasuryIncome>();
    public DbSet<LodgeTreasuryConfiguration> LodgeTreasuryConfigurations => Set<LodgeTreasuryConfiguration>();
    public DbSet<LodgeTreasuryYearClosure> LodgeTreasuryYearClosures => Set<LodgeTreasuryYearClosure>();
    public DbSet<LodgeUnrecoveredDue> LodgeUnrecoveredDues => Set<LodgeUnrecoveredDue>();
    public DbSet<LodgeTreasuryReconciliation> LodgeTreasuryReconciliations => Set<LodgeTreasuryReconciliation>();
    public DbSet<HospitalariaRegularitySnapshot> HospitalariaRegularitySnapshots => Set<HospitalariaRegularitySnapshot>();
    public DbSet<HospitalariaMonthlySubmission> HospitalariaMonthlySubmissions => Set<HospitalariaMonthlySubmission>();
    public DbSet<HospitalariaReplenishmentRate> HospitalariaReplenishmentRates => Set<HospitalariaReplenishmentRate>();
    public DbSet<DeathReplenishmentCase> DeathReplenishmentCases => Set<DeathReplenishmentCase>();
    public DbSet<DeathReplenishmentObligation> DeathReplenishmentObligations => Set<DeathReplenishmentObligation>();
    public DbSet<DeathReplenishmentPayment> DeathReplenishmentPayments => Set<DeathReplenishmentPayment>();
    public DbSet<DeathReplenishmentTransfer> DeathReplenishmentTransfers => Set<DeathReplenishmentTransfer>();
    public DbSet<CeremonyRequest> CeremonyRequests => Set<CeremonyRequest>();
    public DbSet<CandidateOriginCorrection> CandidateOriginCorrections => Set<CandidateOriginCorrection>();
    public DbSet<CandidateInterviewAssignment> CandidateInterviewAssignments => Set<CandidateInterviewAssignment>();
    public DbSet<AdvancementPaperAttestation> AdvancementPaperAttestations => Set<AdvancementPaperAttestation>();
    public DbSet<AdvancementDispensationCase> AdvancementDispensationCases => Set<AdvancementDispensationCase>();
    public DbSet<CeremonyValidation> CeremonyValidations => Set<CeremonyValidation>();
    public DbSet<CeremonyRightPayment> CeremonyRightPayments => Set<CeremonyRightPayment>();
    public DbSet<CeremonyAnnexDocument> CeremonyAnnexDocuments => Set<CeremonyAnnexDocument>();
    public DbSet<CandidatePublication> CandidatePublications => Set<CandidatePublication>();
    public DbSet<InstitutionalRuleSetting> InstitutionalRuleSettings => Set<InstitutionalRuleSetting>();
    public DbSet<PMGM.Api.Modules.PhysicalLibrary.PhysicalLibraryPlace> PhysicalLibraryPlaces => Set<PMGM.Api.Modules.PhysicalLibrary.PhysicalLibraryPlace>();
    public DbSet<PMGM.Api.Modules.PhysicalLibrary.PhysicalBook> PhysicalBooks => Set<PMGM.Api.Modules.PhysicalLibrary.PhysicalBook>();
    public DbSet<PMGM.Api.Modules.PhysicalLibrary.PhysicalBookLoan> PhysicalBookLoans => Set<PMGM.Api.Modules.PhysicalLibrary.PhysicalBookLoan>();
    public DbSet<PMGM.Api.Modules.PhysicalLibrary.PhysicalLoanSettings> PhysicalLoanSettings => Set<PMGM.Api.Modules.PhysicalLibrary.PhysicalLoanSettings>();
    public DbSet<PMGM.Api.Modules.PhysicalLibrary.PhysicalBookCopy> PhysicalBookCopies => Set<PMGM.Api.Modules.PhysicalLibrary.PhysicalBookCopy>();
    public DbSet<PMGM.Api.Modules.RegionalDelegates.RegionalDelegation> RegionalDelegations => Set<PMGM.Api.Modules.RegionalDelegates.RegionalDelegation>();
    public DbSet<PMGM.Api.Modules.RegionalDelegates.RegionalDelegationCity> RegionalDelegationCities => Set<PMGM.Api.Modules.RegionalDelegates.RegionalDelegationCity>();
    public DbSet<PMGM.Api.Modules.RegionalDelegates.RegionalDelegateDelegation> RegionalDelegateDelegations => Set<PMGM.Api.Modules.RegionalDelegates.RegionalDelegateDelegation>();
    public DbSet<PMGM.Api.Modules.ModuleBanners.ModuleBanner> ModuleBanners => Set<PMGM.Api.Modules.ModuleBanners.ModuleBanner>();
    public DbSet<PMGM.Api.Modules.Museum.MuseumFile> MuseumFiles => Set<PMGM.Api.Modules.Museum.MuseumFile>();
    public DbSet<PMGM.Api.Modules.Museum.MuseumEntry> MuseumEntries => Set<PMGM.Api.Modules.Museum.MuseumEntry>();
    public DbSet<PMGM.Api.Modules.UserAccounts.PlatformAccountProfile> PlatformAccountProfiles => Set<PMGM.Api.Modules.UserAccounts.PlatformAccountProfile>();
    public DbSet<DynamicAccessSnapshot> DynamicAccessSnapshots => Set<DynamicAccessSnapshot>();
    public DbSet<FormSchemaVersion> FormSchemaVersions => Set<FormSchemaVersion>();
    public DbSet<CandidateFormCapture> CandidateFormCaptures => Set<CandidateFormCapture>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<DataProcessingActivity> DataProcessingActivities => Set<DataProcessingActivity>();
    public DbSet<DataRetentionPolicy> DataRetentionPolicies => Set<DataRetentionPolicy>();
    public DbSet<DataSubjectRequest> DataSubjectRequests => Set<DataSubjectRequest>();
    public DbSet<DataProcessor> DataProcessors => Set<DataProcessor>();
    public DbSet<InternationalDataTransfer> InternationalDataTransfers => Set<InternationalDataTransfer>();
    public DbSet<PrivacySecurityIncident> PrivacySecurityIncidents => Set<PrivacySecurityIncident>();
    public DbSet<PrivacyImpactAssessment> PrivacyImpactAssessments => Set<PrivacyImpactAssessment>();

    public DbSet<HospitalariaContributionRate> HospitalariaContributionRates => Set<HospitalariaContributionRate>();
    public DbSet<HospitalariaContributionObligation> HospitalariaContributionObligations => Set<HospitalariaContributionObligation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("core");
        modelBuilder.Entity<HospitalariaContributionRate>(e => {
            e.ToTable("hospitalaria_contribution_rates"); e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.CreatedBySubject).HasMaxLength(320);
            e.HasIndex(x => x.EffectiveFrom).IsUnique();
        });
        modelBuilder.Entity<HospitalariaContributionObligation>(e => {
            e.ToTable("hospitalaria_contribution_obligations"); e.HasKey(x => x.Id);
            e.Property(x => x.AmountDue).HasPrecision(18, 2); e.Property(x => x.Status).HasMaxLength(30);
            e.Property(x => x.PaymentReference).HasMaxLength(500); e.Property(x => x.ReviewNotes).HasMaxLength(2000);
            e.Property(x => x.RecordedBySubject).HasMaxLength(320); e.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Rate).WithMany().HasForeignKey(x => x.RateId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.OrganizationId, x.PeriodYear, x.PeriodMonth }).IsUnique();
        });

        modelBuilder.Entity<CandidateFormCapture>(entity =>
        {
            entity.ToTable("candidate_form_captures");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ScopeKey).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ValuesJson).HasColumnType("text").IsRequired();
            entity.Property(x => x.PayloadSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CapturedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.CapturedAtUtc).IsRequired();
            entity.HasOne<CeremonyRequest>().WithMany().HasForeignKey(x => x.CeremonyRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FormSchemaVersion>().WithMany().HasForeignKey(x => x.SchemaVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CeremonyRequestId, x.CaptureRevision }).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.CapturedAtUtc });
        });

        modelBuilder.Entity<FormSchemaVersion>(entity =>
        {
            entity.ToTable("form_schema_versions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ScopeKey).HasMaxLength(100).IsRequired();
            entity.Property(x => x.FormCode).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SchemaJson).HasColumnType("text").IsRequired();
            entity.Property(x => x.PayloadSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.EffectiveFromUtc).IsRequired();
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.ScopeKey, x.FormCode, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.ScopeKey, x.FormCode, x.EffectiveFromUtc });
        });

        modelBuilder.Entity<DynamicAccessSnapshot>(entity =>
        {
            entity.ToTable("dynamic_access_snapshots");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Version).IsUnique();
            entity.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.Entity<GrandTreasuryTariffVersion>(entity =>
        {
            entity.ToTable("grand_treasury_tariff_versions");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Version).IsUnique();
            entity.HasIndex(x => new { x.EffectiveFrom, x.Version });
            entity.Property(x => x.Number).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(1200).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.Entity<CandidateInterviewAssignment>(entity =>
        {
            entity.ToTable("candidate_interview_assignments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CouncilBody).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CouncilMinuteReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.AssignedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ReplacedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReplacementReason).HasMaxLength(1000);
            entity.HasOne<CeremonyRequest>().WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Member>().WithMany().HasForeignKey(x => x.InterviewerMemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CeremonyRequestId, x.Status });
            entity.HasIndex(x => new { x.InterviewerMemberId, x.Status });
            entity.HasIndex(x => x.OrganizationId);
        });

        modelBuilder.Entity<Person>(entity =>
        {
            entity.ToTable("people");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FirstNames).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Rut).HasMaxLength(16);
            entity.Property(x => x.LastNames).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(320);
            entity.Property(x => x.Phone).HasMaxLength(80);
            entity.Property(x => x.Address).HasMaxLength(500);
            entity.Property(x => x.Profession).HasMaxLength(160);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => x.Rut).IsUnique();
        });

        modelBuilder.Entity<PMGM.Api.Modules.SystemConfiguration.WorkshopStatusTransition>(entity =>
        {
            entity.ToTable("workshop_status_transitions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Sequence).ValueGeneratedOnAdd().UseIdentityAlwaysColumn();
            entity.Property(x => x.PreviousStatus).HasMaxLength(20).IsRequired();
            entity.Property(x => x.NextStatus).HasMaxLength(20).IsRequired();
            entity.Property(x => x.ActorSubject).HasMaxLength(320);
            entity.Property(x => x.ReasonRef).HasMaxLength(120);
            entity.Property(x => x.Origin).HasMaxLength(20).IsRequired();
            entity.Property(x => x.RecordedAtUtc).HasDefaultValueSql("now()").ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.SubjectRef, x.EffectiveAtUtc, x.Sequence });
        });

        modelBuilder.Entity<Organization>(entity =>
        {
            entity.ToTable("organizations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Number).HasMaxLength(40);
            entity.Property(x => x.Type).HasMaxLength(80).IsRequired();
            entity.Property(x => x.TreasuryTerritory).HasMaxLength(40);
            entity.Property(x => x.OrienteCode).HasMaxLength(40);
            entity.Property(x => x.City).HasMaxLength(120);
            entity.Property(x => x.Country).HasMaxLength(120);
            entity.Property(x => x.LogoObjectKey).HasMaxLength(240);
            entity.Property(x => x.LogoContentType).HasMaxLength(80);
            entity.Property(x => x.LogoSha256).HasMaxLength(64);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired().HasDefaultValue("active");
            entity.Property(x => x.RetiredReason).HasMaxLength(500);
            entity.Property(x => x.Origin).HasMaxLength(40).IsRequired().HasDefaultValue("other");
            entity.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(x => x.ParentOrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupportViewSession>(entity =>
        {
            entity.ToTable("support_view_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OperatorSubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.TargetSubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => new { x.OperatorSubject, x.EndedAtUtc });
        });

        modelBuilder.Entity<SupportCorrectionGrant>(entity =>
        {
            entity.ToTable("support_correction_grants");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OperatorSubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.OperatorName).HasMaxLength(300).IsRequired();
            entity.Property(x => x.GrantedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => new { x.OperatorSubject, x.RevokedAtUtc });
        });

        modelBuilder.Entity<SupportCorrection>(entity =>
        {
            entity.ToTable("support_corrections");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OperatorSubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.OperatorName).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Field).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Detail).HasMaxLength(200);
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => new { x.MemberId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<MemberPhoto>(entity =>
        {
            entity.ToTable("member_photos", table => table.HasCheckConstraint("CK_member_photos_content_type", "\"ContentType\" IN ('image/jpeg','image/png')"));
            entity.HasKey(x => x.MemberId);
            entity.Property(x => x.ContentType).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Content).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.HasOne(x => x.Member).WithOne().HasForeignKey<MemberPhoto>(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.ToTable("members");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.InstitutionalNumber).HasMaxLength(80);
            entity.Property(x => x.CurrentDegree).HasMaxLength(40);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Person)
                .WithOne()
                .HasForeignKey<Member>(x => x.PersonId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.PersonId).IsUnique();
            entity.HasIndex(x => x.InstitutionalNumber).IsUnique();
        });

        modelBuilder.Entity<Membership>(entity =>
        {
            entity.ToTable("memberships");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MembershipType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(80).IsRequired();
            entity.Property(x => x.EndReason).HasMaxLength(240);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.OrganizationId, x.StartDate });
        });

        modelBuilder.Entity<MemberTransfer>(entity =>
        {
            entity.ToTable("member_transfers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500);
            entity.Property(x => x.Resolution).HasMaxLength(2000);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.SourceMembership).WithMany().HasForeignKey(x => x.SourceMembershipId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.SourceOrganization).WithMany().HasForeignKey(x => x.SourceOrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.TargetOrganization).WithMany().HasForeignKey(x => x.TargetOrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.TargetMembership).WithMany().HasForeignKey(x => x.TargetMembershipId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.RequestedDate });
            entity.HasIndex(x => x.SourceMembershipId);
            entity.HasIndex(x => x.TargetMembershipId);
        });

        modelBuilder.Entity<MemberWithdrawalDocument>(entity =>
        {
            entity.ToTable("member_withdrawal_documents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ObjectKey).HasMaxLength(300).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.UploadedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne<MemberWithdrawalRequest>().WithMany().HasForeignKey(x => x.WithdrawalRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.WithdrawalRequestId, x.Kind }).IsUnique();
        });

        modelBuilder.Entity<MemberWithdrawalRequest>(entity =>
        {
            entity.ToTable("member_withdrawal_requests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WithdrawalType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Resolution).HasMaxLength(2000);
            entity.Property(x => x.RequestedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.DecidedBySubject).HasMaxLength(320);
            entity.Property(x => x.OratorSignatureSubject).HasMaxLength(320);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.OriginOrganization).WithMany().HasForeignKey(x => x.OriginOrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.Status });
            entity.HasIndex(x => new { x.OriginOrganizationId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<PMGM.Api.Modules.LodgeInventory.Entities.LodgeInventoryItem>(entity =>
        {
            entity.ToTable("lodge_inventory_items");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.Category).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Condition).HasMaxLength(40).IsRequired();
            entity.Property(x => x.AcquisitionKind).HasMaxLength(40).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.DisposalKind).HasMaxLength(40);
            entity.Property(x => x.DisposalNote).HasMaxLength(500);
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.Status });
        });

        modelBuilder.Entity<MemberRegistrationRequest>(entity =>
        {
            entity.ToTable("member_registration_requests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FirstNames).HasMaxLength(200).IsRequired();
            entity.Property(x => x.LastNames).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Rut).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(320);
            entity.Property(x => x.Grade).HasMaxLength(40).IsRequired();
            entity.Property(x => x.MembershipType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Resolution).HasMaxLength(2000);
            entity.Property(x => x.RequestedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.DecidedBySubject).HasMaxLength(320);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.OrganizationId, x.Rut }).IsUnique().HasFilter("\"Status\" = 'pending'");
        });

        modelBuilder.Entity<LodgeSummaryAccessGrant>(entity =>
        {
            entity.ToTable("lodge_summary_access_grants");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.GrantedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.GrantReason).HasMaxLength(500).IsRequired();
            entity.Property(x => x.RevokedBySubject).HasMaxLength(320);
            entity.Property(x => x.GrantedAtUtc).IsRequired();
            entity.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.MemberId })
                .IsUnique()
                .HasFilter("\"RevokedAtUtc\" IS NULL");
        });

        modelBuilder.Entity<InstitutionalStatusEvent>(entity =>
        {
            entity.ToTable("institutional_status_events");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.EffectiveDate });
        });

        modelBuilder.Entity<DegreeEvent>(entity =>
        {
            entity.ToTable("degree_events");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Degree).HasMaxLength(80).IsRequired();
            entity.Property(x => x.EventType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.EffectiveDate });
        });

        modelBuilder.Entity<OfficeAssignment>(entity =>
        {
            entity.ToTable("office_assignments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OfficeType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Period).HasMaxLength(80).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.Reason).HasMaxLength(500);
            entity.Property(x => x.SupportType).HasMaxLength(20);
            entity.Property(x => x.SupportReference).HasMaxLength(160);
            entity.Property(x => x.SupportAuthority).HasMaxLength(200);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.OrganizationId, x.StartDate });
        });

        modelBuilder.Entity<HistoricalMemberIntake>(entity =>
        {
            entity.ToTable("historical_member_intakes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FirstNames).HasMaxLength(160).IsRequired();
            entity.Property(x => x.LastNames).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Rut).HasMaxLength(16);
            entity.Property(x => x.InstitutionalNumber).HasMaxLength(80);
            entity.Property(x => x.Email).HasMaxLength(320);
            entity.Property(x => x.Phone).HasMaxLength(80);
            entity.Property(x => x.CurrentDegree).HasMaxLength(40).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);
            entity.HasIndex(x => new { x.OrganizationId, x.Status, x.CreatedAtUtc });
            entity.HasIndex(x => x.TargetMemberId);
            entity.HasIndex(x => x.Rut);
            entity.HasIndex(x => x.InstitutionalNumber);
        });

        modelBuilder.Entity<HistoricalMemberIntakeOffice>(entity =>
        {
            entity.ToTable("historical_member_intake_offices");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OfficeType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Period).HasMaxLength(80).IsRequired();
            entity.HasOne(x => x.Intake).WithMany(x => x.Offices).HasForeignKey(x => x.IntakeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.IntakeId, x.OfficeType, x.Period });
        });

        modelBuilder.Entity<MemberHistoryProposal>(entity =>
        {
            entity.ToTable("member_history_proposals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);
            entity.HasIndex(x => new { x.MemberId, x.Status });
            entity.HasIndex(x => new { x.OrganizationId, x.Status, x.CreatedAtUtc });
        });

        modelBuilder.Entity<MemberHistoryProposalItem>(entity =>
        {
            entity.ToTable("member_history_proposal_items");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(20).IsRequired();
            entity.Property(x => x.OfficeType).HasMaxLength(120);
            entity.Property(x => x.Period).HasMaxLength(80);
            entity.Property(x => x.EventType).HasMaxLength(80);
            entity.HasOne(x => x.Proposal).WithMany(x => x.Items).HasForeignKey(x => x.ProposalId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.ProposalId);
        });

        modelBuilder.Entity<LodgeAdministrativeMeeting>(entity =>
        {
            entity.ToTable("lodge_administrative_meetings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(2000);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.HasIndex(x => new { x.OrganizationId, x.MeetingDate });
        });

        modelBuilder.Entity<LodgeSecretariatRecord>(entity =>
        {
            entity.ToTable("lodge_secretariat_records");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RecordType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.SubmittedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);
            entity.HasIndex(x => new { x.OrganizationId, x.RecordType, x.EventDate });
            entity.HasIndex(x => new { x.RecordType, x.SourceRecordId }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.SubmittedAtUtc });
            entity.HasIndex(x => x.CeremonyAuthorizationDocumentId);
        });

        modelBuilder.Entity<LodgeCorrespondence>(entity =>
        {
            entity.ToTable("lodge_correspondence"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Direction).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Folio).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Subject).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Counterparty).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Channel).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(500);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ClosedBySubject).HasMaxLength(320);
            entity.HasIndex(x => new { x.OrganizationId, x.Folio }).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.CorrespondenceDate });
        });

        modelBuilder.Entity<LodgeSecretariatTask>(entity =>
        {
            entity.ToTable("lodge_secretariat_tasks"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Detail).HasMaxLength(2000);
            entity.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Responsible).HasMaxLength(300);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.CompletedBySubject).HasMaxLength(320);
            entity.HasIndex(x => new { x.OrganizationId, x.Status, x.DueDate });
        });

        modelBuilder.Entity<LodgeAgendaItem>(entity =>
        {
            entity.ToTable("lodge_agenda_items"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Detail).HasMaxLength(2000);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => new { x.OrganizationId, x.MeetingId, x.Order }).IsUnique();
        });

        modelBuilder.Entity<FinancialRegularitySnapshot>(entity =>
        {
            entity.ToTable("financial_regularity_snapshots");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Scope).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.MemberId, x.AsOfDate });
        });

        modelBuilder.Entity<TreasuryMonthlyStatement>(entity =>
        {
            entity.ToTable("treasury_monthly_statements");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.BankReceiptConfirmedBySubject).HasMaxLength(320);
            entity.Property(x => x.SourceReference).HasMaxLength(500);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.RectifiesStatement).WithMany().HasForeignKey(x => x.RectifiesStatementId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.PeriodYear, x.PeriodMonth })
                .IsUnique()
                .HasFilter("\"RectifiesStatementId\" IS NULL");
        });

        modelBuilder.Entity<TreasuryMonthlyStatementLine>(entity =>
        {
            entity.ToTable("treasury_monthly_statement_lines");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DegreeCodeAtCutoff).HasMaxLength(80).IsRequired();
            entity.Property(x => x.OfficeCodeAtCutoff).HasMaxLength(120);
            entity.Property(x => x.BaseAmount).HasPrecision(18, 2);
            entity.Property(x => x.AdjustmentAmount).HasPrecision(18, 2);
            entity.Property(x => x.AdjustmentType).HasMaxLength(80);
            entity.Property(x => x.AuthorizationReference).HasMaxLength(500);
            entity.Property(x => x.Observation).HasMaxLength(2000);
            entity.Property(x => x.IdentityMatchStatus).HasMaxLength(40).IsRequired();
            entity.Ignore(x => x.PayableAmount);
            entity.HasOne(x => x.Statement).WithMany(x => x.Lines).HasForeignKey(x => x.StatementId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Membership).WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.StatementId, x.MemberId });
        });

        modelBuilder.Entity<TreasuryPayment>(entity =>
        {
            entity.ToTable("treasury_payments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PaymentMethod).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.PayerDisplayName).HasMaxLength(320).IsRequired();
            entity.Property(x => x.PayerRut).HasMaxLength(40);
            entity.Property(x => x.Reference).HasMaxLength(500);
            entity.HasOne(x => x.Statement).WithMany(x => x.Payments).HasForeignKey(x => x.StatementId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TreasuryAdjustment>(entity =>
        {
            entity.ToTable("treasury_adjustments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AdjustmentType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.AuthorizationReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MemberId, x.OrganizationId, x.EffectiveFrom });
        });

        modelBuilder.Entity<LodgeFeePlan>(entity =>
        {
            entity.ToTable("lodge_fee_plans");
            entity.HasKey(x => x.Id);
            entity.HasOne<GrandTreasuryTariffVersion>().WithMany().HasForeignKey(x => x.TariffVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.FeeType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.MemberAmount).HasPrecision(18, 2);
            entity.Property(x => x.GrandTreasuryAmount).HasPrecision(18, 2);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.FeeType, x.EffectiveFrom }).IsUnique();
        });

        modelBuilder.Entity<LodgeUnrecoveredDue>(entity =>
        {
            entity.ToTable("lodge_unrecovered_dues"); entity.HasKey(x => x.Id);
            entity.Property(x => x.ChargedAmount).HasPrecision(18, 2);
            entity.Property(x => x.PaidAmount).HasPrecision(18, 2);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.EvidenceReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Charge).WithMany().HasForeignKey(x => x.ChargeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MemberWithdrawalRequest>().WithMany().HasForeignKey(x => x.WithdrawalRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.ChargeId).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.RecognitionDate, x.Currency });
        });

        modelBuilder.Entity<LodgeMemberCharge>(entity =>
        {
            entity.ToTable("lodge_member_charges");
            entity.HasKey(x => x.Id);
            entity.HasOne<GrandTreasuryTariffVersion>().WithMany().HasForeignKey(x => x.TariffVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.MemberAmount).HasPrecision(18, 2);
            entity.Property(x => x.GrandTreasuryAmount).HasPrecision(18, 2);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.FeePlan).WithMany().HasForeignKey(x => x.FeePlanId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.MemberId, x.PeriodYear, x.PeriodMonth }).IsUnique();
        });

        modelBuilder.Entity<LodgeMemberPayment>(entity =>
        {
            entity.ToTable("lodge_member_payments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentMethod).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ReceiptNumber).HasMaxLength(80).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(100);
            entity.Property(x => x.Reference).HasMaxLength(500);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Charge).WithMany(x => x.Payments).HasForeignKey(x => x.ChargeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
            entity.HasIndex(x => new { x.ChargeId, x.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
        });

        modelBuilder.Entity<LodgeMemberReceipt>(entity =>
        {
            entity.ToTable("lodge_member_receipts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentMethod).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ReceiptNumber).HasMaxLength(80).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(500);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.PaymentDate, x.Currency });
        });

        modelBuilder.Entity<LodgeReceiptAdjustment>(entity =>
        {
            entity.ToTable("lodge_receipt_adjustments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CashAmount).HasPrecision(18, 2);
            entity.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Receipt).WithMany(x => x.Adjustments).HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ReceiptId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => x.ReceiptId).IsUnique().HasFilter("\"Kind\" = 'void'");
        });

        modelBuilder.Entity<LodgeMemberPaymentAllocation>(entity =>
        {
            entity.ToTable("lodge_member_payment_allocations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.AllocatedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Receipt).WithMany(x => x.Allocations).HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Charge).WithMany(x => x.Allocations).HasForeignKey(x => x.ChargeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Adjustment).WithMany().HasForeignKey(x => x.AdjustmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<LodgeMemberPaymentAllocation>().WithMany().HasForeignKey(x => x.ReversesAllocationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ReceiptId, x.ChargeId });
            entity.HasIndex(x => x.ChargeId);
        });

        modelBuilder.Entity<LodgeHospitalariaMovement>(entity =>
        {
            entity.ToTable("lodge_hospitalaria_movements");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MovementType).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.MemberReference).HasMaxLength(160);
            entity.Property(x => x.Destination).HasMaxLength(240);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.Observation).HasMaxLength(2000);
            entity.Property(x => x.ApprovalStatus).HasMaxLength(30).IsRequired();
            entity.Property(x => x.ApprovalSource).HasMaxLength(30);
            entity.Property(x => x.ApprovedBySubject).HasMaxLength(320);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.MovementDate });
        });

        modelBuilder.Entity<LodgeTreasuryExpense>(entity =>
        {
            entity.ToTable("lodge_treasury_expenses"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired(); entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.ApprovalStatus).HasMaxLength(30).IsRequired(); entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500); entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired(); entity.Property(x => x.ApprovedBySubject).HasMaxLength(320);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.ExpenseDate });
        });

        modelBuilder.Entity<LodgeTreasuryIncome>(entity =>
        {
            entity.ToTable("lodge_treasury_incomes"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired(); entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired(); entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.IncomeDate });
        });

        modelBuilder.Entity<LodgeTreasuryConfiguration>(entity =>
        {
            entity.ToTable("lodge_treasury_configurations"); entity.HasKey(x => x.Id);
            entity.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.IncomeCategories).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.ExpenseCategories).HasMaxLength(2000).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.Currency }).IsUnique();
        });

        modelBuilder.Entity<LodgeTreasuryYearClosure>(entity =>
        {
            entity.ToTable("lodge_treasury_year_closures");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            entity.Property(x => x.Income).HasPrecision(18, 2);
            entity.Property(x => x.AuthorizedExpenses).HasPrecision(18, 2);
            entity.Property(x => x.ClosingBalance).HasPrecision(18, 2);
            entity.Property(x => x.ClosedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.AccountingYear, x.Currency }).IsUnique();
        });

        modelBuilder.Entity<LodgeTreasuryReconciliation>(entity =>
        {
            entity.ToTable("lodge_treasury_reconciliations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            entity.Property(x => x.Income).HasPrecision(18, 2);
            entity.Property(x => x.AuthorizedExpenses).HasPrecision(18, 2);
            entity.Property(x => x.PendingExpenses).HasPrecision(18, 2);
            entity.Property(x => x.ClosingBalance).HasPrecision(18, 2);
            entity.Property(x => x.ObservedBalance).HasPrecision(18, 2);
            entity.Property(x => x.Difference).HasPrecision(18, 2);
            entity.Property(x => x.EvidenceReference).HasMaxLength(300);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.From, x.To, x.RecordedAtUtc });
        });

        modelBuilder.Entity<HospitalariaMonthlySubmission>(entity =>
        {
            entity.ToTable("hospitalaria_monthly_submissions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.IncomeAmount).HasPrecision(18, 2);
            entity.Property(x => x.ApprovedExpenseAmount).HasPrecision(18, 2);
            entity.Property(x => x.PeriodNetAmount).HasPrecision(18, 2);
            entity.Property(x => x.ReplenishmentDueAmount).HasPrecision(18, 2);
            entity.Property(x => x.ReplenishmentPaidAmount).HasPrecision(18, 2);
            entity.Property(x => x.DifferenceAmount).HasPrecision(18, 2);
            entity.Property(x => x.PaymentReference).HasMaxLength(500);
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(500);
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.PeriodYear, x.PeriodMonth }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.SubmittedAtUtc });
        });

        modelBuilder.Entity<HospitalariaReplenishmentRate>(entity =>
        {
            entity.ToTable("hospitalaria_replenishment_rates");
            entity.Property(x => x.DecreeNumber).HasMaxLength(80);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AmountPerActiveMember).HasPrecision(18, 2);
            entity.Property(x => x.SourceReference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.HasIndex(x => x.EffectiveFrom).IsUnique();
        });

        modelBuilder.Entity<DeathReplenishmentCase>(entity =>
        {
            entity.ToTable("hospitalaria_death_replenishment_cases");
            entity.HasOne(x => x.Rate).WithMany().HasForeignKey(x => x.RateId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<InstitutionalStatusEvent>().WithMany().HasForeignKey(x => x.DeathStatusEventId).OnDelete(DeleteBehavior.Restrict);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AmountPerActiveMember).HasPrecision(18, 2);
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.DeceasedMember).WithMany().HasForeignKey(x => x.DeceasedMemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.DeathStatusEventId).IsUnique();
            entity.HasIndex(x => x.DeathDate);
        });

        modelBuilder.Entity<DeathReplenishmentObligation>(entity =>
        {
            entity.ToTable("hospitalaria_death_replenishment_obligations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AmountDue).HasPrecision(18, 2);
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.HasOne(x => x.Case).WithMany(x => x.Obligations).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Membership).WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CaseId, x.MembershipId }).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.Status });
        });

        modelBuilder.Entity<DeathReplenishmentPayment>(entity =>
        {
            entity.ToTable("hospitalaria_death_replenishment_payments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.PaymentMethod).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ReceiptNumber).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Obligation).WithMany(x => x.Payments).HasForeignKey(x => x.ObligationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
        });

        modelBuilder.Entity<DeathReplenishmentTransfer>(entity =>
        {
            entity.ToTable("hospitalaria_death_replenishment_transfers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.SubmissionNumber).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne(x => x.Case).WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CaseId, x.OrganizationId, x.SubmissionNumber }).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.Status });
        });

        modelBuilder.Entity<HospitalariaRegularitySnapshot>(entity =>
        {
            entity.ToTable("hospitalaria_regularity_snapshots");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.AsOfDate });
        });

        modelBuilder.Entity<AdvancementPaperAttestation>(entity =>
        {
            entity.ToTable("advancement_paper_attestations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WorkKind).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.CouncilApprovalReference).HasMaxLength(500);
            entity.Property(x => x.PresentedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ReviewedBySubject).HasMaxLength(320);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);
            entity.HasOne<CeremonyRequest>().WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CeremonyRequestId, x.WorkPaperDocumentId, x.RecordedAtUtc });
            entity.HasIndex(x => new { x.OrganizationId, x.MemberId });
        });

        modelBuilder.Entity<AdvancementDispensationCase>(entity =>
        {
            entity.ToTable("advancement_dispensation_cases");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Foundation).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.EligibleMasterIdsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ReductionsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.SubmittedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ResolvedBySubject).HasMaxLength(320);
            entity.Property(x => x.ResolutionReference).HasMaxLength(500);
            entity.Property(x => x.ResolutionNotes).HasMaxLength(2000);
            entity.Property(x => x.RatifiedBySubject).HasMaxLength(320);
            entity.HasOne<CeremonyRequest>().WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.CeremonyRequestId).IsUnique();
            entity.HasIndex(x => new { x.OrganizationId, x.Status });
        });

        modelBuilder.Entity<CandidateOriginCorrection>(entity =>
        {
            entity.ToTable("candidate_origin_corrections");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.PreviousKind).HasMaxLength(24);
            entity.Property(c => c.PreviousOtherDescription).HasMaxLength(200);
            entity.Property(c => c.NewKind).HasMaxLength(24).IsRequired();
            entity.Property(c => c.NewOtherDescription).HasMaxLength(200);
            entity.Property(c => c.Reason).HasMaxLength(500).IsRequired();
            entity.Property(c => c.ChangedBySubject).HasMaxLength(320).IsRequired();
            entity.Property(c => c.ChangedAtUtc).IsRequired();
            entity.HasOne<CeremonyRequest>().WithMany().HasForeignKey(c => c.CeremonyRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(c => new { c.CeremonyRequestId, c.ChangedAtUtc });
        });

        modelBuilder.Entity<CeremonyRequest>(entity =>
        {
            entity.ToTable("ceremony_requests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CeremonyType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.CandidateOriginKind).HasMaxLength(24);
            entity.Property(x => x.CandidateOriginOtherDescription).HasMaxLength(200);
            entity.HasOne<Member>().WithMany().HasForeignKey(x => x.CandidateRecommenderMemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.CandidateRecommenderMemberId);
            entity.HasOne<Member>().WithMany().HasForeignKey(x => x.CandidateSponsorMemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.CandidateSponsorMemberId);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.CandidatePerson).WithMany().HasForeignKey(x => x.CandidatePersonId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.OrganizationId, x.CeremonyType, x.Status });
        });

        modelBuilder.Entity<CeremonyValidation>(entity =>
        {
            entity.ToTable("ceremony_validations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ValidationType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasOne(x => x.CeremonyRequest).WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CeremonyRequestId, x.ValidationType, x.RecordedAtUtc });
        });

        modelBuilder.Entity<CeremonyAnnexDocument>(entity =>
        {
            entity.ToTable("ceremony_annex_documents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AnnexCode).HasMaxLength(60).IsRequired();
            entity.Property(x => x.ObjectKey).HasMaxLength(300).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.UploadedBySubject).HasMaxLength(320).IsRequired();
            entity.HasOne<CeremonyRequest>().WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CeremonyRequestId, x.AnnexCode }).IsUnique();
        });

        modelBuilder.Entity<CeremonyRightPayment>(entity =>
        {
            entity.ToTable("ceremony_right_payments");
            entity.Property(x => x.RightAmount).HasPrecision(18, 2);
            entity.HasKey(x => x.Id);
            entity.HasOne<GrandTreasuryTariffVersion>().WithMany().HasForeignKey(x => x.TariffVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentMethod).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ReceiptNumber).HasMaxLength(80).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(500);
            entity.Property(x => x.RecordedBySubject).HasMaxLength(200).IsRequired();
            entity.Property(x => x.RecordedAtUtc).IsRequired();
            entity.HasOne(x => x.CeremonyRequest).WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.CeremonyRequestId, x.PaymentDate });
            entity.HasIndex(x => new { x.CeremonyRequestId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
        });

        modelBuilder.Entity<CandidatePublication>(entity =>
        {
            entity.ToTable("candidate_publications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RuleCode).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SuspensionReason).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.CeremonyRequest).WithMany().HasForeignKey(x => x.CeremonyRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.PersonId, x.PublishedFromUtc });
            entity.HasIndex(x => new { x.OrganizationId, x.Status });
        });

        modelBuilder.HasSequence<int>("physical_book_number_seq");
        modelBuilder.Entity<PMGM.Api.Modules.PhysicalLibrary.PhysicalLibraryPlace>(entity =>
        {
            entity.ToTable("physical_library_places");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.NameKey).HasMaxLength(80).IsRequired();
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => x.NameKey).IsUnique();
        });
        modelBuilder.Entity<PMGM.Api.Modules.PhysicalLibrary.PhysicalBook>(entity =>
        {
            entity.ToTable("physical_books");
            entity.Property(x => x.DeweyNumber).HasMaxLength(20);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Author).HasMaxLength(200).IsRequired();
            entity.Property(x => x.WorkKey).HasMaxLength(420).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.Isbn).HasMaxLength(20);
            entity.Property(x => x.Publisher).HasMaxLength(200);
            entity.Property(x => x.CoverObjectKey).HasMaxLength(300);
            entity.Property(x => x.CoverContentType).HasMaxLength(40);
            entity.Property(x => x.CoverSha256).HasMaxLength(64);
            entity.Property(x => x.CoverAlt).HasMaxLength(200);
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => x.WorkKey).IsUnique();
        });
        modelBuilder.Entity<PMGM.Api.Modules.RegionalDelegates.RegionalDelegation>(entity =>
        {
            entity.ToTable("regional_delegations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(80);
            entity.Property(x => x.NameKey).HasMaxLength(80);
            entity.Property(x => x.Status).HasMaxLength(20);
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => x.NameKey).IsUnique().HasDatabaseName("UX_regional_delegations_name");
        });
        modelBuilder.Entity<PMGM.Api.Modules.RegionalDelegates.RegionalDelegationCity>(entity =>
        {
            entity.ToTable("regional_delegation_cities");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.City).HasMaxLength(80);
            entity.Property(x => x.CityKey).HasMaxLength(80);
            entity.HasIndex(x => x.CityKey).IsUnique().HasDatabaseName("UX_regional_delegation_cities_city");
            entity.HasOne<PMGM.Api.Modules.RegionalDelegates.RegionalDelegation>().WithMany().HasForeignKey(x => x.DelegationId).HasConstraintName("FK_regional_delegation_cities_delegations").OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PMGM.Api.Modules.RegionalDelegates.RegionalDelegateDelegation>(entity =>
        {
            entity.ToTable("regional_delegate_delegations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AssignedBySubject).HasMaxLength(320);
            entity.HasIndex(x => new { x.OfficeAssignmentId, x.DelegationId }).IsUnique().HasDatabaseName("UX_regional_delegate_delegations_pair");
            entity.HasOne<PMGM.Api.Modules.Membership.Entities.OfficeAssignment>().WithMany().HasForeignKey(x => x.OfficeAssignmentId).HasConstraintName("FK_regional_delegate_delegations_office_assignments").OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PMGM.Api.Modules.RegionalDelegates.RegionalDelegation>().WithMany().HasForeignKey(x => x.DelegationId).HasConstraintName("FK_regional_delegate_delegations_delegations").OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PMGM.Api.Modules.ModuleBanners.ModuleBanner>(entity =>
        {
            entity.ToTable("module_banners");
            entity.HasKey(x => x.ModuleKey);
            entity.Property(x => x.ModuleKey).HasMaxLength(40);
            entity.Property(x => x.Paragraph).HasMaxLength(400);
            entity.Property(x => x.ImageObjectKey).HasMaxLength(300);
            entity.Property(x => x.ImageContentType).HasMaxLength(40);
            entity.Property(x => x.ImageSha256).HasMaxLength(64);
            entity.Property(x => x.ImageAlt).HasMaxLength(200);
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
        });
        modelBuilder.Entity<PMGM.Api.Modules.PhysicalLibrary.PhysicalLoanSettings>(entity =>
        {
            entity.ToTable("physical_loan_settings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
        });
        modelBuilder.Entity<PMGM.Api.Modules.PhysicalLibrary.PhysicalBookLoan>(entity =>
        {
            entity.ToTable("physical_book_loans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.CancelledBy).HasMaxLength(20);
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => x.CopyId).IsUnique().HasDatabaseName("UX_physical_book_loans_open_copy").HasFilter("\"Status\" IN ('ready','active')");
            entity.HasIndex(x => new { x.MemberId, x.BookId }).IsUnique().HasDatabaseName("UX_physical_book_loans_open_member_book").HasFilter("\"Status\" IN ('requested','ready','active')");
            entity.HasIndex(x => new { x.Status, x.DueOn });
            entity.HasIndex(x => new { x.BookId, x.Status });
            entity.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Book).WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Place).WithMany().HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Copy).WithMany().HasForeignKey(x => x.CopyId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PMGM.Api.Modules.PhysicalLibrary.PhysicalBookCopy>(entity =>
        {
            entity.ToTable("physical_book_copies");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Number).HasDefaultValueSql("nextval('core.physical_book_number_seq')").ValueGeneratedOnAdd();
            entity.Property(x => x.Shelf).HasMaxLength(60);
            entity.Property(x => x.Condition).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Origin).HasMaxLength(20).IsRequired();
            entity.Property(x => x.OriginReference).HasMaxLength(300);
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.WithdrawalKind).HasMaxLength(20);
            entity.Property(x => x.WithdrawalNote).HasMaxLength(300);
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320);
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.BookId, x.Status });
            entity.HasIndex(x => new { x.PlaceId, x.Status });
            entity.HasOne(x => x.Book).WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Place).WithMany().HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PMGM.Api.Modules.Museum.MuseumFile>(entity =>
        {
            entity.ToTable("museum_files");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Story).HasMaxLength(4000);
            entity.Property(x => x.Credit).HasMaxLength(300);
            entity.Property(x => x.ObjectKey).HasMaxLength(300).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => new { x.EntryId, x.SortOrder });
            entity.HasOne<PMGM.Api.Modules.Museum.MuseumEntry>().WithMany().HasForeignKey(x => x.EntryId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PMGM.Api.Modules.Museum.MuseumEntry>(entity =>
        {
            entity.ToTable("museum_entries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(500);
            entity.Property(x => x.Body).HasMaxLength(20000);
            entity.Property(x => x.Sources).HasMaxLength(2000);
            entity.Property(x => x.Category).HasMaxLength(30);
            entity.Property(x => x.EventNote).HasMaxLength(200);
            entity.Property(x => x.MeetingPlace).HasMaxLength(200);
            entity.Property(x => x.ImagePlacement).HasMaxLength(10).IsRequired().HasDefaultValue("top");
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.CreatedBySubject).HasMaxLength(320);
            entity.Property(x => x.UpdatedBySubject).HasMaxLength(320);
            entity.HasIndex(x => new { x.Status, x.Kind, x.PublishedAtUtc });
            entity.HasIndex(x => x.Kind).IsUnique().HasDatabaseName("UX_museum_entries_history").HasFilter("\"Kind\" = 'museum_history'");
        });

        modelBuilder.Entity<PMGM.Api.Modules.UserAccounts.PlatformAccountProfile>(entity =>
        {
            entity.ToTable("platform_account_profiles");
            entity.HasKey(x => x.Subject);
            entity.Property(x => x.Subject).HasMaxLength(320);
            entity.Property(x => x.DisplayName).HasMaxLength(120);
            entity.Property(x => x.MobilePhone).HasMaxLength(20);
            entity.Property(x => x.UpdatedAtUtc).IsRequired();
        });

        modelBuilder.Entity<InstitutionalRuleSetting>(entity =>
        {
            entity.ToTable("institutional_rule_settings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Value).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.Code, x.EffectiveFrom });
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
            entity.Property(x => x.IpAddress).HasMaxLength(64);
            entity.Property(x => x.Menu).HasMaxLength(100);
            entity.Property(x => x.Submenu).HasMaxLength(100);
            entity.Property(x => x.Summary).HasMaxLength(300);
            entity.Property(x => x.Result).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(160).IsRequired();
            entity.Property(x => x.MetadataJson).HasColumnType("jsonb");
            entity.Property(x => x.OccurredAtUtc).IsRequired();
            entity.HasIndex(x => x.OccurredAtUtc);
            entity.HasIndex(x => new { x.EntityType, x.EntityId });
            entity.HasIndex(x => x.CorrelationId);
        });

        modelBuilder.Entity<DataRetentionPolicy>(entity =>
        {
            entity.ToTable("data_retention_policies");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(240).IsRequired();
            entity.Property(x => x.DataCategory).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.LegalBasis).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ExpirationEvent).HasMaxLength(160);
            entity.Property(x => x.ExpirationAction).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.Code, x.EffectiveFrom }).IsUnique();
        });

        modelBuilder.Entity<DataSubjectRequest>(entity =>
        {
            entity.ToTable("data_subject_requests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Channel).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ResponsibleSubject).HasMaxLength(320);
            entity.Property(x => x.Resolution).HasMaxLength(4000);
            entity.Property(x => x.Grounds).HasMaxLength(4000);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.PersonId);
            entity.HasIndex(x => new { x.Status, x.DueDate });
        });

        modelBuilder.Entity<DataProcessingActivity>(entity =>
        {
            entity.ToTable("data_processing_activities");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Module).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.LawfulBasis).HasMaxLength(500).IsRequired();
            entity.Property(x => x.DataCategoriesJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.SubjectCategoriesJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.RecipientsJson).HasColumnType("jsonb");
            entity.Property(x => x.InternalOwner).HasMaxLength(240);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.RetentionPolicy).WithMany().HasForeignKey(x => x.RetentionPolicyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.RetentionPolicyId);
            entity.HasIndex(x => new { x.Code, x.EffectiveFrom }).IsUnique();
        });

        modelBuilder.Entity<DataProcessor>(entity =>
        {
            entity.ToTable("data_processors");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Service).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.CountriesJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.DataCategoriesJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.SubjectCategoriesJson).HasColumnType("jsonb");
            entity.Property(x => x.SubprocessorsJson).HasColumnType("jsonb");
            entity.Property(x => x.AgreementReference).HasMaxLength(500);
            entity.Property(x => x.TransferMechanism).HasMaxLength(500);
            entity.Property(x => x.IncidentObligations).HasMaxLength(2000);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.Name, x.Service });
        });

        modelBuilder.Entity<InternationalDataTransfer>(entity =>
        {
            entity.ToTable("international_data_transfers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DestinationCountry).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Recipient).HasMaxLength(320).IsRequired();
            entity.Property(x => x.LegalMechanism).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Safeguards).HasMaxLength(2000);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.DataProcessingActivity).WithMany().HasForeignKey(x => x.DataProcessingActivityId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.DataProcessor).WithMany().HasForeignKey(x => x.DataProcessorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.DataProcessorId);
            entity.HasIndex(x => new { x.DataProcessingActivityId, x.DestinationCountry, x.EffectiveFrom });
        });

        modelBuilder.Entity<PrivacySecurityIncident>(entity =>
        {
            entity.ToTable("privacy_security_incidents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Source).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Nature).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.DataCategoriesJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.RiskLevel).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ImmediateMeasures).HasMaxLength(4000);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.AssessmentSummary).HasMaxLength(4000);
            entity.Property(x => x.AuthorityDecision).HasMaxLength(40);
            entity.Property(x => x.AuthorityDecisionReason).HasMaxLength(4000);
            entity.Property(x => x.AuthorityNotificationChannel).HasMaxLength(120);
            entity.Property(x => x.AuthorityReference).HasMaxLength(500);
            entity.Property(x => x.SubjectsDecision).HasMaxLength(40);
            entity.Property(x => x.SubjectsDecisionReason).HasMaxLength(4000);
            entity.Property(x => x.SubjectsNotificationChannel).HasMaxLength(120);
            entity.Property(x => x.SubjectsNotificationReference).HasMaxLength(500);
            entity.Property(x => x.CorrectiveActions).HasMaxLength(4000);
            entity.Property(x => x.ClosedBySubject).HasMaxLength(320);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.Status, x.DetectedAtUtc });
        });

        modelBuilder.Entity<PrivacyImpactAssessment>(entity =>
        {
            entity.ToTable("privacy_impact_assessments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RiskLevel).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.AssessmentSummary).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.Mitigations).HasMaxLength(4000);
            entity.Property(x => x.ResidualRisk).HasMaxLength(2000);
            entity.Property(x => x.ApprovedBySubject).HasMaxLength(320);
            entity.Property(x => x.EvidenceReference).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasOne(x => x.DataProcessingActivity).WithMany().HasForeignKey(x => x.DataProcessingActivityId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.DataProcessingActivityId, x.CreatedAtUtc });
        });
    }
}
