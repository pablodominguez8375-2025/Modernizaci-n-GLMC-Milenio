# Edad mínima de 18 años en iniciación (25-dic-2026)

Reglamento 1.1: el candidato debe tener al menos 18 años cumplidos a la fecha de la ceremonia.

- `CandidateAgePolicy` (`Modules/CandidateIntake`): edad cumplida a la fecha de la ceremonia (29-feb se toma el 28-feb en años no bisiestos).
- `SubmitInitiationRequestAsync` (`POST /api/insinuados/solicitudes/{id}/solicitud-iniciacion`): lee la fecha de nacimiento del expediente de insinuación; si es menor de 18 a `proposedCeremonyDate` responde 409 `candidate_underage` con la fecha desde la que puede proponerse.
- Sin fecha de nacimiento registrada no se bloquea (el expediente la exige para quedar completo).
- Demo con la misma regla; ficha `documentos-solicitud-iniciacion` lo menciona. Presupuesto de carga inicial 187_200. Sin migración.
- No cubre: cambiar la fecha de nacimiento después del envío ni afiliación/incorporación (la regla del Reglamento 1.1 es de iniciación).
