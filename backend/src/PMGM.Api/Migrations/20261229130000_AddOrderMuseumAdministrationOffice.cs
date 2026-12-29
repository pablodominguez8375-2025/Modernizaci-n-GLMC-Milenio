using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Modules.Bootstrap;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>
/// Agrega al catálogo de cargos de la Orden el cargo «Administración de Museo» (alcance toda la Orden).
/// Idempotente: no duplica ni pisa un cargo que ya exista con ese código. Nombre, categoría y «principal» coinciden con la
/// semilla de BootstrapCodes para no producir una definición incompatible en la verificación de arranque.
/// </summary>
[DbContext(typeof(BootstrapDbContext))]
[Migration("20261229130000_AddOrderMuseumAdministrationOffice")]
public partial class AddOrderMuseumAdministrationOffice : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO core.office_definitions
                ("Id", "Code", "Name", "Category", "OrganizationType", "AliasesJson", "IsPrimary", "IsActive", "SortOrder", "CreatedAtUtc", "IsAdjunct")
            SELECT gen_random_uuid(), v.code, v.name, 'administrative', 'grand_lodge', NULL, false, true, v.sort_order, now(), false
            FROM (VALUES
            ('administracion_museo', 'Administración de Museo', 1115)
            ) AS v(code, name, sort_order)
            WHERE NOT EXISTS (SELECT 1 FROM core.office_definitions d WHERE d."Code" = v.code);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM core.office_definitions
            WHERE "Code" = 'administracion_museo' AND "OrganizationType" = 'grand_lodge';
            """);
    }
}
