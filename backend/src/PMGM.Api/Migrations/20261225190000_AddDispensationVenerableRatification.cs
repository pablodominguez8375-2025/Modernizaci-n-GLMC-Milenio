using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Ratificación del Venerable Maestro en la dispensa del Art. 3.4 (acuerdo a mano alzada de la Cámara del Medio). Columnas nulas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261225190000_AddDispensationVenerableRatification")]
public sealed class AddDispensationVenerableRatification : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "RatifiedBySubject", schema: "core", table: "advancement_dispensation_cases", type: "character varying(320)", maxLength: 320, nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "RatifiedAtUtc", schema: "core", table: "advancement_dispensation_cases", type: "timestamp with time zone", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "RatifiedAtUtc", schema: "core", table: "advancement_dispensation_cases");
        migrationBuilder.DropColumn(name: "RatifiedBySubject", schema: "core", table: "advancement_dispensation_cases");
    }
}
