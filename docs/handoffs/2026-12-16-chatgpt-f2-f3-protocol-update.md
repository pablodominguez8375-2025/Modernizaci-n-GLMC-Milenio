# Handoff — Fases 2 y 3: protocolo 2026

## Estado

PR #1226 permanece abierto y en borrador. HEAD de esta actualización: `705dd9bc217a94bd3ba57f1af609f61fdc57b29b`.

La rama se actualizó mediante merge con `dev` después de la fusión de la fase 1 (#1225, `e6f57a0e`). No se hizo rebase. El conflicto de `frontend/src/initial-load-budget.test.ts` conservó ambos aumentos y dejó la nota fechada.

## Implementado

- Se eliminó el endpoint duplicado `POST /vistos-buenos`; se reutilizan AuthorizeAsync, las validaciones congeladas y `GET .../matriz-habilitacion`.
- Se eliminó el endpoint duplicado `POST /dispensa`; la dispensa reglamentaria continúa en `/avance/dispensa`. La validación informativa `lodge_dispensation` de fase 1 no se resuelve aquí.
- Checklist visible de anexos del protocolo y estado de vistos buenos mediante la matriz existente.
- Registro de anexos con referencias a documentos del Taller, sin migración; queda bloqueado después de `authorized` o `completed`.
- Gran Secretaría puede verificar u observar los anexos mediante `POST .../anexos/verificar`; la emisión de la Plancha exige verificación aprobada, además de anexos completos.
- La emisión reutiliza la autorización institucional ya evaluada por `AuthorizeAsync`; no duplica la matriz de vistos buenos y solo agrega la compuerta de anexos.
- Se conserva la emisión de `PlanchaKind.CeremonyAuthorization` como Plancha separada de Decreto, con código, firmantes, auditoría y vínculo al expediente; la compuerta nueva solo agrega anexos y no duplica AuthorizeAsync.
- Gran Secretaría dispone de Observar, Solicitar antecedentes y Rechazar, con historial privado del expediente.
- Secretaría del Taller puede corregir y reenviar `observed → under_review`; se registra `ceremony.request.resubmitted` y se conserva el historial.
- Se agregó UI mínima en `CeremoniesPage.tsx` y contratos en `pmgmApi.ts`, sin alterar Iniciación, Afiliación ni Incorporación.
- Se agregaron pruebas HTTP de decisiones, permisos, historial y reenvío en `CeremonyReviewDecisionHttpTests`, registradas en `.github/backend-integration-shards.json`.
- La nacionalidad no existe aún en el modelo: Decreto n.º 1719 queda como limitación documentada para verificación explícita de Gran Secretaría.
- Fase 3 conserva la validación backend existente de Taller, tipo y fecha; el selector muestra el nombre del hermano. La Tenida no se vincula directamente a un hermano: dos ascensos del mismo tipo y fecha en un Taller siguen siendo indistinguibles sin una migración, que no se agregó.

## Privacidad y alcance

Gran Secretaría no recibe plancha de trabajo, acta completa, votaciones ni asistencia detallada. La Tenida remite solo datos básicos y Extracto PDF; el cierre sigue exigiendo Extracto y Plancha vigentes y compatibles.

## CI

La ejecución asociada al HEAD mostró pruebas unitarias backend verdes. Los jobs de integración, empaquetado frontend y QA no llegaron al código por fallos externos de Docker Hub (429/autenticación al descargar `postgres:17`, `node` y `nginx`) y por el laboratorio QA G4. Se reintentaron los jobs fallidos disponibles; debe confirmarse el estado final sobre el HEAD exacto antes de solicitar fusión.

## Coordinación

No se fusiona sin la instrucción literal del Sponsor: «fusiona #N».
