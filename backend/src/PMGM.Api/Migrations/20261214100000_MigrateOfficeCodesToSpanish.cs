using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Modules.Bootstrap;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>
/// Normaliza los códigos institucionales de cargos al catálogo español latino.
/// Los nombres de roles OIDC no se modifican. Los códigos antiguos permanecen como
/// alias en office_definitions para permitir una transición de lectura/importación.
/// </summary>
[DbContext(typeof(BootstrapDbContext))]
[Migration("20261214100000_MigrateOfficeCodesToSpanish")]
public partial class MigrateOfficeCodesToSpanish : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TEMP TABLE _office_code_map (old_code text PRIMARY KEY, new_code text NOT NULL) ON COMMIT DROP;
            INSERT INTO _office_code_map (old_code, new_code) VALUES
            ('worshipful_master','venerable_maestro'), ('venerable_master','venerable_maestro'),
            ('immediate_past_master','inmediato_ex_venerable_maestro'), ('first_warden','primer_vigilante'),
            ('second_warden','segundo_vigilante'), ('orator','orador'), ('secretary','secretario'),
            ('hospitalaria','hospitalario'), ('treasurer','tesorero'), ('first_deacon','primer_diacono'),
            ('second_deacon','segundo_diacono'), ('master_of_ceremonies','maestro_de_ceremonias'),
            ('inner_guard','guarda_templo_interno'), ('outer_guard','guarda_templo_externo'),
            ('master_of_harmony','maestro_de_armonia'), ('treasurer_deputy','tesorero_adjunto'),
            ('secretary_deputy','secretario_adjunto'), ('hospitalaria_deputy','hospitalario_adjunto'),
            ('grand_master','gran_maestro'), ('immediate_past_grand_master','inmediato_ex_gran_maestro'),
            ('grand_first_warden','gran_primer_vigilante'), ('grand_second_warden','gran_segundo_vigilante'),
            ('grand_orator','gran_orador'), ('grand_secretary','gran_secretario'),
            ('grand_secretary_deputy','gran_secretario_adjunto'), ('grand_treasurer','gran_tesorero'),
            ('grand_treasurer_deputy','gran_tesorero_adjunto'), ('grand_hospitalaria','gran_hospitalario'),
            ('grand_hospitalaria_deputy','gran_hospitalario_adjunto'), ('grand_archivist','gran_archivero'),
            ('grand_master_of_ceremonies','gran_maestro_de_ceremonias'),
            ('grand_master_of_ceremonies_deputy','gran_maestro_de_ceremonias_adjunto'),
            ('grand_first_deacon','gran_primer_diacono'), ('grand_second_deacon','gran_segundo_diacono'),
            ('grand_inner_guard','gran_guarda_templo_interno'), ('grand_outer_guard','gran_guarda_templo_externo'),
            ('grand_master_of_harmony','gran_maestro_de_armonia'), ('internal_affairs','regimen_interior'),
            ('instruction_department_head','jefatura_departamento_docencia'),
            ('action_department_head','jefatura_departamento_accion'),
            ('publications_department_head','jefatura_departamento_publicaciones'),
            ('grand_chancellor','gran_canciller'),
            ('public_relations_department_head','jefatura_departamento_relaciones_publicas'),
            ('legal_department_head','jefatura_departamento_juridico'), ('regional_delegate','delegado_regional');

            UPDATE core.office_assignments a SET "OfficeType" = m.new_code
            FROM _office_code_map m WHERE a."OfficeType" = m.old_code;
            UPDATE core.historical_member_intake_offices a SET "OfficeType" = m.new_code
            FROM _office_code_map m WHERE a."OfficeType" = m.old_code;
            UPDATE core.member_history_proposal_items a SET "OfficeType" = m.new_code
            FROM _office_code_map m WHERE a."OfficeType" = m.old_code;

            -- Algunas instalaciones históricas no tienen todavía esta columna.
            -- Se ejecuta dinámicamente para que PostgreSQL no analice una referencia
            -- inexistente y la migración siga siendo compatible con ellas.
            DO $block$
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'core'
                      AND table_name = 'treasury_monthly_statements'
                      AND column_name = 'OfficeCodeAtCutoff'
                ) THEN
                    EXECUTE $sql$
                    UPDATE core.treasury_monthly_statements t
                    SET "OfficeCodeAtCutoff" = (
                        SELECT string_agg(COALESCE(m.new_code, trim(parts.x)), '|' ORDER BY parts.ord)
                        FROM unnest(string_to_array(t."OfficeCodeAtCutoff", '|')) WITH ORDINALITY AS parts(x, ord)
                        LEFT JOIN _office_code_map m ON m.old_code = trim(parts.x))
                    WHERE t."OfficeCodeAtCutoff" IS NOT NULL
                      AND EXISTS (
                          SELECT 1 FROM _office_code_map m
                          WHERE '|' || t."OfficeCodeAtCutoff" || '|' LIKE '%|' || m.old_code || '|%'
                      )
                    $sql$;
                END IF;
            END
            $block$;

            UPDATE core.office_definitions d SET "Code" = m.new_code
            FROM _office_code_map m
            WHERE d."Code" = m.old_code
              AND NOT EXISTS (SELECT 1 FROM core.office_definitions c WHERE c."Code" = m.new_code);
            DELETE FROM core.office_definitions d
            USING _office_code_map m
            WHERE d."Code" = m.old_code
              AND EXISTS (SELECT 1 FROM core.office_definitions c WHERE c."Code" = m.new_code);

            UPDATE core.office_definitions d
            SET "AliasesJson" = COALESCE(d."AliasesJson", '[]'::jsonb) || (
                SELECT jsonb_agg(to_jsonb(m.old_code) ORDER BY m.old_code)
                FROM _office_code_map m WHERE m.new_code = d."Code")
            WHERE EXISTS (SELECT 1 FROM _office_code_map m WHERE m.new_code = d."Code");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // No se revierte automáticamente: los datos nuevos pueden usar los códigos
        // españoles y una reversión ciega rompería la trazabilidad histórica.
    }
}
