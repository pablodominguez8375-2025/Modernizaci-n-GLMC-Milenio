import { describe, expect, it } from 'vitest'
import { PmgmApiClient } from './pmgmApi'
import { admissionVoteOutcome } from '../admissionVotes'

describe('votaciones de afiliación e incorporación (Reglamento 2.4)', () => {
  it('3.er grado: dos tercios de los Maestros presentes, a mano alzada', () => {
    const a = 'decisiones/tercer-grado'
    expect(admissionVoteOutcome(a, { presentVoters: 9, votesInFavor: 6, votesAgainst: 3 }).approved).toBe(true)
    expect(admissionVoteOutcome(a, { presentVoters: 9, votesInFavor: 5, votesAgainst: 4 }).approved).toBe(false)
    expect(admissionVoteOutcome(a, { presentVoters: 9, votesInFavor: 5, votesAgainst: 1 }).approved).toBe(false)
    expect(admissionVoteOutcome(a, { presentVoters: 5, votesInFavor: 4, votesAgainst: 2 }).valid).toBe(false)
  })
  it('balotaje de 1.er grado: tres o más balotas negras rechazan', () => {
    const a = 'decisiones/balotaje-primer-grado'
    expect(admissionVoteOutcome(a, { presentVoters: 12, whiteBallots: 10, blackBallots: 2 }).approved).toBe(true)
    expect(admissionVoteOutcome(a, { presentVoters: 12, whiteBallots: 9, blackBallots: 3 }).approved).toBe(false)
    expect(admissionVoteOutcome(a, { presentVoters: 12, whiteBallots: 9, blackBallots: 2 }).valid).toBe(false)
  })
  it('la demo calcula el resultado y no acepta el declarado', async () => {
    const api = new PmgmApiClient({ useMocks: true })
    const rejected = await api.recordAdmissionProcedure('demo-crv-review', 'decisiones/tercer-grado', { sourceReference: 'ACTA', status: 'approved', presentVoters: 9, votesInFavor: 5, votesAgainst: 4 })
    expect(rejected.status).toBe('rejected')
    const approved = await api.recordAdmissionProcedure('demo-crv-review', 'decisiones/balotaje-primer-grado', { sourceReference: 'ACTA', status: 'rejected', presentVoters: 10, whiteBallots: 10, blackBallots: 0 })
    expect(approved.status).toBe('approved')
    await expect(api.recordAdmissionProcedure('demo-crv-review', 'decisiones/tercer-grado', { sourceReference: 'ACTA', presentVoters: 3, votesInFavor: 4 })).rejects.toThrow()
  })
})
