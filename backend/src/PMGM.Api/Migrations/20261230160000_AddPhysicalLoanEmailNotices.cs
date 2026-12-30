using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

/// <summary>Parámetro de la Biblioteca física: enviar también por correo los avisos de préstamo (activo por defecto).</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230160000_AddPhysicalLoanEmailNotices")]
public sealed class AddPhysicalLoanEmailNotices : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AddColumn<bool>(name: "EmailNotices", schema: "core", table: "physical_loan_settings", type: "boolean", nullable: false, defaultValue: true);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(name: "EmailNotices", schema: "core", table: "physical_loan_settings");
}
