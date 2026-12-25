# Cámara del Medio: 2/3 de los Maestros asistentes en Aumento de Salario y Exaltación (24-dic-2026)

Reglamento 3.3: propuestos por el Vigilante o el V.M. y aprobados en Cámara del Medio con 2/3 de los Maestros asistentes (votación a mano alzada).

- `CreateCeremonyRequest` (borrador de ascenso) exige `presentMasters`, `votesInFavor`, `votesAgainst`. El resultado lo calcula el servidor con `AdmissionVotePolicy.EvaluateThirdDegreeOpenVote`: sin conteo o conteo imposible → 400; sin 2/3 → 409 `chamber_two_thirds_not_reached` y la solicitud no se crea.
- Conteo guardado en `ceremony_validations` (`PresentVoters`, `VotesInFavor`, `VotesAgainst`, nulas). Migración `20261224230000_AddCeremonyValidationVoteCounts` (PmgmDbContext, sin tocar datos). El listado devuelve `chamberVote`.
- UI: tres campos en el formulario de la Secretaría con resultado en vivo (`chamberVote.ts`, espejo del servidor), y los votos en la tarjeta de la solicitud. Demo con la misma regla. Ficha `solicitar-ceremonia-ascenso` actualizada.
- Presupuesto de carga inicial sin cambio (límite 186_900).
- Pendiente para QA: aplicar la migración `20261224230000` además de las anteriores.
