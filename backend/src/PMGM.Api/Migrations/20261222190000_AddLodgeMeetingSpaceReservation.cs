using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>
/// Tenida con horario y templo reservado: inicio/término (UTC), templo elegido y reserva automática asociada.
/// Todo nullable: las Tenidas anteriores conservan solo su fecha y el lugar escrito.
/// </summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261222190000_AddLodgeMeetingSpaceReservation")]
public sealed class AddLodgeMeetingSpaceReservation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(name: "StartsAtUtc", schema: "core", table: "lodge_meetings",
            type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "EndsAtUtc", schema: "core", table: "lodge_meetings",
            type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "SpaceId", schema: "core", table: "lodge_meetings",
            type: "uuid", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "SpaceReservationId", schema: "core", table: "lodge_meetings",
            type: "uuid", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_lodge_meetings_SpaceReservationId", schema: "core", table: "lodge_meetings",
            column: "SpaceReservationId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_lodge_meetings_SpaceReservationId", schema: "core", table: "lodge_meetings");
        foreach (var column in new[] { "StartsAtUtc", "EndsAtUtc", "SpaceId", "SpaceReservationId" })
            migrationBuilder.DropColumn(name: column, schema: "core", table: "lodge_meetings");
    }
}
