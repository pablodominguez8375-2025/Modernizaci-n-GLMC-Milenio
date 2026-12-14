using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Modules.Bootstrap;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>
/// Precarga los cargos de la Orden (Gran Logia) en el catálogo de cargos de una base ya instalada, según la Constitución y
/// Reglamento General: Gran Oficialidad (Art. 67) con adjuntos, Jefes de Departamento (Reglamento Art. 22.1) y Delegados.
/// Es idempotente: no duplica ni pisa un cargo que ya exista con ese código. Los cargos de Taller no se tocan.
/// </summary>
[DbContext(typeof(BootstrapDbContext))]
[Migration("20261214020000_SeedOrderOfficeDefinitions")]
public partial class SeedOrderOfficeDefinitions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO core.office_definitions
                ("Id", "Code", "Name", "Category", "OrganizationType", "AliasesJson", "IsPrimary", "IsActive", "SortOrder", "CreatedAtUtc", "IsAdjunct")
            SELECT gen_random_uuid(), v.code, v.name, v.category, 'grand_lodge', NULL, v.is_primary, true, v.sort_order, now(), v.is_adjunct
            FROM (VALUES
            ('grand_master', 'Gran Maestro', 'administrative', true, 1010, false),
            ('immediate_past_grand_master', 'Inmediato Ex Gran Maestro', 'administrative', true, 1020, false),
            ('grand_first_warden', 'Gran Primer Vigilante', 'administrative', true, 1030, false),
            ('grand_second_warden', 'Gran Segundo Vigilante', 'administrative', true, 1040, false),
            ('grand_orator', 'Gran Orador/a', 'administrative', true, 1050, false),
            ('grand_secretary', 'Gran Secretario/a', 'administrative', true, 1060, false),
            ('grand_secretary_deputy', 'Gran Secretario/a Adjunto/a', 'administrative', false, 1065, true),
            ('grand_treasurer', 'Gran Tesorero/a', 'administrative', true, 1070, false),
            ('grand_treasurer_deputy', 'Gran Tesorero/a Adjunto/a', 'administrative', false, 1075, true),
            ('grand_hospitalaria', 'Gran Hospitalario/a', 'administrative', true, 1080, false),
            ('grand_hospitalaria_deputy', 'Gran Hospitalario/a Adjunto/a', 'administrative', false, 1085, true),
            ('grand_archivist', 'Gran Archivero/a', 'administrative', false, 1090, false),
            ('grand_master_of_ceremonies', 'Gran Maestro de Ceremonias', 'ritual', false, 1130, false),
            ('grand_master_of_ceremonies_deputy', 'Gran Maestro de Ceremonias Adjunto', 'ritual', false, 1135, true),
            ('grand_first_deacon', 'Gran Primer Diácono', 'ritual', false, 1140, false),
            ('grand_second_deacon', 'Gran Segundo Diácono', 'ritual', false, 1150, false),
            ('grand_inner_guard', 'Gran Guarda Templo Interno', 'ritual', false, 1160, false),
            ('grand_outer_guard', 'Gran Guarda Templo Externo', 'ritual', false, 1170, false),
            ('grand_master_of_harmony', 'Gran Maestro de la Armonía', 'ritual', false, 1180, false),
            ('internal_affairs', 'Régimen Interior', 'administrative', true, 1210, false),
            ('instruction_department_head', 'Jefe/a del Departamento de Docencia Masónica', 'administrative', false, 1220, false),
            ('action_department_head', 'Jefe/a del Departamento de Acción Masónica', 'administrative', false, 1230, false),
            ('publications_department_head', 'Jefe/a del Departamento de Publicaciones', 'administrative', false, 1240, false),
            ('grand_chancellor', 'Gran Canciller (Relaciones Exteriores)', 'administrative', false, 1250, false),
            ('public_relations_department_head', 'Jefe/a del Departamento de Relaciones Públicas', 'administrative', false, 1260, false),
            ('legal_department_head', 'Jefe/a del Departamento Jurídico', 'administrative', false, 1270, false),
            ('regional_delegate', 'Delegado/a Regional o Especial del Gran Maestro', 'administrative', false, 1280, false)
            ) AS v(code, name, category, is_primary, sort_order, is_adjunct)
            WHERE NOT EXISTS (SELECT 1 FROM core.office_definitions d WHERE d."Code" = v.code);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM core.office_definitions
            WHERE "OrganizationType" = 'grand_lodge' AND "Code" IN ('grand_master', 'immediate_past_grand_master', 'grand_first_warden', 'grand_second_warden', 'grand_orator', 'grand_secretary', 'grand_secretary_deputy', 'grand_treasurer', 'grand_treasurer_deputy', 'grand_hospitalaria', 'grand_hospitalaria_deputy', 'grand_archivist', 'grand_master_of_ceremonies', 'grand_master_of_ceremonies_deputy', 'grand_first_deacon', 'grand_second_deacon', 'grand_inner_guard', 'grand_outer_guard', 'grand_master_of_harmony', 'internal_affairs', 'instruction_department_head', 'action_department_head', 'publications_department_head', 'grand_chancellor', 'public_relations_department_head', 'legal_department_head', 'regional_delegate');
            """);
    }
}
