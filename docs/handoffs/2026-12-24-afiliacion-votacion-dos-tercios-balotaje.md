# Afiliación e incorporación: 3.er grado a 2/3 y balotaje calculado (24-dic-2026)

- Reglamento General 2.4 y decisión del Sponsor: todo lo que no es balotaje se vota a mano alzada; el voto secreto es el balotaje con balotas.
- `AdmissionVotePolicy`: 3.er grado aprueba con 2/3 de los Maestros presentes (abstenciones cuentan como presentes, no a favor); balotaje de 1.er grado: blancas + negras = participantes y 3 o más negras rechazan.
- `POST /api/admisiones/expedientes/{id}/decisiones/tercer-grado` y `/balotaje-primer-grado` reciben conteos (`presentVoters`, `votesInFavor`, `votesAgainst`, `whiteBallots`, `blackBallots`); el estado lo calcula el servidor (el `status` enviado se ignora en esas dos).
- Migración `20261224150000_AddAdmissionDecisionVoteCounts`: 5 columnas enteras nulas en `core.admission_decisions` (sin snapshot, a mano como #1260).
- Frontend: `AdmissionProcedurePanel` pide los conteos y muestra el resultado calculado; demo igual (`admissionVotes.ts`). Ficha de ayuda `votaciones-afiliacion-incorporacion`.
- Límite de carga inicial sin cambios en esta PR.
- Pendiente (misma auditoría): 2/3 de la Cámara del Medio en aumento y exaltación; Hospitalidad solo en logias de Santiago; decisión humana de Tesorería y Hospitalaria.
