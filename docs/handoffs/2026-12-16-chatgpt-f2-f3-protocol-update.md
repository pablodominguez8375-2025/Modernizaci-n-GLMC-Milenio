# Handoff — Fases 2 y 3: protocolo 2026

## Alcance

Actualización del PR #1226 conforme al Formulario de Solicitud de Ceremonias 2026 y al Protocolo de trámites ante la Gran Secretaría.

No se modificaron `CeremonyEndpoints.cs` ni `CeremoniesPage.tsx`.

## Implementado

- Nuevo expediente de protocolo para Aumento de Salario y Exaltación.
- Checklist visible de anexos: pagos del Taller, derecho de ceremonia, Fondo de Defunción, Hospitalidad, antecedentes/cédula y Decreto n.º 1719 cuando corresponda.
- Registro de anexos sin migración, usando `CeremonyValidation` existente.
- Vistos buenos separados de Gran Tesorería y Gran Hospitalaria; Régimen Interior continúa usando su flujo vigente.
- Resolución de `lodge_dispensation` por Gran Secretaría con estado `exception_approved` u `observed` y reducción máxima de 50 %.
- La emisión de `PlanchaKind.CeremonyAuthorization` queda bloqueada sin los tres vistos buenos, anexos obligatorios y visto bueno aprobado de Gran Maestría.
- La Plancha conserva código, auditoría y vínculo al expediente; no se convierte en Decreto.

## Contratos nuevos

- `GET /api/gran-secretaria/ceremonias/{requestId}/protocolo`
- `POST /api/gran-secretaria/ceremonias/{requestId}/anexos`
- `POST /api/gran-secretaria/ceremonias/{requestId}/vistos-buenos`
- `POST /api/gran-secretaria/ceremonias/{requestId}/dispensa`

## Coordinación pendiente

Cuando #1225 se fusione en `dev`, actualizar esta rama desde `dev`, resolver únicamente los conflictos de `pmgmApi.ts`, `helpGuides.ts` e `initial-load-budget.test.ts`, y verificar que la UI de la fase 1 consuma los contratos sin tocar los archivos reservados.


## Corrección posterior a revisión Claude

Se retiraron los endpoints duplicados de vistos buenos y dispensa; se reutilizan los flujos institucionales existentes y `/avance/dispensa`. Se habilitó el reenvío `observed → under_review` con auditoría `ceremony.request.resubmitted` y se agregó la UI de revisión e historial. La nacionalidad no existe aún en el modelo, por lo que Decreto n.º 1719 queda condicional para verificación explícita. La Tenida sigue vinculando Plancha por Taller, tipo y fecha, sin vínculo directo a hermano.
