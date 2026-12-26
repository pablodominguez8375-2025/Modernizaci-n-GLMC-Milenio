import { expect, it } from 'vitest'
import { PmgmApiClient } from './api/pmgmApi'
import { advancementStatusLabel, dispensationLabel, venerableRequestList } from './AdvancementRequestPanel'

const base = { organizationId: 'org', ceremonyType: 'wage_increase' as const, memberId: 'm1', memberName: 'Hermano Demo', proposedDate: null, notes: null, lodgeAgreementReference: 'Acta tenida regular', chamberApprovalDate: '2026-12-01', presentMasters: 9, votesInFavor: 7, votesAgainst: 2, currentDegree: 1 }

it('la demo exige acta, secuencia de grados y evita duplicados activos', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  await expect(api.createAdvancementRequest({ ...base, lodgeAgreementReference: ' x ' })).rejects.toThrow(/acta/i)
  await expect(api.createAdvancementRequest({ ...base, ceremonyType: 'exaltation', currentDegree: 1 })).rejects.toThrow(/Compañero/)
  await expect(api.createAdvancementRequest({ ...base, chamberApprovalDate: '' })).rejects.toThrow(/Cámara del Medio/)
  await expect(api.createAdvancementRequest({ ...base, memberId: 'm-vote', votesInFavor: 5, votesAgainst: 4 })).rejects.toThrow(/dos tercios/)
  await expect(api.createAdvancementRequest({ ...base, memberId: 'm-vote', presentMasters: 3, votesInFavor: 3, votesAgainst: 2 })).rejects.toThrow(/superar/)
  await api.createAdvancementRequest({ ...base, memberId: 'm-dup' })
  await expect(api.createAdvancementRequest({ ...base, memberId: 'm-dup' })).rejects.toThrow(/activa/)
})

it('la demo no envía sin confirmación del Venerable y la confirma una sola vez', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const { id } = await api.createAdvancementRequest({ ...base, memberId: 'm-flow' })
  await expect(api.submitAdvancementRequest(id)).rejects.toThrow(/Venerable/)
  await api.confirmAdvancementAgreement(id)
  await expect(api.confirmAdvancementAgreement(id)).rejects.toThrow(/ya confirm/i)
  await api.submitAdvancementRequest(id)
  const list = await api.getAdvancementRequests('org')
  expect(list.items.find(x => x.id === id)?.status).toBe('under_review')
  expect(dispensationLabel('council_approved')).toMatch(/Régimen Interior/)
  expect(dispensationLabel('not_requested')).toBe('')
  expect(advancementStatusLabel('under_review')).toBe('Enviada a Gran Secretaría')
})

it('la demo muestra al Taller el motivo de la observación y permite corregir anexos y reenviar', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const { id } = await api.createAdvancementRequest({ ...base, memberId: 'm-obs' })
  await api.confirmAdvancementAgreement(id)
  await api.submitAdvancementRequest(id)
  await expect(api.registerAdvancementAnnexes(id, [{ code: 'anexo_inventado', present: true, reference: null }])).rejects.toThrow(/desconocidos/)
  await api.registerAdvancementAnnexes(id, [{ code: 'taller_ultimo_pago_cuota', present: true, reference: 'Comprobante 1' }])
  const { sharedAdvancementDemo } = await import('./api/advancementRequestDemo')
  sharedAdvancementDemo.recordReview(id, 'observe', 'Falta el comprobante del derecho de ceremonia')
  const observed = (await api.getAdvancementRequests('org')).items.find(x => x.id === id)!
  expect(observed.status).toBe('observed')
  expect(observed.reviewNote).toMatch(/derecho de ceremonia/)
  expect(observed.annexes?.find(a => a.code === 'taller_ultimo_pago_cuota')?.present).toBe(true)
  await api.submitAdvancementRequest(id)
  const resubmitted = (await api.getAdvancementRequests('org')).items.find(x => x.id === id)!
  expect(resubmitted.status).toBe('under_review')
  expect(resubmitted.reviewNote).toBeNull()
})

it('la demo simula la compuerta de requisitos del Taller antes de enviar', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const recent = new Date(); recent.setMonth(recent.getMonth() - 3)
  const { id } = await api.createAdvancementRequest({ ...base, memberId: 'm-recent', memberStartDate: recent.toISOString().slice(0, 10) })
  await api.confirmAdvancementAgreement(id)
  await expect(api.submitAdvancementRequest(id)).rejects.toThrow(/requisitos del Taller/)
  expect((await api.getAdvancementRequests('org')).items.find(x => x.id === id)?.status).toBe('draft')
  const { id: veteran } = await api.createAdvancementRequest({ ...base, memberId: 'm-veteran', memberStartDate: '2015-01-01' })
  await api.confirmAdvancementAgreement(veteran)
  await api.submitAdvancementRequest(veteran)
})

it('el Venerable ve todas las solicitudes del Taller con las pendientes de confirmar primero', () => {
  const base = { id: '', ceremonyType: 'wage_increase', memberName: 'x', venerableConfirmed: false } as never
  const list = venerableRequestList([
    { ...(base as object), id: 'a', status: 'observed' }, { ...(base as object), id: 'b', status: 'draft' }, { ...(base as object), id: 'c', status: 'authorized' },
  ] as never)
  expect(list.map(item => item.id)).toEqual(['b', 'a', 'c'])
})

it('la demo limita a tres los graduantes por ceremonia (mismo tipo y fecha propuesta)', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const dated = { ...base, proposedDate: '2027-02-10' }
  for (const memberId of ['t1', 't2', 't3']) await api.createAdvancementRequest({ ...dated, memberId })
  await expect(api.createAdvancementRequest({ ...dated, memberId: 't4' })).rejects.toThrow(/3 graduantes/)
  await api.createAdvancementRequest({ ...dated, memberId: 't4', proposedDate: '2027-02-17' })
})

const declaration = { instance: 'Cámara del Medio', actaNumber: 'ACTA-DEMO-1', approvalDate: '2026-12-01', types: ['meeting_attendance' as const], requirementAndReduction: 'Se dispensa la asistencia a tenidas a un 50 %' }

it('la demo declara la dispensa en texto, la corrige, la retira y Régimen Interior la resuelve', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const { id } = await api.createAdvancementRequest({ ...base, memberId: 'm-disp' })
  expect((await api.getAdvancementDispensation(id)).status).toBe('not_requested')
  await expect(api.declareAdvancementDispensation(id, { ...declaration, types: [] })).rejects.toThrow(/tipo de requisito/)
  await expect(api.declareAdvancementDispensation(id, { ...declaration, requirementAndReduction: 'no' })).rejects.toThrow(/reducción/)
  await api.declareAdvancementDispensation(id, declaration)
  await api.declareAdvancementDispensation(id, { ...declaration, actaNumber: 'ACTA-DEMO-2' })
  const view = await api.getAdvancementDispensation(id)
  expect(view).toMatchObject({ status: 'council_approved', plainText: true, actaNumber: 'ACTA-DEMO-2' })
  expect((await api.getAdvancementRequests('org')).items.find(x => x.id === id)?.dispensationStatus).toBe('council_approved')
  await api.withdrawAdvancementDispensation(id)
  expect((await api.getAdvancementDispensation(id)).status).toBe('not_requested')
  await api.declareAdvancementDispensation(id, declaration)
  await expect(api.resolveAdvancementDispensation(id, { approved: true, resolutionReference: ' ' })).rejects.toThrow(/referencia/)
  await api.resolveAdvancementDispensation(id, { approved: true, resolutionReference: 'RI-DEMO-1' })
  expect((await api.getAdvancementDispensation(id)).status).toBe('approved')
  await expect(api.resolveAdvancementDispensation(id, { approved: false, resolutionReference: 'RI-DEMO-2' })).rejects.toThrow(/inmutable/)
})
