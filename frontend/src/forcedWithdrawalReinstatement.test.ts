import { describe, expect, it } from 'vitest'
import { evaluateForcedWithdrawalReinstatement } from './forcedWithdrawalReinstatement'
import { PmgmApiClient } from './api/pmgmApi'

describe('reintegro tras Retiro Forzoso (art. 2.2)', () => {
  it('inasistencia: exige un año completo desde la carta', () => {
    const input = { cause: 'unjustified_absence' as const, letterDate: '2025-06-10' }
    expect(evaluateForcedWithdrawalReinstatement(input, '2026-06-09').complies).toBe(false)
    expect(evaluateForcedWithdrawalReinstatement(input, '2026-06-10').complies).toBe(true)
  })
  it('falta de pago y falta de espíritu masónico exigen su condición', () => {
    expect(evaluateForcedWithdrawalReinstatement({ cause: 'non_payment', letterDate: '2025-06-10', duesPaid: false }, '2025-07-01').complies).toBe(false)
    expect(evaluateForcedWithdrawalReinstatement({ cause: 'non_payment', letterDate: '2025-06-10', duesPaid: true }, '2025-07-01').complies).toBe(true)
    expect(evaluateForcedWithdrawalReinstatement({ cause: 'lack_of_masonic_spirit', letterDate: '2025-06-10' }, '2025-07-01').complies).toBe(false)
    expect(evaluateForcedWithdrawalReinstatement({ cause: 'lack_of_masonic_spirit', letterDate: '2025-06-10', chamberFavorableResolution: true }, '2025-07-01').complies).toBe(true)
  })
  it('el Gran Maestro autoriza solo tras dos años y con el Taller emisor inactivo', () => {
    const base = { cause: 'non_payment' as const, letterDate: '2025-06-10', grandMasterAuthorization: true }
    expect(evaluateForcedWithdrawalReinstatement({ ...base, issuingLodgeActive: false }, '2027-06-09').complies).toBe(false)
    expect(evaluateForcedWithdrawalReinstatement({ ...base, issuingLodgeActive: false }, '2027-06-10').complies).toBe(true)
    expect(evaluateForcedWithdrawalReinstatement({ ...base, issuingLodgeActive: true }, '2030-01-01').complies).toBe(false)
  })
  it('la demo registra la revisión con el mismo resultado que el servidor', async () => {
    const api = new PmgmApiClient({ useMocks: true })
    const list = await api.listAdmissionCases()
    const open = list.items.find(x => x.status !== 'resolved')
    expect(open).toBeTruthy()
    const rejected = await api.recordAdmissionProcedure(open!.id, 'revision-articulo-2-2', { cause: 'non_payment', letterDate: '2025-06-10', duesPaid: false, asOfDate: '2026-12-26', sourceReference: 'Carta 1' })
    expect(rejected.status).toBe('rejected')
    const approved = await api.recordAdmissionProcedure(open!.id, 'revision-articulo-2-2', { cause: 'non_payment', letterDate: '2025-06-10', duesPaid: true, asOfDate: '2026-12-26', sourceReference: 'Carta 1' })
    expect(approved.status).toBe('approved')
  })
})
