import { describe, expect, it } from 'vitest'
import { evaluateChamberVote } from './chamberVote'

describe('votación de la Cámara del Medio (Reglamento 3.3)', () => {
  it('aprueba con exactamente 2/3 de los Maestros presentes', () => expect(evaluateChamberVote(9, 6, 3)).toMatchObject({ valid: true, approved: true }))
  it('no aprueba por debajo de 2/3', () => expect(evaluateChamberVote(9, 5, 4)).toMatchObject({ valid: true, approved: false }))
  it('rechaza conteos imposibles', () => {
    expect(evaluateChamberVote(3, 3, 2).valid).toBe(false)
    expect(evaluateChamberVote(0, 0, 0).valid).toBe(false)
  })
})
