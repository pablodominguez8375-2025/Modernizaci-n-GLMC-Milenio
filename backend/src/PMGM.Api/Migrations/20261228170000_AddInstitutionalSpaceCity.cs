using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Ciudad de cada templo o sala: el Taller solo ve los espacios de su ciudad. Nullable: vacío = visible para todos.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261228170000_AddInstitutionalSpaceCity")]
public sealed class AddInstitutionalSpaceCity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "City", schema: "core", table: "institutional_spaces", type: "character varying(120)", maxLength: 120, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "City", schema: "core", table: "institutional_spaces");
    }
}
