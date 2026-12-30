using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Encabezados editables de módulos y portada opcional de los libros físicos. Solo agrega una tabla y columnas nulas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230180000_AddModuleBannersAndBookCovers")]
public sealed class AddModuleBannersAndBookCovers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "module_banners", schema: "core", columns: table => new
        {
            ModuleKey = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
            Paragraph = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
            ImageObjectKey = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
            ImageContentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
            ImageSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
            ImageAlt = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
            ImageVersion = table.Column<int>(type: "integer", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table => table.PrimaryKey("PK_module_banners", x => x.ModuleKey));

        migrationBuilder.AddColumn<string>(name: "CoverObjectKey", schema: "core", table: "physical_books", type: "character varying(300)", maxLength: 300, nullable: true);
        migrationBuilder.AddColumn<string>(name: "CoverContentType", schema: "core", table: "physical_books", type: "character varying(40)", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<string>(name: "CoverSha256", schema: "core", table: "physical_books", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>(name: "CoverAlt", schema: "core", table: "physical_books", type: "character varying(200)", maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<int>(name: "CoverVersion", schema: "core", table: "physical_books", type: "integer", nullable: false, defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "module_banners", schema: "core");
        foreach (var column in new[] { "CoverObjectKey", "CoverContentType", "CoverSha256", "CoverAlt", "CoverVersion" })
            migrationBuilder.DropColumn(name: column, schema: "core", table: "physical_books");
    }
}
