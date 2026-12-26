# Handoff · Circuito de Iniciación con seguimiento real (26-12-2026)

Agente: claude. Decisión del Sponsor: reemplazar el simulador por un seguimiento real por insinuado.

## Problema
`InitiationCircuitPage` era una simulación con datos fijos (expediente `INI-DEMO-2026-001`, persona y Taller demostrativos, 14 etapas en localStorage). Aparecía también en QA porque el menú solo depende de permisos. El título del encabezado era oscuro sobre azul.

## Cambio (solo frontend, sin migración ni endpoints nuevos)
- La pantalla lista los insinuados que el usuario puede ver (`getGrandSecretariatQueue`; si no tiene permiso, `getWorkshopQueue`) y, para el elegido, lee `getWorkflow` (deliberación, entrevistas, 3.er grado, balotaje, solicitud, publicación) y su solicitud en `getCeremonyReviewQueue` (Régimen Interior, Tesorería, Hospitalaria, Gran Maestría, estado).
- `buildCircuitStages` calcula las 14 etapas; una etapa observada o rechazada detiene el avance; la primera pendiente queda «en curso». La publicación cuenta días corridos desde su inicio.
- Es solo seguimiento: registrar etapas se hace en el expediente («Insinuaciones e Iniciación»).
- Demo y sistema real usan el mismo componente y las mismas llamadas (la demo usa los mocks de las mismas APIs).
- Corregido el contraste del título del encabezado.
- Ficha de ayuda `seguimiento-circuito-iniciacion`.

## Pruebas
`InitiationCircuitPage.test.tsx` (etapas, publicación, observada/rechazada, departamentos, sin expediente ficticio). tsc, lint y vitest completos en verde.

## Pendiente
Que el Sponsor revise la pantalla en Pages y en QA tras el próximo corte.
