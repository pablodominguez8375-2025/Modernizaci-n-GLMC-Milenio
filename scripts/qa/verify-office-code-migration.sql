-- Verificación posterior a 20261214100000_MigrateOfficeCodesToSpanish.
-- No muta datos. Ejecutar con ON_ERROR_STOP=1.
DO $$
DECLARE
  old_count bigint;
BEGIN
  SELECT count(*) INTO old_count
  FROM (
    SELECT "OfficeType" AS code FROM core.office_assignments
    UNION ALL SELECT "OfficeType" FROM core.historical_member_intake_offices
    UNION ALL SELECT "OfficeType" FROM core.member_history_proposal_items
  ) x
  WHERE code IN ('worshipful_master','venerable_master','immediate_past_master','first_warden',
    'second_warden','orator','secretary','master_of_ceremonies','grand_master','grand_secretary',
    'grand_first_warden','grand_second_warden','grand_orator','grand_archivist');
  IF old_count <> 0 THEN
    RAISE EXCEPTION 'quedaron % códigos ingleses en tablas operativas', old_count;
  END IF;
END $$;

SELECT 'office_assignments' AS table_name, "OfficeType" AS code, count(*) AS rows
FROM core.office_assignments GROUP BY "OfficeType" ORDER BY "OfficeType";
SELECT 'historical_member_intake_offices' AS table_name, "OfficeType" AS code, count(*) AS rows
FROM core.historical_member_intake_offices GROUP BY "OfficeType" ORDER BY "OfficeType";
SELECT 'member_history_proposal_items' AS table_name, "OfficeType" AS code, count(*) AS rows
FROM core.member_history_proposal_items GROUP BY "OfficeType" ORDER BY "OfficeType";
