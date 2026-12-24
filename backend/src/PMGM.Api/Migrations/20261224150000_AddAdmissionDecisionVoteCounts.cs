using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Modules.Admissions;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Conteos de votos del 3.er grado y balotas del balotaje en las decisiones de afiliación e incorporación. Columnas nulas; no toca datos existentes.</summary>
[DbContext(typeof(AdmissionsDbContext))]
[Migration("20261224150000_AddAdmissionDecisionVoteCounts")]
public sealed class AddAdmissionDecisionVoteCounts : Migration
{
    private static readonly string[] Columns = ["PresentVoters", "VotesInFavor", "VotesAgainst", "WhiteBallots", "BlackBallots"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var column in Columns)
            migrationBuilder.AddColumn<int>(name: column, schema: "core", table: "admission_decisions", type: "integer", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var column in Columns)
            migrationBuilder.DropColumn(name: column, schema: "core", table: "admission_decisions");
    }
}
