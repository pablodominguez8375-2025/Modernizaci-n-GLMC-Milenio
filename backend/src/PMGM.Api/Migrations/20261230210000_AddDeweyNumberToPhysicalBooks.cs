using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Número de clasificación Dewey opcional de cada libro físico. Solo agrega una columna nula; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230210000_AddDeweyNumberToPhysicalBooks")]
public sealed class AddDeweyNumberToPhysicalBooks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AddColumn<string>(name: "DeweyNumber", schema: "core", table: "physical_books", type: "character varying(20)", maxLength: 20, nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(name: "DeweyNumber", schema: "core", table: "physical_books");
}
