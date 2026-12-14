using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(PmgmDbContext))]
[Migration("20261214160000_AddLodgeInventoryItems")]
public partial class AddLodgeInventoryItems : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "lodge_inventory_items",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Quantity = table.Column<int>(type: "integer", nullable: false),
                Condition = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                AcquisitionKind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                AcquiredOn = table.Column<DateOnly>(type: "date", nullable: true),
                EvidenceReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                DisposedOn = table.Column<DateOnly>(type: "date", nullable: true),
                DisposalKind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                DisposalNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_lodge_inventory_items", x => x.Id);
                table.ForeignKey(
                    name: "FK_lodge_inventory_items_organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalSchema: "core",
                    principalTable: "organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_lodge_inventory_items_quantity", "\"Quantity\" >= 1");
                table.CheckConstraint("CK_lodge_inventory_items_status", "\"Status\" IN ('active','disposed')");
            });
        migrationBuilder.CreateIndex(
            name: "IX_lodge_inventory_items_OrganizationId_Status",
            schema: "core",
            table: "lodge_inventory_items",
            columns: new[] { "OrganizationId", "Status" });
        // Todo Taller retirado es de solo lectura: la tabla nueva debe quedar cubierta por la guardia (#1035).
        migrationBuilder.Sql("SELECT core.install_workshop_retired_guard();");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "lodge_inventory_items", schema: "core");
}
