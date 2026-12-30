using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>#1323 — Biblioteca física, parte 2: pedidos, préstamos y parámetros. Solo agrega tablas; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230150000_AddPhysicalLoans")]
public sealed class AddPhysicalLoans : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "physical_loan_settings", schema: "core", columns: table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false),
            LoanDays = table.Column<int>(type: "integer", nullable: false),
            RenewalDays = table.Column<int>(type: "integer", nullable: false),
            MaxRenewals = table.Column<int>(type: "integer", nullable: false),
            MaxLoans = table.Column<int>(type: "integer", nullable: false),
            NoticeDaysBefore = table.Column<int>(type: "integer", nullable: false),
            HoldDays = table.Column<int>(type: "integer", nullable: false),
            BlockWhenOverdue = table.Column<bool>(type: "boolean", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_physical_loan_settings", x => x.Id);
            table.CheckConstraint("CK_physical_loan_settings_single", "\"Id\" = 1");
        });

        migrationBuilder.CreateTable(name: "physical_book_loans", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            MemberId = table.Column<Guid>(type: "uuid", nullable: false),
            BookId = table.Column<Guid>(type: "uuid", nullable: false),
            PlaceId = table.Column<Guid>(type: "uuid", nullable: false),
            CopyId = table.Column<Guid>(type: "uuid", nullable: true),
            Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            PickupBy = table.Column<DateOnly>(type: "date", nullable: true),
            LoanedOn = table.Column<DateOnly>(type: "date", nullable: true),
            DueOn = table.Column<DateOnly>(type: "date", nullable: true),
            ReturnedOn = table.Column<DateOnly>(type: "date", nullable: true),
            Renewals = table.Column<int>(type: "integer", nullable: false),
            CancelledBy = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_physical_book_loans", x => x.Id);
            table.CheckConstraint("CK_physical_book_loans_state", "\"Status\" IN ('requested','cancelled') OR (\"Status\" = 'ready' AND \"CopyId\" IS NOT NULL AND \"PickupBy\" IS NOT NULL) OR (\"Status\" IN ('active','returned') AND \"CopyId\" IS NOT NULL AND \"LoanedOn\" IS NOT NULL AND \"DueOn\" IS NOT NULL)");
            table.ForeignKey(name: "FK_physical_book_loans_members_MemberId", column: x => x.MemberId, principalSchema: "core", principalTable: "members", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey(name: "FK_physical_book_loans_physical_books_BookId", column: x => x.BookId, principalSchema: "core", principalTable: "physical_books", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey(name: "FK_physical_book_loans_physical_library_places_PlaceId", column: x => x.PlaceId, principalSchema: "core", principalTable: "physical_library_places", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey(name: "FK_physical_book_loans_physical_book_copies_CopyId", column: x => x.CopyId, principalSchema: "core", principalTable: "physical_book_copies", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        });

        // Un ejemplar no puede estar prestado o apartado dos veces, ni un Hermano tener dos veces el mismo libro abierto.
        migrationBuilder.CreateIndex(name: "UX_physical_book_loans_open_copy", schema: "core", table: "physical_book_loans", column: "CopyId", unique: true, filter: "\"Status\" IN ('ready','active')");
        migrationBuilder.CreateIndex(name: "UX_physical_book_loans_open_member_book", schema: "core", table: "physical_book_loans", columns: new[] { "MemberId", "BookId" }, unique: true, filter: "\"Status\" IN ('requested','ready','active')");
        migrationBuilder.CreateIndex(name: "IX_physical_book_loans_Status_DueOn", schema: "core", table: "physical_book_loans", columns: new[] { "Status", "DueOn" });
        migrationBuilder.CreateIndex(name: "IX_physical_book_loans_BookId_Status", schema: "core", table: "physical_book_loans", columns: new[] { "BookId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_physical_book_loans_PlaceId", schema: "core", table: "physical_book_loans", column: "PlaceId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "physical_book_loans", schema: "core");
        migrationBuilder.DropTable(name: "physical_loan_settings", schema: "core");
    }
}
