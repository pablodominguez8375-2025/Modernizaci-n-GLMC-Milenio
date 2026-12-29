using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Museo de la Orden: noticias, personajes históricos y línea de tiempo, con grado mínimo y estado de publicación.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261229140000_AddMuseumEntries")]
public sealed class AddMuseumEntries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "museum_entries",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Body = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                Sources = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                BirthYear = table.Column<int>(type: "integer", nullable: true),
                DeathYear = table.Column<int>(type: "integer", nullable: true),
                EventYear = table.Column<int>(type: "integer", nullable: true),
                MinimumDegree = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NotifiedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_museum_entries", x => x.Id);
                table.CheckConstraint("CK_museum_entries_degree", "\"MinimumDegree\" BETWEEN 1 AND 3");
            });

        migrationBuilder.CreateIndex(
            name: "IX_museum_entries_Status_Kind_PublishedAtUtc",
            schema: "core",
            table: "museum_entries",
            columns: new[] { "Status", "Kind", "PublishedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "museum_entries", schema: "core");
    }
}
