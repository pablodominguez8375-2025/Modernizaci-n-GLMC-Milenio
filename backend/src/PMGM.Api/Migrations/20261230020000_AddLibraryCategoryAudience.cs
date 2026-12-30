using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Biblioteca Virtual: audiencia por cargo de las categorías (nula = la ven todos).</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230020000_AddLibraryCategoryAudience")]
public sealed class AddLibraryCategoryAudience : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AudienceRoles",
            schema: "core",
            table: "library_categories",
            type: "character varying(900)",
            maxLength: 900,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "AudienceRoles", schema: "core", table: "library_categories");
    }
}
