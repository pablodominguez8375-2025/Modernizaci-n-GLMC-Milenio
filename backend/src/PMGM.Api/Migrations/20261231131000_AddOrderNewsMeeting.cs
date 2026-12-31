using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Evento presencial opcional de una novedad de Comunicaciones: inicio, término y lugar. Solo agrega tres columnas nulas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261231131000_AddOrderNewsMeeting")]
public sealed class AddOrderNewsMeeting : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(name: "MeetingStartsAtUtc", schema: "core", table: "museum_entries", type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "MeetingEndsAtUtc", schema: "core", table: "museum_entries", type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<string>(name: "MeetingPlace", schema: "core", table: "museum_entries", type: "character varying(200)", maxLength: 200, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var column in new[] { "MeetingStartsAtUtc", "MeetingEndsAtUtc", "MeetingPlace" })
            migrationBuilder.DropColumn(name: column, schema: "core", table: "museum_entries");
    }
}
