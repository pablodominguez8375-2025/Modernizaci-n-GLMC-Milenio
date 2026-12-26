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
  it('la declaración del Taller deja el art. 2.2 pendiente hasta que Régimen Interior lo aprueba', async () => {
    const api = new PmgmApiClient({ useMocks: true })
    const open = (await api.listAdmissionCases()).items.find(x => x.status !== 'resolved')!
    const state = async () => (await api.getAdmissionProcedure(open.id)).requirements.find(x => x.code === 'article_2_2_review')?.status
    expect(await state()).toBeUndefined()
    await api.recordAdmissionProcedure(open.id, 'declaracion-retiro-forzoso', { hasForcedWithdrawal: true, cause: 'non_payment', letterDate: '2025-06-10', asOfDate: '2026-12-26', sourceReference: 'Carta 1' })
    expect(await state()).toBe('observed')
    await api.recordAdmissionProcedure(open.id, 'revision-articulo-2-2', { cause: 'non_payment', letterDate: '2025-06-10', duesPaid: true, asOfDate: '2026-12-26', sourceReference: 'Carta 1' })
    expect(await state()).toBe('approved')
    await api.recordAdmissionProcedure(open.id, 'declaracion-retiro-forzoso', { hasForcedWithdrawal: false, asOfDate: '2026-12-26', sourceReference: 'Sin carta' })
    expect((await api.listAdmissionCases()).items.length).toBeGreaterThan(0)
  })
})
