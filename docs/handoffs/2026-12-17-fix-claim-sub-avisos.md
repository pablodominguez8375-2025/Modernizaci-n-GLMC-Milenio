# Handoff 2026-12-17 — Avisos da 403 a todos en QA (claim «sub»)

Agente: Claude. Rama: `claude/fix-sub-claim-avisos`.

## Causa (diagnóstico del Actualizador, QA 4394f8fe, 17-dic 14:52 CLT)
`GET /api/notifications/me` respondía 403 sin cuerpo (9 de 9). `GetMineAsync` y `MarkReadAsync` leían solo `FindFirstValue("sub")`; con JwtBearer el claim llega como `ClaimTypes.NameIdentifier` y el valor salía vacío. Catálogo dinámico vacío: el filtro de vistas no es la causa. Verificado en el código: el resto de los endpoints ya usa `sub ?? NameIdentifier`.

## Cambio
Usar `DynamicTreasuryAccess.Subject(user)` (`sub ?? NameIdentifier`) en: `NotificationEndpoints` (2), `LodgeTreasuryEndpoints` (9), `LodgeReceiptAdjustments`, `LodgeUnrecoveredDues`, `LodgeCouncilEndpoints`. En Tesorería, antes el actor se registraba como «unknown» en silencio.
Prueba nueva con un principal que solo tiene `NameIdentifier`.

## Estado
Sin migraciones ni cambios de infraestructura. Pendiente: CI exact-head, «fusiona #N» del Sponsor y actualización manual de QA por el Actualizador.
