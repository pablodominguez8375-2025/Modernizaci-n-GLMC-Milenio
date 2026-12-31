import { afterEach, expect, it, vi } from 'vitest'
import { LodgeApiClient } from './lodgeApi'

afterEach(() => vi.unstubAllGlobals())

it('uses the same bearer-only boundary for Lodge Management', async () => {
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify({ total: 0, items: [] })))
  vi.stubGlobal('fetch', fetch)
  await new LodgeApiClient({ getAccessToken: async () => 'lodge-token' }).getMeetings('o1')
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/gestion-logial/talleres/o1/tenidas')
  expect(options.headers.get('Authorization')).toBe('Bearer lodge-token')
  expect(options).toMatchObject({ credentials: 'omit', cache: 'no-store', redirect: 'error' })
})

it('uses only the minimized lodge member selector', async () => {
  const response = { total: 1, items: [{ id: 'm1', displayName: 'Hermana Uno' }] }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response)))
  vi.stubGlobal('fetch', fetch)
  const result = await new LodgeApiClient({ getAccessToken: async () => 'token' }).getMemberOptions('o1')
  expect(result.items[0]).toEqual({ id: 'm1', displayName: 'Hermana Uno' })
  expect(fetch.mock.calls[0][0]).toBe('/api/gestion-logial/talleres/o1/miembros/opciones')
  expect(JSON.stringify(result)).not.toContain('institutionalNumber')
  expect(JSON.stringify(result)).not.toContain('email')
})

it('loads visitor options without exposing personal contact data', async () => {
  const response = { total: 1, items: [{ id: 'm2', displayName: 'Hermano Visitante', originOrganizationId: 'o2', originOrganizationName: 'Taller Dos', originOrganizationNumber: 2 }] }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response)))
  vi.stubGlobal('fetch', fetch)
  const result = await new LodgeApiClient({ getAccessToken: async () => 'token' }).getVisitorOptions('o1')
  expect(result.items[0].originOrganizationName).toBe('Taller Dos')
  expect(fetch.mock.calls[0][0]).toBe('/api/gestion-logial/talleres/o1/visitantes/opciones')
  expect(JSON.stringify(result)).not.toContain('email')
})

it('routes attendance and minute operations through dedicated lodge endpoints', async () => {
  const responses = [
    new Response(JSON.stringify({ id: 'a1' }), { status: 201 }),
    new Response(JSON.stringify({ total: 0, items: [] })),
    new Response(JSON.stringify({ id: 'min1', meetingId: 't1', version: 1, content: 'Acta', status: 'draft', createdAtUtc: '2026-09-08T13:00:00Z', approvedAtUtc: null }), { status: 201 }),
    new Response(JSON.stringify({ id: 'min1', meetingId: 't1', version: 1, content: 'Acta', status: 'approved', createdAtUtc: '2026-09-08T13:00:00Z', approvedAtUtc: '2026-09-08T14:00:00Z' })),
  ]
  const fetch = vi.fn().mockImplementation(() => Promise.resolve(responses.shift()!))
  vi.stubGlobal('fetch', fetch)
  const client = new LodgeApiClient({ getAccessToken: async () => 'token' })

  await client.recordAttendance('t1', { memberId: 'm1', status: 'present' })
  await client.getAttendance('t1')
  await client.createMinute('t1', 'Acta')
  await client.approveMinute('t1', 'min1')

  expect(fetch.mock.calls.map(call => call[0])).toEqual([
    '/api/gestion-logial/tenidas/t1/asistencia',
    '/api/gestion-logial/tenidas/t1/asistencia',
    '/api/gestion-logial/tenidas/t1/actas',
    '/api/gestion-logial/tenidas/t1/actas/min1/aprobar',
  ])
})

it('uses the same instruction contract for list, creation and attendance', async () => {
  const instruction = { id: 'i1', organizationId: 'o1', instructionDate: '2026-09-12', grade: 'apprentice', topic: 'Símbolos', responsibleOffice: 'second_warden', instructorMemberId: null, status: 'held' }
  const responses = [
    new Response(JSON.stringify({ total: 0, items: [] })),
    new Response(JSON.stringify(instruction), { status: 201 }),
    new Response(JSON.stringify({ instructionId: 'i1', recorded: 1 })),
  ]
  const fetch = vi.fn().mockImplementation(() => Promise.resolve(responses.shift()!))
  vi.stubGlobal('fetch', fetch)
  const client = new LodgeApiClient({ getAccessToken: async () => 'token' })

  await client.getInstructions('o1')
  await client.createInstruction('o1', { instructionDate: '2026-09-12', grade: 'apprentice', topic: 'Símbolos', category: 'Ritualística y Liturgia' })
  await client.recordInstructionAttendance('i1', [{ memberId: 'm1', status: 'excused' }])

  expect(JSON.parse(fetch.mock.calls[2][1].body).items[0].status).toBe('excused')
  expect(fetch.mock.calls.map(call => call[0])).toEqual([
    '/api/gestion-logial/talleres/o1/instrucciones',
    '/api/gestion-logial/talleres/o1/instrucciones',
    '/api/gestion-logial/instrucciones/i1/asistencia',
  ])
})

it('requests the order-wide instruction report with grade and workshop filters', async () => {
  const report = { total: 0, workshops: [], summary: [], items: [] }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(report)))
  vi.stubGlobal('fetch', fetch)
  const result = await new LodgeApiClient({ getAccessToken: async () => 'token' }).getOrderInstructionReport({ grade: 'fellowcraft', organizationId: 'workshop-1', from: '2026-01-01', to: '2026-12-31' })
  expect(result.total).toBe(0)
  expect(fetch.mock.calls[0][0]).toBe('/api/gestion-logial/instrucciones/orden?grade=fellowcraft&organizationId=workshop-1&from=2026-01-01&to=2026-12-31')
})

it('demo mode preserves corrections and minute versions without token or network', async () => {
  const fetch = vi.fn(), token = vi.fn()
  vi.stubGlobal('fetch', fetch)
  const client = new LodgeApiClient({ useMocks: true, getAccessToken: token })
  const meeting = await client.createMeeting('o1', { meetingDate: '2026-09-08', meetingType: 'regular', grade: 'all', modality: 'in_person', locationReference: 'Templo de prueba' })
  const members = await client.getMemberOptions('o1')
  await client.markMeetingHeld(meeting.id)
  await client.recordAttendance(meeting.id, { memberId: members.items[0].id, status: 'present' })
  await client.recordAttendance(meeting.id, { memberId: members.items[0].id, status: 'excused', excuseReason: 'Rectificación' })
  await client.recordAttendance(meeting.id, { memberId: members.items[1].id, status: 'present' })
  const attendance = await client.getAttendance(meeting.id)
  expect(attendance.total).toBe(2)
  expect(attendance.items.find(item => item.memberId === members.items[0].id)?.status).toBe('excused')

  const ballot = await client.recordAnonymousBallot(meeting.id, { ballotType: 'white_black', procedureNumber: 1, subject: 'Admisión QA', eligibleCount: 1, positiveCount: 1, negativeCount: 0 })
  expect(ballot.attendeeCount).toBe(1)
  expect(ballot.positiveCount).toBe(1)
  expect(JSON.stringify(ballot)).not.toContain('memberId')
  const extract = await client.generateMinuteExtract(meeting.id)
  expect(extract.content).toContain('BALOTAJE Y VOTACIONES')
  expect(extract.content).toContain('Primer trámite · Admisión QA: blancas 1; negras 0')

  const v1 = await client.createMinute(meeting.id, 'Versión uno')
  await client.approveMinute(meeting.id, v1.id)
  const v2 = await client.createMinute(meeting.id, 'Versión dos')
  await client.approveMinute(meeting.id, v2.id)
  const minutes = await client.getMinutes(meeting.id)
  expect(minutes.total).toBe(2)
  expect(minutes.items.find(item => item.version === 1)?.status).toBe('superseded')
  expect(minutes.items.find(item => item.version === 2)?.status).toBe('approved')

  const instruction = await client.createInstruction('23232323-2323-2323-2323-232323232323', { instructionDate: '2026-09-12', grade: 'master', topic: 'Docencia de Maestros', category: 'filosofia y moral' })
  expect(instruction.status).toBe('scheduled')
  expect(instruction.category).toBe('Filosofía y Moral')
  await client.completeInstruction(instruction.id)
  await client.recordInstructionAttendance(instruction.id, [{ memberId: members.items[0].id, status: 'present' }])
  const instructions = await client.getInstructions('23232323-2323-2323-2323-232323232323')
  expect(instructions.items.some(item => item.id === instruction.id)).toBe(true)
  expect(fetch).not.toHaveBeenCalled()
  expect(token).not.toHaveBeenCalled()
})


it('demo mode requires Extracto before closing a regular Tenida', async () => {
  const client = new LodgeApiClient({ useMocks: true })
  const meeting = await client.createMeeting('23232323-2323-2323-2323-232323232323', {
    meetingDate: '2026-09-19',
    meetingType: 'regular',
    grade: 'all',
    modality: 'in_person',
    locationReference: 'Templo demostrativo',
  })

  await client.markMeetingHeld(meeting.id)
  await expect(client.closeMeeting(meeting.id)).rejects.toThrow('Extracto de Acta')

  await client.upsertSecretariatRecord('23232323-2323-2323-2323-232323232323', 'tenida', meeting.id, {
    extractDocumentVersionId: 'extracto-demo-regular',
  })
  const closed = await client.closeMeeting(meeting.id)
  expect(closed.status).toBe('closed')
  expect(closed.heldAtUtc).not.toBeNull()
  expect(closed.closedAtUtc).not.toBeNull()
})

it('demo mode requires Extracto and Gran Secretaría authorization before closing a ceremonial Tenida', async () => {
  const client = new LodgeApiClient({ useMocks: true })
  const ceremonial = (await client.getMeetings('23232323-2323-2323-2323-232323232323')).items
    .find(item => item.ceremonyType === 'initiation' && item.status === 'held')
  expect(ceremonial).toBeDefined()

  const authorizations = await client.getCeremonyAuthorizationOptions('23232323-2323-2323-2323-232323232323')
  const initiationAuthorization = authorizations.items.find(item => item.ceremonyType === 'initiation')
  expect(initiationAuthorization).toBeDefined()

  await client.upsertSecretariatRecord('23232323-2323-2323-2323-232323232323', 'tenida', ceremonial!.id, {
    extractDocumentVersionId: 'extracto-demo-ceremonial',
  })
  await expect(client.closeMeeting(ceremonial!.id)).rejects.toThrow('Plancha de Autorización')

  await client.upsertSecretariatRecord('23232323-2323-2323-2323-232323232323', 'tenida', ceremonial!.id, {
    extractDocumentVersionId: 'extracto-demo-ceremonial',
    ceremonyAuthorizationDocumentId: initiationAuthorization!.id,
  })
  const closed = await client.closeMeeting(ceremonial!.id)
  expect(closed.status).toBe('closed')
})

it('registers a single pending lodge withdrawal and preserves the institutional review boundary', async () => {
  const client = new LodgeApiClient({ useMocks: true })
  const member = (await client.getMemberOptions('23232323-2323-2323-2323-232323232323')).items[0]
  const created = await client.createWithdrawal({ memberId: member.id, organizationId: '23232323-2323-2323-2323-232323232323', withdrawalType: 'voluntary', requestedEffectiveDate: '2026-09-30', reason: 'Solicitud voluntaria demostrativa.', evidenceReference: 'CARTA-QA-001' })
  expect(created.status).toBe('pending')
  expect((await client.getWithdrawals('23232323-2323-2323-2323-232323232323')).total).toBe(1)
  await expect(client.createWithdrawal({ memberId: member.id, organizationId: '23232323-2323-2323-2323-232323232323', withdrawalType: 'forced', requestedEffectiveDate: '2026-10-01', reason: 'Segunda solicitud demostrativa.', evidenceReference: 'CARTA-QA-002' })).rejects.toThrow('pendiente')
})

it('attaches the member request letter and the lodge withdrawal letter to a pending withdrawal', async () => {
  const org = '23232323-2323-2323-2323-232323232323'
  const client = new LodgeApiClient({ useMocks: true })
  const member = (await client.getMemberOptions(org)).items[0]
  const created = await client.createWithdrawal({ memberId: member.id, organizationId: org, withdrawalType: 'voluntary', requestedEffectiveDate: '2026-09-30', reason: 'Solicitud voluntaria demostrativa.', evidenceReference: 'CARTA-QA-010' })
  await expect(client.uploadWithdrawalLetter(created.id, 'carta_taller', new File(['x'], 'carta.exe'))).rejects.toThrow('PDF o Word')
  await client.uploadWithdrawalLetter(created.id, 'carta_taller', new File(['%PDF-1.4'], 'carta.pdf', { type: 'application/pdf' }))
  await client.uploadWithdrawalLetter(created.id, 'solicitud_hermano', new File(['docx'], 'solicitud.docx'))
  const [item] = (await client.getWithdrawals(org)).items
  expect(item.hasLodgeLetter).toBe(true); expect(item.hasMemberRequestLetter).toBe(true)
  expect((await client.downloadWithdrawalLetter(created.id, 'carta_taller')).size).toBeGreaterThan(0)
})

it('member registration: secretary requests, duplicates and invalid RUT are refused, Régimen Interior decides', async () => {
  const ops = await new LodgeApiClient({ useMocks: true }).memberRegistrations()
  const org = '23232323-2323-2323-2323-232323232323'
  const base = { organizationId: org, firstNames: 'Juan', lastNames: 'Pérez', rut: '12.345.678-5', grade: 'master' as const, membershipType: 'regular', startDate: '2020-03-01', evidenceReference: 'ACTA-2020-03' }
  await expect(ops.create({ ...base, rut: '12.345.678-0' })).rejects.toThrow('RUT')
  const created = await ops.create(base)
  expect(created.status).toBe('pending')
  expect(created.rut).toBe('12345678-5')
  await expect(ops.create(base)).rejects.toThrow('pendiente')
  expect((await ops.list(undefined, 'pending')).total).toBe(1)
  expect((await ops.list('otro-taller')).total).toBe(0)
  await expect(ops.decide(created.id, 'approved', 'corta')).rejects.toThrow('resolución')
  const approved = await ops.decide(created.id, 'approved', 'Aprobada con acta de iniciación')
  expect(approved.status).toBe('approved')
  expect(approved.createdMemberId).toBeTruthy()
  await expect(ops.decide(created.id, 'rejected', 'Intento posterior de rechazo')).rejects.toThrow('ya fue resuelta')
})
