# Evidencia QA — migración de códigos de cargos al español

## Alcance

Migración: `20261214100000_MigrateOfficeCodesToSpanish`.

La migración normaliza los códigos persistidos de cargos a español latino y conserva los códigos ingleses únicamente como alias de lectura/importación en `core.office_definitions.AliasesJson`. No modifica roles técnicos OIDC/Keycloak.

## Criterio de aceptación

1. Crear un respaldo PostgreSQL antes de aplicar la migración.
2. Aplicar la migración sobre una base que contenga códigos ingleses en asignaciones, historial, propuestas y, cuando exista, cortes de Tesorería.
3. Verificar que las tablas operativas no contienen códigos ingleses y que los conteos por cargo se conservan.
4. Restaurar el respaldo en una base aislada.
5. Reaplicar la migración y comparar conteos y códigos canónicos con el resultado de la primera ejecución.

## Procedimiento reproducible

```bash
pg_dump --format=custom --file=before-office-code-migration.dump "$DATABASE_URL"
dotnet ef database update 20261214100000_MigrateOfficeCodesToSpanish \
  --project backend/src/PMGM.Api/PMGM.Api.csproj
psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f scripts/qa/verify-office-code-migration.sql
createdb pmgm_office_restore_check
pg_restore --clean --if-exists --no-owner --dbname=pmgm_office_restore_check before-office-code-migration.dump
DATABASE_URL="$RESTORE_DATABASE_URL" dotnet ef database update 20261214100000_MigrateOfficeCodesToSpanish \
  --project backend/src/PMGM.Api/PMGM.Api.csproj
psql "$RESTORE_DATABASE_URL" -v ON_ERROR_STOP=1 -f scripts/qa/verify-office-code-migration.sql
```

La evidencia de ejecución debe adjuntarse al comentario de cierre del PR #1192 con fecha, versión, hashes de los respaldos y resultado `PASS`. No se deben incluir credenciales ni datos personales.

## Sin vuelta atrás automática (intencional)

La migración `20261214100000_MigrateOfficeCodesToSpanish` deja `Down` vacío a propósito: tras migrar, los datos nuevos usan códigos en español y una reversión ciega rompería la trazabilidad. En QA la única forma de volver atrás es **restaurar el respaldo** tomado antes de migrar (ver arriba). El script `verify-office-code-migration.sql` es de solo lectura (`BEGIN READ ONLY`), revisa los 45 códigos antiguos del mapa de la migración en tablas operativas, `OfficeCodeAtCutoff` de Tesorería y `office_definitions` (donde los códigos antiguos solo pueden existir como alias), y la prueba `OfficeCodeMigrationVerificationScriptTests` impide que ambas listas se desalineen.
