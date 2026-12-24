// Resultado de las votaciones de afiliación e incorporación (Reglamento 2.4), calculado con los conteos.
export type AdmissionVoteCounts = { presentVoters?: number; votesInFavor?: number; votesAgainst?: number; whiteBallots?: number; blackBallots?: number }
export function admissionVoteOutcome(action: string, { presentVoters: p = 0, votesInFavor: f = 0, votesAgainst: a = 0, whiteBallots: w = 0, blackBallots: b = 0 }: AdmissionVoteCounts) {
  const ballot = action.endsWith('balotaje-primer-grado')
  const valid = p > 0 && (ballot ? w + b === p : f + a <= p)
  const approved = valid && (ballot ? b < 3 : f * 3 >= p * 2)
  return { valid, approved, text: !valid ? 'Conteos incoherentes' : approved ? 'Aprobado' : 'Rechazado' }
}
