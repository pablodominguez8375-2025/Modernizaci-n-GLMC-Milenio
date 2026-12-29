using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Museo: ubicación de la fotografía principal respecto del texto (arriba, izquierda o derecha).</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261229190000_AddMuseumImagePlacement")]
public sealed class AddMuseumImagePlacement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ImagePlacement",
            schema: "core",
            table: "museum_entries",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "top");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ImagePlacement",
            schema: "core",
            table: "museum_entries");
    }
}
