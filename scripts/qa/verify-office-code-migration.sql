-- Verificación posterior a 20261214100000_MigrateOfficeCodesToSpanish.
-- SOLO LECTURA: no muta datos. Ejecutar con: psql -v ON_ERROR_STOP=1 -f <este archivo>
-- Devuelve únicamente conteos (sin nombres, RUT ni correos).
-- La lista de códigos antiguos (45) debe coincidir EXACTAMENTE con el mapa de la migración;
-- lo comprueba la prueba OfficeCodeMigrationVerificationScriptTests.
\set ON_ERROR_STOP on
BEGIN READ ONLY;

DO $$
DECLARE
  old_ops bigint;
  old_treasury bigint := 0;
  old_defs bigint;
  -- LISTA CÓDIGOS ANTIGUOS (debe coincidir con la migración)
  old_codes text[] := ARRAY[
    'action_department_head',
    'first_deacon',
    'first_warden',
    'grand_archivist',
    'grand_chancellor',
    'grand_first_deacon',
    'grand_first_warden',
    'grand_hospitalaria',
    'grand_hospitalaria_deputy',
    'grand_inner_guard',
    'grand_master',
    'grand_master_of_ceremonies',
    'grand_master_of_ceremonies_deputy',
    'grand_master_of_harmony',
    'grand_orator',
    'grand_outer_guard',
    'grand_second_deacon',
    'grand_second_warden',
    'grand_secretary',
    'grand_secretary_deputy',
    'grand_treasurer',
    'grand_treasurer_deputy',
    'hospitalaria',
    'hospitalaria_deputy',
    'immediate_past_grand_master',
    'immediate_past_master',
    'inner_guard',
    'instruction_department_head',
    'internal_affairs',
    'legal_department_head',
    'master_of_ceremonies',
    'master_of_harmony',
    'orator',
    'outer_guard',
    'public_relations_department_head',
    'publications_department_head',
    'regional_delegate',
    'second_deacon',
    'second_warden',
    'secretary',
    'secretary_deputy',
    'treasurer',
    'treasurer_deputy',
    'venerable_master',
    'worshipful_master'
  ];
BEGIN
  SELECT count(*) INTO old_ops FROM (
    SELECT "OfficeType" AS code FROM core.office_assignments
    UNION ALL SELECT "OfficeType" FROM core.historical_member_intake_offices
    UNION ALL SELECT "OfficeType" FROM core.member_history_proposal_items
  ) x WHERE x.code = ANY (old_codes);
  IF old_ops <> 0 THEN
    RAISE EXCEPTION 'quedaron % códigos ingleses en tablas operativas', old_ops;
  END IF;

  IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'core'
             AND table_name = 'treasury_monthly_statements' AND column_name = 'OfficeCodeAtCutoff') THEN
    EXECUTE $q$
      SELECT count(*) FROM core.treasury_monthly_statements t
      WHERE t."OfficeCodeAtCutoff" IS NOT NULL
        AND EXISTS (SELECT 1 FROM unnest($1) AS o(code)
                    WHERE '|' || t."OfficeCodeAtCutoff" || '|' LIKE '%|' || o.code || '|%')
    $q$ INTO old_treasury USING old_codes;
    IF old_treasury <> 0 THEN
      RAISE EXCEPTION 'quedaron % cierres de Tesorería con códigos ingleses', old_treasury;
    END IF;
  END IF;

  SELECT count(*) INTO old_defs FROM core.office_definitions d
  WHERE d."Code" = ANY (old_codes);
  IF old_defs <> 0 THEN
    RAISE EXCEPTION 'quedaron % definiciones de cargo con código inglés como código principal (solo deben ser alias)', old_defs;
  END IF;
END $$;

SELECT 'OK: sin códigos ingleses en tablas operativas, Tesorería ni definiciones' AS resultado;

SELECT 'office_assignments' AS table_name, "OfficeType" AS code, count(*) AS rows
FROM core.office_assignments GROUP BY "OfficeType" ORDER BY "OfficeType";
SELECT 'historical_member_intake_offices' AS table_name, "OfficeType" AS code, count(*) AS rows
FROM core.historical_member_intake_offices GROUP BY "OfficeType" ORDER BY "OfficeType";
SELECT 'member_history_proposal_items' AS table_name, "OfficeType" AS code, count(*) AS rows
FROM core.member_history_proposal_items GROUP BY "OfficeType" ORDER BY "OfficeType";
SELECT 'office_definitions' AS table_name, "Code" AS code, count(*) AS rows
FROM core.office_definitions GROUP BY "Code" ORDER BY "Code";

ROLLBACK;
