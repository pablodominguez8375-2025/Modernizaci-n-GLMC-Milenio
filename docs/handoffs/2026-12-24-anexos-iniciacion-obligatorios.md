# Handoff — Anexos de la Plancha de iniciación obligatorios (24-dic-2026)

Agente: Claude (chat «Desarrollo»). Decisión del Sponsor (24-dic 15:40): «Sí, obligatorios».

## Cambio
- `CeremonyEligibilityPolicy.Evaluate` recibe `missingInitiationAnnexes`; si no es null y la ceremonia es Iniciación agrega el requisito `anexos_iniciacion` (Observada con la lista de faltantes; Aprobada si no falta ninguno). Observada es corregible: no cierra el expediente.
- `CeremonyEndpoints.BuildEligibilityContextAsync` calcula los faltantes: anexos con `Required` del Protocolo (según país/oriente del Taller) que no tengan archivo subido ni registro `Present`. Aplica a `GET /elegibilidad` y `POST /autorizar`.
- `CeremonyEligibilityService` (bandeja de servicio) no se tocó: sin dato de anexos conserva el comportamiento anterior.
- Demo: requisito `anexos_iniciacion` en las iniciaciones de ejemplo; ficha «documentos-solicitud-iniciacion» actualizada.
- Tests: `CeremonyEligibilityInitiationAnnexesTests` (3) y `CandidatePublicationEvidenceHttpTests` (conflicto sin anexos, OK con anexos).

## Pendiente / no incluido
- Afiliación e incorporación aún sin anexos (decisión pendiente).
- Tests de integración se validan en CI (requieren PostgreSQL).
