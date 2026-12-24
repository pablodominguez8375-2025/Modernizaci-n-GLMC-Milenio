# Handoff — Revisión por departamento, fase 3: pantalla (24-dic-2026)

Agente: Claude (chat «Desarrollo»). Decisión del Sponsor: Régimen Interior, Tesorería y Hospitalaria ven y descargan los anexos desde Ceremonias.

## Cambio
- Bandeja (`CeremonyReviewQueueEndpoints`): nuevas acciones `canReviewTreasury` / `canReviewHospitalaria` (Gran Tesorería/Hospitalaria + Admin Gran Logia).
- Corrección de coherencia: la bandeja ahora evalúa la elegibilidad con los mismos insumos que `POST /autorizar` (anexos obligatorios de iniciación — #1271 — y decisión vigente de Tesorería/Hospitalaria — #1272). Antes la bandeja podía mostrar «Autorizar» habilitado y el POST bloquear. Regla compartida en `CeremonyInitiationAnnexes`.
- `CeremoniesPage`: panel de anexos de solo lectura con descarga (para Régimen Interior, Tesorería, Hospitalaria y quien autoriza) y formulario «Revisión de Gran Tesorería/Hospitalaria» (validar / pedir corrección / rechazar y devolver al Taller, motivo obligatorio).
- `CeremonyAnnexesSection`: prop `readOnly`.
- Demo con paridad: `recordCeremonyDepartmentReview` simulado (corrección → solicitud Observada).
- Ficha de ayuda `revision-departamento-ceremonias` (novedad).
- Tests: vitest (2 nuevos), unitarios `CeremonyInitiationAnnexesHelperTests`.

## Pendiente
- Hacer obligatoria la decisión de Tesorería/Hospitalaria (hoy opcional, para no bloquear mientras no haya costumbre de uso).
- Aviso de «solicitud enviada» para Iniciación y afiliación/incorporación.
- Régimen Interior y Gran Maestría ya tienen su propia validación; falta unificar su aviso de devolución.
