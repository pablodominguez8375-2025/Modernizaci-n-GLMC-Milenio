import { describe, expect, it } from 'vitest'
import { treasuryRequirementsOf } from './AdmissionTreasuryRequirements'

describe('requisitos de Tesorería en admisión', () => {
  it('conserva sólo Taller a plomo y derecho de ceremonia, en ese orden', () => {
    const all = [
      { code: 'ceremony_right_payment', name: 'Derecho de ceremonia', status: 'rejected', reason: 'x' },
      { code: 'gran_hospitalaria', name: 'Gran Hospitalaria', status: 'approved', reason: 'x' },
      { code: 'gran_tesoreria', name: 'Gran Tesorería', status: 'approved', reason: 'x' },
    ]
    expect(treasuryRequirementsOf(all).map(item => item.code)).toEqual(['gran_tesoreria', 'ceremony_right_payment'])
  })
})
