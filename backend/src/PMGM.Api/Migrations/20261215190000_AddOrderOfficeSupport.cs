using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

[DbContext(typeof(PmgmDbContext))]
[Migration("20261215190000_AddOrderOfficeSupport")]
public partial class AddOrderOfficeSupport : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>(name: "Reason", schema: "core", table: "office_assignments", maxLength: 500, nullable: true);
        m.AddColumn<string>(name: "SupportType", schema: "core", table: "office_assignments", maxLength: 20, nullable: true);
        m.AddColumn<string>(name: "SupportReference", schema: "core", table: "office_assignments", maxLength: 160, nullable: true);
        m.AddColumn<DateOnly>(name: "SupportDate", schema: "core", table: "office_assignments", nullable: true);
        m.AddColumn<string>(name: "SupportAuthority", schema: "core", table: "office_assignments", maxLength: 200, nullable: true);
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropColumn(name: "Reason", schema: "core", table: "office_assignments"); m.DropColumn(name: "SupportType", schema: "core", table: "office_assignments"); m.DropColumn(name: "SupportReference", schema: "core", table: "office_assignments"); m.DropColumn(name: "SupportDate", schema: "core", table: "office_assignments"); m.DropColumn(name: "SupportAuthority", schema: "core", table: "office_assignments");
    }
}
