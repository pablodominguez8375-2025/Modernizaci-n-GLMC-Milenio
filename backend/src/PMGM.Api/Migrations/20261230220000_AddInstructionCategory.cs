using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Categoría de cada instrucción del Taller. Solo agrega una columna nula: las instrucciones anteriores quedan sin categoría.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230220000_AddInstructionCategory")]
public sealed class AddInstructionCategory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AddColumn<string>(name: "Category", schema: "core", table: "lodge_instruction_sessions", type: "character varying(80)", maxLength: 80, nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(name: "Category", schema: "core", table: "lodge_instruction_sessions");
}
