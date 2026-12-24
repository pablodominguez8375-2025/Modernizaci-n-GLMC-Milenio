import { describe, expect, it } from 'vitest'
import { PmgmApiClient } from './pmgmApi'

describe('revisión de departamento en la demo', () => {
  it('pedir corrección devuelve la solicitud al Taller y exige motivo', async () => {
    const api = new PmgmApiClient({ useMocks: true })
    const { items } = await api.getCeremonyReviewQueue()
    const item = items.find(x => x.actions.canReviewTreasury)!
    expect(item).toBeDefined()
    await expect(api.recordCeremonyDepartmentReview(item.id, 'treasury', 'request_correction', ' ')).rejects.toThrow(/motivo/i)
    const result = await api.recordCeremonyDepartmentReview(item.id, 'treasury', 'request_correction', 'Falta la cuota de noviembre.')
    expect(result.returnedToLodge).toBe(true)
    expect(result.requestStatus).toBe('observed')
    const after = (await api.getCeremonyReviewQueue()).items.find(x => x.id === item.id)!
    expect(after.status).toBe('observed')
  })

  it('validar no devuelve la solicitud', async () => {
    const api = new PmgmApiClient({ useMocks: true })
    const item = (await api.getCeremonyReviewQueue()).items.find(x => x.actions.canReviewHospitalaria)!
    const result = await api.recordCeremonyDepartmentReview(item.id, 'hospitalaria', 'validate', '')
    expect(result.returnedToLodge).toBe(false)
  })
})
