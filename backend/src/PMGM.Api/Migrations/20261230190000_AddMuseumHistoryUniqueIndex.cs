using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>La Historia del Museo es una sola página: un índice único parcial impide crear una segunda, incluso con altas simultáneas. Aditiva.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230190000_AddMuseumHistoryUniqueIndex")]
public sealed class AddMuseumHistoryUniqueIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(name: "UX_museum_entries_history", schema: "core", table: "museum_entries", column: "Kind", unique: true, filter: "\"Kind\" = 'museum_history'");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "UX_museum_entries_history", schema: "core", table: "museum_entries");
    }
}
