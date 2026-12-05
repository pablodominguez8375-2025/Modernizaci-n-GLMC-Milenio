using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(PmgmDbContext))]
[Migration("20261205010000_AddMemberRegistrationRequests")]
public partial class AddMemberRegistrationRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "member_registration_requests",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                FirstNames = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                LastNames = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Rut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                Grade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                MembershipType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EvidenceReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Resolution = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                RequestedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                DecidedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                CreatedMemberId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DecidedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_member_registration_requests", x => x.Id);
                table.ForeignKey(
                    name: "FK_member_registration_requests_organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalSchema: "core",
                    principalTable: "organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_member_registration_requests_OrganizationId_CreatedAtUtc",
            schema: "core",
            table: "member_registration_requests",
            columns: new[] { "OrganizationId", "CreatedAtUtc" });
        migrationBuilder.CreateIndex(
            name: "IX_member_registration_requests_OrganizationId_Rut",
            schema: "core",
            table: "member_registration_requests",
            columns: new[] { "OrganizationId", "Rut" },
            unique: true,
            filter: "\"Status\" = 'pending'");
        // Todo Taller retirado es de solo lectura: la tabla nueva debe quedar cubierta por la guardia (#1035).
        migrationBuilder.Sql("SELECT core.install_workshop_retired_guard();");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "member_registration_requests", schema: "core");
}
