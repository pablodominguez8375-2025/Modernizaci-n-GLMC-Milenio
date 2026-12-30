using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Ciudades a cargo de cada Delegado Regional. Solo agrega una tabla; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230200000_AddRegionalDelegateCities")]
public sealed class AddRegionalDelegateCities : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "regional_delegate_cities", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            OfficeAssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
            City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            CityKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            AssignedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            AssignedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_regional_delegate_cities", x => x.Id);
            table.ForeignKey(name: "FK_regional_delegate_cities_office_assignments", column: x => x.OfficeAssignmentId, principalSchema: "core", principalTable: "office_assignments", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateIndex(name: "UX_regional_delegate_cities_office_city", schema: "core", table: "regional_delegate_cities", columns: new[] { "OfficeAssignmentId", "CityKey" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "regional_delegate_cities", schema: "core");
}
