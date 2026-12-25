/** Reglamento 3.3: Aumento de Salario y Exaltación se aprueban en Cámara del Medio con 2/3 de los Maestros asistentes (votación a mano alzada). Espejo de `AdmissionVotePolicy` del servidor, que es quien decide. */
export interface ChamberVoteResult { valid: boolean; approved: boolean; reason: string }

export function evaluateChamberVote(presentMasters: number, votesInFavor: number, votesAgainst: number): ChamberVoteResult {
  if (!Number.isInteger(presentMasters) || !Number.isInteger(votesInFavor) || !Number.isInteger(votesAgainst) || presentMasters < 1 || votesInFavor < 0 || votesAgainst < 0)
    return { valid: false, approved: false, reason: 'Indica los Maestros presentes y los votos a favor y en contra.' }
  if (votesInFavor + votesAgainst > presentMasters)
    return { valid: false, approved: false, reason: 'Los votos a favor y en contra no pueden superar a los Maestros presentes.' }
  const approved = votesInFavor * 3 >= presentMasters * 2
  return { valid: true, approved, reason: approved ? 'Reúne los dos tercios de los Maestros presentes.' : 'No reúne los dos tercios de los Maestros presentes: la solicitud no puede crearse.' }
}
