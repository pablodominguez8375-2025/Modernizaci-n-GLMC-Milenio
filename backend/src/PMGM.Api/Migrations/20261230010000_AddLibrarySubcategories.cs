using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Biblioteca Virtual: subcategorías de un nivel (columna ParentCode, nula para las categorías de primer nivel).</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230010000_AddLibrarySubcategories")]
public sealed class AddLibrarySubcategories : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ParentCode",
            schema: "core",
            table: "library_categories",
            type: "character varying(40)",
            maxLength: 40,
            nullable: true);
        migrationBuilder.CreateIndex(
            name: "IX_library_categories_ParentCode",
            schema: "core",
            table: "library_categories",
            column: "ParentCode");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_library_categories_ParentCode", schema: "core", table: "library_categories");
        migrationBuilder.DropColumn(name: "ParentCode", schema: "core", table: "library_categories");
    }
}
