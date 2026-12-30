using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>#1323 — Biblioteca física: ubicaciones, obras y ejemplares con número fijo. Solo agrega tablas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230130000_AddPhysicalLibrary")]
public sealed class AddPhysicalLibrary : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateSequence<int>(name: "physical_book_number_seq", schema: "core");

        migrationBuilder.CreateTable(name: "physical_library_places", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            NameKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            Active = table.Column<bool>(type: "boolean", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table => table.PrimaryKey("PK_physical_library_places", x => x.Id));

        migrationBuilder.CreateTable(name: "physical_books", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            Author = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            WorkKey = table.Column<string>(type: "character varying(420)", maxLength: 420, nullable: false),
            Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
            Isbn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
            Publisher = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
            PublicationYear = table.Column<int>(type: "integer", nullable: true),
            MinimumDegree = table.Column<int>(type: "integer", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_physical_books", x => x.Id);
            table.CheckConstraint("CK_physical_books_degree", "\"MinimumDegree\" BETWEEN 1 AND 3");
        });

        migrationBuilder.CreateTable(name: "physical_book_copies", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Number = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('core.physical_book_number_seq')"),
            BookId = table.Column<Guid>(type: "uuid", nullable: false),
            PlaceId = table.Column<Guid>(type: "uuid", nullable: false),
            Shelf = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
            Condition = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            Origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            AcquiredOn = table.Column<DateOnly>(type: "date", nullable: true),
            OriginReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
            Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            WithdrawnOn = table.Column<DateOnly>(type: "date", nullable: true),
            WithdrawalKind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
            WithdrawalNote = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            CreatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_physical_book_copies", x => x.Id);
            table.CheckConstraint("CK_physical_book_copies_withdrawal", "(\"Status\" = 'active' AND \"WithdrawnOn\" IS NULL) OR (\"Status\" = 'withdrawn' AND \"WithdrawnOn\" IS NOT NULL AND \"WithdrawalKind\" IS NOT NULL)");
            table.ForeignKey(name: "FK_physical_book_copies_physical_books_BookId", column: x => x.BookId, principalSchema: "core", principalTable: "physical_books", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey(name: "FK_physical_book_copies_physical_library_places_PlaceId", column: x => x.PlaceId, principalSchema: "core", principalTable: "physical_library_places", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateIndex(name: "IX_physical_library_places_NameKey", schema: "core", table: "physical_library_places", column: "NameKey", unique: true);
        migrationBuilder.CreateIndex(name: "IX_physical_books_WorkKey", schema: "core", table: "physical_books", column: "WorkKey", unique: true);
        migrationBuilder.CreateIndex(name: "IX_physical_book_copies_Number", schema: "core", table: "physical_book_copies", column: "Number", unique: true);
        migrationBuilder.CreateIndex(name: "IX_physical_book_copies_BookId_Status", schema: "core", table: "physical_book_copies", columns: new[] { "BookId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_physical_book_copies_PlaceId_Status", schema: "core", table: "physical_book_copies", columns: new[] { "PlaceId", "Status" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "physical_book_copies", schema: "core");
        migrationBuilder.DropTable(name: "physical_books", schema: "core");
        migrationBuilder.DropTable(name: "physical_library_places", schema: "core");
        migrationBuilder.DropSequence(name: "physical_book_number_seq", schema: "core");
    }
}
