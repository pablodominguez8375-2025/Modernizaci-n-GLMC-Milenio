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
        m.AddColumn<string>("Reason", "core", "office_assignments", maxLength: 500, nullable: true);
        m.AddColumn<string>("SupportType", "core", "office_assignments", maxLength: 20, nullable: true);
        m.AddColumn<string>("SupportReference", "core", "office_assignments", maxLength: 160, nullable: true);
        m.AddColumn<DateOnly>("SupportDate", "core", "office_assignments", nullable: true);
        m.AddColumn<string>("SupportAuthority", "core", "office_assignments", maxLength: 200, nullable: true);
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropColumn("Reason", "core", "office_assignments"); m.DropColumn("SupportType", "core", "office_assignments"); m.DropColumn("SupportReference", "core", "office_assignments"); m.DropColumn("SupportDate", "core", "office_assignments"); m.DropColumn("SupportAuthority", "core", "office_assignments");
    }
}
