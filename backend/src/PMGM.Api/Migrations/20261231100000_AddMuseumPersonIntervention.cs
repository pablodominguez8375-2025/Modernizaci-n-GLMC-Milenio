using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Intervención de las personas destacadas del Museo: año de término y descripción. Solo agrega dos columnas nulas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261231100000_AddMuseumPersonIntervention")]
public sealed class AddMuseumPersonIntervention : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "EventYearEnd", schema: "core", table: "museum_entries", type: "integer", nullable: true);
        migrationBuilder.AddColumn<string>(name: "EventNote", schema: "core", table: "museum_entries", type: "character varying(200)", maxLength: 200, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "EventNote", schema: "core", table: "museum_entries");
        migrationBuilder.DropColumn(name: "EventYearEnd", schema: "core", table: "museum_entries");
    }
}
