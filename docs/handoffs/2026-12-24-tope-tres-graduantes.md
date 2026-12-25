# Tope de 3 graduantes por ceremonia (24-dic-2026)

Reglamento 1.6 (iniciación) y 3.5 (aumento de salario y exaltación). Decisión del Sponsor: una ceremonia = mismo Taller, mismo tipo y misma fecha propuesta.

- `CeremonyCapacityPolicy` (`Modules/Ceremonies`): cuenta solicitudes activas (borrador, en revisión, elegible, observada, autorizada) y devuelve 409 `ceremony_graduate_limit` a la 4.ª. Aplica a iniciación, aumento y exaltación; afiliación e incorporación no.
- Se evalúa al crear el borrador de ascenso (`POST /api/ceremonias/solicitudes`), al crear la solicitud desde un expediente de admisión y al enviar la solicitud de iniciación con fecha (`CandidateWorkflowEndpoints`).
- Demo con la misma regla; ficha `solicitar-ceremonia-ascenso` con el tope. Sin migración.
- No cubre: solicitudes sin fecha propuesta (no cuentan hasta que la tengan) ni el tope por Plancha al autorizar.
