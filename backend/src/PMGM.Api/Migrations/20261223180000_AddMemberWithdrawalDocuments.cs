using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Cartas adjuntas a los retiros (solicitud del Hermano y carta del Taller). Tabla nueva; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261223180000_AddMemberWithdrawalDocuments")]
public sealed class AddMemberWithdrawalDocuments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "member_withdrawal_documents",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WithdrawalRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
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
                table.PrimaryKey("PK_member_withdrawal_documents", x => x.Id);
                table.ForeignKey(
                    name: "FK_member_withdrawal_documents_member_withdrawal_requests_WithdrawalRequestId",
                    column: x => x.WithdrawalRequestId,
                    principalSchema: "core",
                    principalTable: "member_withdrawal_requests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_member_withdrawal_documents_WithdrawalRequestId_Kind",
            schema: "core",
            table: "member_withdrawal_documents",
            columns: new[] { "WithdrawalRequestId", "Kind" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "member_withdrawal_documents", schema: "core");
}
