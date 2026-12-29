using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Museo de la Orden: fotografías y documentos escaneados (PDF) de cada contenido, guardados en el almacén documental.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261229160000_AddMuseumFiles")]
public sealed class AddMuseumFiles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "museum_files",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Story = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                Credit = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                ObjectKey = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_museum_files", x => x.Id);
                table.ForeignKey(name: "FK_museum_files_museum_entries_EntryId", column: x => x.EntryId, principalSchema: "core", principalTable: "museum_entries", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(name: "IX_museum_files_EntryId_SortOrder", schema: "core", table: "museum_files", columns: new[] { "EntryId", "SortOrder" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "museum_files", schema: "core");
}
