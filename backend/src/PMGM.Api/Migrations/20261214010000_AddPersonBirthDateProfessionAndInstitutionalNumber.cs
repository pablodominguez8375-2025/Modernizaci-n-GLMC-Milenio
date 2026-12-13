using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(PmgmDbContext))]
[Migration("20261214010000_AddPersonBirthDateProfessionAndInstitutionalNumber")]
public partial class AddPersonBirthDateProfessionAndInstitutionalNumber : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(name: "BirthDate", schema: "core", table: "people", type: "date", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Profession", schema: "core", table: "people", type: "character varying(160)", maxLength: 160, nullable: true);

        // Número institucional automático GLMCH-AAAA-NNNN (decisión del Sponsor, 13-dic-2026): correlativo por año
        // de registro en el sistema (hora de Chile), 4 dígitos. Un trigger lo asigna a cualquier Hermano nuevo que
        // llegue sin número (Carga inicial, admisión, ceremonias, secretaría) y el bloqueo consultivo evita repetidos.
        // Los Hermanos ya cargados sin número lo reciben aquí, en orden de creación.
        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION core.next_institutional_number(registration_year integer) RETURNS text AS $fn$
            DECLARE
                next_value integer;
            BEGIN
                PERFORM pg_advisory_xact_lock(7340001, registration_year);
                SELECT COALESCE(MAX(substring("InstitutionalNumber" FROM '^GLMCH-[0-9]{4}-([0-9]+)$')::integer), 0) + 1
                  INTO next_value
                  FROM core.members
                 WHERE "InstitutionalNumber" LIKE ('GLMCH-' || registration_year::text || '-%')
                   AND "InstitutionalNumber" ~ '^GLMCH-[0-9]{4}-[0-9]+$';
                RETURN 'GLMCH-' || registration_year::text || '-' || lpad(next_value::text, 4, '0');
            END
            $fn$ LANGUAGE plpgsql;

            CREATE OR REPLACE FUNCTION core.assign_institutional_number() RETURNS trigger AS $fn$
            BEGIN
                IF NEW."InstitutionalNumber" IS NULL OR btrim(NEW."InstitutionalNumber") = '' THEN
                    NEW."InstitutionalNumber" := core.next_institutional_number(
                        EXTRACT(YEAR FROM (COALESCE(NEW."CreatedAtUtc", now()) AT TIME ZONE 'America/Santiago'))::integer);
                END IF;
                RETURN NEW;
            END
            $fn$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_members_assign_institutional_number ON core.members;
            CREATE TRIGGER trg_members_assign_institutional_number
                BEFORE INSERT ON core.members
                FOR EACH ROW EXECUTE FUNCTION core.assign_institutional_number();

            DO $do$
            DECLARE
                r record;
            BEGIN
                FOR r IN SELECT "Id", "CreatedAtUtc" FROM core.members
                          WHERE "InstitutionalNumber" IS NULL OR btrim("InstitutionalNumber") = ''
                          ORDER BY "CreatedAtUtc", "Id"
                LOOP
                    UPDATE core.members
                       SET "InstitutionalNumber" = core.next_institutional_number(
                           EXTRACT(YEAR FROM (r."CreatedAtUtc" AT TIME ZONE 'America/Santiago'))::integer)
                     WHERE "Id" = r."Id";
                END LOOP;
            END
            $do$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_members_assign_institutional_number ON core.members;
            DROP FUNCTION IF EXISTS core.assign_institutional_number();
            DROP FUNCTION IF EXISTS core.next_institutional_number(integer);
            """);
        migrationBuilder.DropColumn(name: "BirthDate", schema: "core", table: "people");
        migrationBuilder.DropColumn(name: "Profession", schema: "core", table: "people");
    }
}
