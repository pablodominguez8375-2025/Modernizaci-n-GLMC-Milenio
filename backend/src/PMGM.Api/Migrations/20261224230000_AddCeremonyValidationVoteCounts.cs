using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Conteo de la votación de la Cámara del Medio (2/3 de los Maestros asistentes) en el acuerdo del Taller de Aumento de Salario y Exaltación. Columnas nulas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261224230000_AddCeremonyValidationVoteCounts")]
public sealed class AddCeremonyValidationVoteCounts : Migration
{
    private static readonly string[] Columns = ["PresentVoters", "VotesInFavor", "VotesAgainst"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var column in Columns)
            migrationBuilder.AddColumn<int>(name: column, schema: "core", table: "ceremony_validations", type: "integer", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var column in Columns)
            migrationBuilder.DropColumn(name: column, schema: "core", table: "ceremony_validations");
    }
}
