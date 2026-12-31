using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Modules.Bootstrap;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>
/// 31-dic-2026 (Sponsor): there is no external approval document for the initial load; the legal review is outside
/// the software. Opening the window no longer records an approval digest, so the state CHECK no longer demands one.
/// A digest written by an earlier version stays valid (64 lowercase hex) but is no longer required.
/// </summary>
[DbContext(typeof(BootstrapDbContext))]
[Migration("20261231120000_RelaxInitialLoadWindowLegalDigest")]
public sealed class RelaxInitialLoadWindowLegalDigest : Migration
{
    private const string Check = """
        CHECK (
            "Id" = 1 AND
            "Version" >= 0 AND
            "UpdatedAtUtc" >= "CreatedAtUtc" AND
            (
                ("Status" = 'not_opened' AND "Version" = 0 AND
                 "OpenedAtUtc" IS NULL AND "OpenedAuditEventId" IS NULL AND
                 "ClosedAtUtc" IS NULL AND "ClosedAuditEventId" IS NULL AND
                 "LegalApprovalDigest" IS NULL)
                OR
                ("Status" = 'open' AND "Version" = 1 AND
                 "OpenedAtUtc" IS NOT NULL AND "OpenedAuditEventId" IS NOT NULL AND
                 "ClosedAtUtc" IS NULL AND "ClosedAuditEventId" IS NULL AND
                 ("LegalApprovalDigest" IS NULL OR "LegalApprovalDigest" ~ '^[a-f0-9]{64}$'))
                OR
                ("Status" = 'closed' AND "Version" = 2 AND
                 "OpenedAtUtc" IS NOT NULL AND "OpenedAuditEventId" IS NOT NULL AND
                 "ClosedAtUtc" IS NOT NULL AND "ClosedAuditEventId" IS NOT NULL AND
                 "ClosedAtUtc" >= "OpenedAtUtc" AND
                 "OpenedAuditEventId" <> "ClosedAuditEventId" AND
                 ("LegalApprovalDigest" IS NULL OR "LegalApprovalDigest" ~ '^[a-f0-9]{64}$'))
            )
        );
        """;

    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE core.initial_load_windows DROP CONSTRAINT IF EXISTS ck_initial_load_window_state;
            ALTER TABLE core.initial_load_windows ADD CONSTRAINT ck_initial_load_window_state
            """ + " " + Check);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE core.initial_load_windows DROP CONSTRAINT IF EXISTS ck_initial_load_window_state;
            ALTER TABLE core.initial_load_windows ADD CONSTRAINT ck_initial_load_window_state
            CHECK (
                "Id" = 1 AND "Version" >= 0 AND "UpdatedAtUtc" >= "CreatedAtUtc" AND
                (
                    ("Status" = 'not_opened' AND "Version" = 0 AND
                     "OpenedAtUtc" IS NULL AND "OpenedAuditEventId" IS NULL AND
                     "ClosedAtUtc" IS NULL AND "ClosedAuditEventId" IS NULL AND "LegalApprovalDigest" IS NULL)
                    OR
                    ("Status" = 'open' AND "Version" = 1 AND
                     "OpenedAtUtc" IS NOT NULL AND "OpenedAuditEventId" IS NOT NULL AND
                     "ClosedAtUtc" IS NULL AND "ClosedAuditEventId" IS NULL AND
                     "LegalApprovalDigest" IS NOT NULL AND "LegalApprovalDigest" ~ '^[a-f0-9]{64}$')
                    OR
                    ("Status" = 'closed' AND "Version" = 2 AND
                     "OpenedAtUtc" IS NOT NULL AND "OpenedAuditEventId" IS NOT NULL AND
                     "ClosedAtUtc" IS NOT NULL AND "ClosedAuditEventId" IS NOT NULL AND
                     "ClosedAtUtc" >= "OpenedAtUtc" AND "OpenedAuditEventId" <> "ClosedAuditEventId" AND
                     "LegalApprovalDigest" IS NOT NULL AND "LegalApprovalDigest" ~ '^[a-f0-9]{64}$')
                )
            );
            """);
}
