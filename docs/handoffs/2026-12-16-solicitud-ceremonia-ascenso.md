# Handoff — Solicitud de autorización de Aumento de Salario y Exaltación (Secretaría del Taller)

Fecha: 2026-12-16 · Agente: Claude · Base: `dev@24b00fc6` · Rama: `claude/solicitud-ceremonia-ascenso`

## Origen
Solicitud del Sponsor (16-dic-2026 14:33 CLT), redactada con ChatGPT: la Secretaría del Taller debe poder pedir autorización de ceremonias de Aumento de Salario y Exaltación, conectada al flujo institucional existente (sin crear un flujo paralelo ni tocar Iniciación, Afiliación o Incorporación).

## Lo que ya existe (verificado en dev)
- Backend: `POST /api/institutional/ceremonias/solicitudes` acepta `wage_increase` y `exaltation` (Secretaría/Admin del Taller, hermano con pertenencia vigente) y deja el expediente en `under_review`. No hay estado borrador/envío, confirmación del Venerable, referencia de acta ni validaciones previas.
- Revisión: `CeremoniesPage` ya maneja constancias de ascenso, elegibilidad en vivo, derecho ceremonial y «Autorizar ceremonia».
- UI de creación: solo existe «Solicitar ceremonia» en el trámite de admisión (iniciación). Para ascensos no hay botón.

## Fases
1. **F1** — Botón «Solicitar autorización de ceremonia» (Secretaría del Taller → Ceremonias), formulario con ficha única del hermano, borrador/envío, validaciones previas, confirmación del Venerable, llegada a la bandeja de Gran Secretaría, auditoría, ficha de ayuda, demo = real.
2. **F2** — Acciones de Gran Secretaría (observar, rechazar, solicitar antecedentes, autorizar) y Plancha de Autorización de Ceremonia, reutilizando lo existente.
3. **F3** — Integración con Tenidas: exigir Plancha vigente y Extracto PDF para cerrar una Tenida de aumento/exaltación (mayor riesgo de regresión; se propone después de UAT salvo decisión del Sponsor).

## Estado
Reclamado. Sin código todavía en este commit.
