using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(PmgmDbContext))]
[Migration("20261212100000_AddVisitorAttendance")]
public partial class AddVisitorAttendance : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AttendanceType",
            schema: "core",
            table: "lodge_attendance_records",
            type: "character varying(40)",
            maxLength: 40,
            nullable: false,
            defaultValue: "member");

        migrationBuilder.AddColumn<Guid>(
            name: "OriginOrganizationId",
            schema: "core",
            table: "lodge_attendance_records",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_lodge_attendance_records_MeetingId_AttendanceType_MemberId_RecordedAtUtc",
            schema: "core",
            table: "lodge_attendance_records",
            columns: new[] { "MeetingId", "AttendanceType", "MemberId", "RecordedAtUtc" });

        migrationBuilder.AddForeignKey(
            name: "FK_lodge_attendance_records_organizations_OriginOrganizationId",
            schema: "core",
            table: "lodge_attendance_records",
            column: "OriginOrganizationId",
            principalSchema: "core",
            principalTable: "organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        // La nueva columna pasa a formar parte de la huella de Talleres.
        // Reinstalar la guardia evita que un Taller retirado pueda recibir
        // asistencias de visitante mediante INSERT/UPDATE/DELETE.
        migrationBuilder.Sql("SELECT core.install_workshop_retired_guard();");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_lodge_attendance_records_organizations_OriginOrganizationId",
            schema: "core",
            table: "lodge_attendance_records");
        migrationBuilder.DropIndex(
            name: "IX_lodge_attendance_records_MeetingId_AttendanceType_MemberId_RecordedAtUtc",
            schema: "core",
            table: "lodge_attendance_records");
        migrationBuilder.DropColumn(name: "AttendanceType", schema: "core", table: "lodge_attendance_records");
        migrationBuilder.DropColumn(name: "OriginOrganizationId", schema: "core", table: "lodge_attendance_records");
    }
}