# Votación abierta de 3.er grado unánime y balotaje calculado (23-dic-2026)

Decisión del Sponsor: «votación abierta» = a mano alzada, sin balotas, unánime entre los asistentes a la Cámara de Maestros o Consejo.

- `EvaluateThirdDegreeOpenVote`: aprobada solo si `votesInFavor == presentVoters` (cualquier voto en contra o abstención rechaza) y el flag `OpenVoteApproved` es verdadero.
- `EvaluateFinalBallotRounds`: el trámite definitivo (mayor número) con 3 o más balotas negras se rechaza aunque `BallotApproved` venga en verdadero (Reglamento).
- Demo (`pmgmApi.ts`, `candidateIntakeApi.ts`) y panel real (`CandidateWorkflowPanel.tsx`) calculan el resultado; ya no se elige a mano.
- Sin migración. Contrato HTTP sin cambios.
- Pendiente de la auditoría: anexos iniciación/afiliación, tope de 3 por ceremonia, edad mínima, a plomo individual, 2/3 Cámara del Medio.
- Regla de Tesorería (taller a plomo + derecho de ceremonia pagado) ya existe en `CeremonyEligibilityPolicy`; falta mostrarla en la elegibilidad de admisiones.
