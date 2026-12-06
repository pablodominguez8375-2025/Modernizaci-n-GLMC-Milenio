using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(CalendarDbContext))]
[Migration("20261205030000_AddCalendarAnnouncementRequests")]
public partial class AddCalendarAnnouncementRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "calendar_announcement_requests",
            schema: "core",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_calendar_announcement_requests", x => x.Id);
                table.ForeignKey(
                    name: "FK_calendar_announcement_requests_calendar_events_EventId",
                    column: x => x.EventId,
                    principalSchema: "core",
                    principalTable: "calendar_events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex(
            name: "IX_calendar_announcement_requests_EventId",
            schema: "core", table: "calendar_announcement_requests", column: "EventId", unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_calendar_announcement_requests_Status_NextAttemptAtUtc",
            schema: "core", table: "calendar_announcement_requests", columns: new[] { "Status", "NextAttemptAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "calendar_announcement_requests", schema: "core");
}
