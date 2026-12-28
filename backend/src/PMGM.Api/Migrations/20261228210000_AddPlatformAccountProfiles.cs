using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Nombre para mostrar y celular propios del Máster y de los Superusuarios (#1306). El correo sigue en Keycloak.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261228210000_AddPlatformAccountProfiles")]
public sealed class AddPlatformAccountProfiles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "platform_account_profiles",
            schema: "core",
            columns: table => new
            {
                Subject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                MobilePhone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => { table.PrimaryKey("PK_platform_account_profiles", x => x.Subject); });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "platform_account_profiles", schema: "core");
    }
}
