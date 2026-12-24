using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Archivos de los anexos del Protocolo 2026 por solicitud de ceremonia. Tabla nueva; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261223210000_AddCeremonyAnnexDocuments")]
public sealed class AddCeremonyAnnexDocuments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ceremony_annex_documents",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CeremonyRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                AnnexCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                ObjectKey = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                ContentType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UploadedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                UploadedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ceremony_annex_documents", x => x.Id);
                table.ForeignKey(
                    name: "FK_ceremony_annex_documents_ceremony_requests_CeremonyRequestId",
                    column: x => x.CeremonyRequestId,
                    principalSchema: "core",
                    principalTable: "ceremony_requests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_ceremony_annex_documents_CeremonyRequestId_AnnexCode",
            schema: "core",
            table: "ceremony_annex_documents",
            columns: new[] { "CeremonyRequestId", "AnnexCode" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "ceremony_annex_documents", schema: "core");
}
