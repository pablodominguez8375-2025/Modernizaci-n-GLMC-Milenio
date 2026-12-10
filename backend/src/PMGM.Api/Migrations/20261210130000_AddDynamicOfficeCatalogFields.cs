using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Modules.Bootstrap;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(BootstrapDbContext))]
[Migration("20261210130000_AddDynamicOfficeCatalogFields")]
public partial class AddDynamicOfficeCatalogFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "Description", schema: "core", table: "office_definitions", type: "character varying(1200)", maxLength: 1200, nullable: true);
        migrationBuilder.AddColumn<bool>(name: "IsAdjunct", schema: "core", table: "office_definitions", type: "boolean", nullable: false, defaultValue: false);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Description", schema: "core", table: "office_definitions");
        migrationBuilder.DropColumn(name: "IsAdjunct", schema: "core", table: "office_definitions");
    }
}
