import { afterEach, expect, it, vi } from 'vitest'
import { PmgmApiClient } from './pmgmApi'

afterEach(() => vi.unstubAllGlobals())

it.each([
  ['perfil técnico', { profileKey: 'tesorero' }],
  ['usuario observado', { targetSubject: 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', reason: 'Revisión de pantalla en soporte' }],
])('Ver como envía POST JSON explícito para %s (#812)', async (_label, payload) => {
  const fetch = vi.fn().mockResolvedValue(new Response('{}', {
    status: 200, headers: { 'Content-Type': 'application/json' },
  }))
  vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token-de-prueba' })
  await client.startSupportView(payload)

  const [url, options] = fetch.mock.calls[0] as [string, RequestInit]
  const headers = new Headers(options.headers)
  expect(url).toBe('/api/system/support/view-as')
  expect(options.method).toBe('POST')
  expect(headers.get('Content-Type')).toBe('application/json')
  expect(headers.get('Accept')).toBe('application/json')
  expect(headers.get('Authorization')).toBe('Bearer token-de-prueba')
  expect(JSON.parse(options.body as string)).toEqual(payload)
})


it('sends only the access token, with no cookies, caching or redirect following', async () => {
  const fetch = vi.fn().mockResolvedValue(new Response('{}')); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'access-token' }).getSystemInfo()
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/system/info'); expect(options.headers.get('Authorization')).toBe('Bearer access-token'); expect(options).toMatchObject({ credentials: 'omit', cache: 'no-store', redirect: 'error' })
})

it('reads effective session capabilities from the API instead of decoding the JWT', async () => {
  const response = { displayName: 'Hermana Institucional', accessScope: 'order', capabilities: { canApproveTransfers: false, canRunRegimenInteriorReports: true, canManageGrandSecretariat: true, canManageTreasuryRegularity: true, canManageHospitalariaRegularity: true, canEvaluateCeremonies: true, canReviewCeremonies: true, canValidateCeremonyInternalAffairs: false, canAuthorizeCeremonies: true, canManagePrivacy: false } }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  const session = await new PmgmApiClient({ getAccessToken: async () => 'token' }).getSessionProfile()
  expect(session.capabilities.canManageTreasuryRegularity).toBe(true); expect(session.capabilities.canManageHospitalariaRegularity).toBe(true); expect(session.capabilities.canReviewCeremonies).toBe(true); expect(session.capabilities.canAuthorizeCeremonies).toBe(true); expect(fetch.mock.calls[0][0]).toBe('/api/session/me')
})

it('uses purpose-minimized organization selector endpoint', async () => {
  const response = { total: 1, items: [{ id: '1', name: 'Taller 1', number: '1', type: 'workshop' }] }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).getOrganizationOptions()
  expect(fetch.mock.calls[0][0]).toBe('/api/institutional/organizations/options')
})

it('builds Regimen Interior aggregate query without personal identifiers', async () => {
  const report = { scope: 'order', organizationId: null, asOf: '2026-09-08', period: { from: '2026-01-01', to: '2026-09-08' }, members: {}, events: {}, financialRegularity: {}, degreeDistribution: {}, pendingTransfers: 0 }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(report))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).getRegimenInteriorSummary({ asOf: '2026-09-08', from: '2026-01-01' })
  expect(fetch.mock.calls[0][0]).toBe('/api/regimen-interior/summary?asOf=2026-09-08&from=2026-01-01')
})

it('keeps the Regimen Interior QA report aligned with twenty agreed workshops', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  const order = await client.getRegimenInteriorSummary()
  expect(order.members.currentlyAffiliated).toBe(480)
  expect(order.members.active).toBe(480)
  expect(order.degreeDistribution).toEqual({ master: 240, fellowcraft: 100, apprentice: 100, past_active: 40 })

  const workshop = await client.getRegimenInteriorSummary({ organizationId: '11111111-1111-1111-1111-111111111111' })
  expect(workshop.members.currentlyAffiliated).toBe(24)
  expect(workshop.degreeDistribution).toEqual({ master: 12, fellowcraft: 5, apprentice: 5, past_active: 2 })
})

it('uses the minimized ceremony review queue and role-scoped workflow endpoints', async () => {
  const queue = { total: 1, items: [{ id: 'c1', organizationId: 'o1', organizationName: 'Taller 1', organizationNumber: '1', ceremonyType: 'wage_increase', subjectDisplayName: 'Hermano Ejemplo', proposedDate: '2026-10-01', status: 'under_review', eligibility: { status: 'complies', canAuthorize: true, publication: null, requirements: [{ code: 'regimen_interior', name: 'Régimen Interior', status: 'approved', reason: 'Aprobación vigente registrada.' }] }, actions: { canValidateInternalAffairs: true, canPublishCandidate: false, canAuthorize: true }, createdAtUtc: '2026-09-08T12:00:00Z' }] }
  const fetch = vi.fn()
    .mockResolvedValueOnce(new Response(JSON.stringify(queue)))
    .mockResolvedValueOnce(new Response(JSON.stringify({ status: 'approved' })))
    .mockResolvedValueOnce(new Response(JSON.stringify({ status: 'published' })))
    .mockResolvedValueOnce(new Response(JSON.stringify({ id: 'c1', status: 'authorized' })))
  vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token' })

  const response = await client.getCeremonyReviewQueue()
  expect(response.items[0].subjectDisplayName).toBe('Hermano Ejemplo')
  expect(fetch.mock.calls[0][0]).toBe('/api/institutional/ceremonias/bandeja')

  await client.setCeremonyInternalAffairsValidation('c1', { status: 'approved', sourceReference: 'ACTA-1', notes: null })
  expect(fetch.mock.calls[1][0]).toBe('/api/ceremonias/solicitudes/c1/validaciones/regimen-interior')
  expect(JSON.parse(fetch.mock.calls[1][1].body as string)).toEqual({ status: 'approved', sourceReference: 'ACTA-1', notes: null })

  await client.publishCeremonyCandidate('c1')
  expect(fetch.mock.calls[2][0]).toBe('/api/ceremonias/solicitudes/c1/publicacion-insinuado')
  expect(fetch.mock.calls[2][1].method).toBe('POST')

  await client.authorizeCeremony('c1')
  expect(fetch.mock.calls[3][0]).toBe('/api/ceremonias/solicitudes/c1/autorizar')
  expect(fetch.mock.calls[3][1].method).toBe('POST')
})

it('uses only workshop-level Treasury regularity endpoints', async () => {
  const current = { id: 't1', organizationId: 'o1', memberId: null, scope: 'organization', status: 'up_to_date', asOfDate: '2026-09-08', sourceReference: 'TES-1', notes: null, recordedAtUtc: '2026-09-08T12:00:00Z' }
  const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify(current))).mockResolvedValueOnce(new Response(JSON.stringify({ ...current, status: 'pending' }))); vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token' })
  await client.getTreasuryWorkshopRegularity('o1', '2026-09-08')
  await client.setTreasuryWorkshopRegularity('o1', { status: 'pending', asOfDate: '2026-09-08', sourceReference: 'TES-2', notes: null })
  expect(fetch.mock.calls[0][0]).toBe('/api/tesoreria/talleres/o1/regularidad?asOf=2026-09-08')
  expect(fetch.mock.calls[1][0]).toBe('/api/tesoreria/talleres/o1/regularidad')
  expect(String(fetch.mock.calls[0][0])).not.toContain('/miembros/')
  expect(String(fetch.mock.calls[1][0])).not.toContain('/miembros/')
})

it('uses Hospitalaria workshop regularity independently from Treasury', async () => {
  const current = { id: 'h1', organizationId: 'o1', status: 'overdue', asOfDate: '2026-09-08', sourceReference: 'HOSP-1', notes: null, recordedAtUtc: '2026-09-08T12:00:00Z' }
  const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify(current))).mockResolvedValueOnce(new Response(JSON.stringify({ ...current, status: 'up_to_date' }))); vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token' })
  expect((await client.getHospitalariaWorkshopRegularity('o1', '2026-09-08'))?.status).toBe('overdue')
  await client.setHospitalariaWorkshopRegularity('o1', { status: 'up_to_date', asOfDate: '2026-09-08', sourceReference: 'HOSP-2', notes: null })
  expect(fetch.mock.calls[0][0]).toBe('/api/hospitalaria/talleres/o1/regularidad?asOf=2026-09-08')
  expect(fetch.mock.calls[1][0]).toBe('/api/hospitalaria/talleres/o1/regularidad')
})

it('treats missing workshop regularity as no record instead of an application failure', async () => {
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify({ message: 'No existe una validación.' }), { status: 404, headers: { 'Content-Type': 'application/json' } })); vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token' })
  await expect(client.getTreasuryWorkshopRegularity('o1', '2026-09-08')).resolves.toBeNull()
  await expect(client.getHospitalariaWorkshopRegularity('o1', '2026-09-08')).resolves.toBeNull()
})

it('posts Gran Secretaria reservations with an optional ceremony link', async () => {
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify({ id: 'r1', status: 'reserved' }))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).createSecretariatReservation({ spaceId: 's1', organizationId: 'o1', ceremonyRequestId: 'c1', purpose: 'Aumento de salario', startsAtUtc: '2026-09-08T18:00:00Z', endsAtUtc: '2026-09-08T20:00:00Z' })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/gran-secretaria/reservas'); expect(options.method).toBe('POST'); expect(options.headers.get('Content-Type')).toBe('application/json'); expect(JSON.parse(options.body as string)).toMatchObject({ organizationId: 'o1', ceremonyRequestId: 'c1', spaceId: 's1' })
})

it('uses the minimized Gran Secretaria ceremony queue and formal authorization endpoints', async () => {
  const queue = { total: 1, items: [{ id: 'c1', organizationId: 'o1', organizationName: 'Taller 1', organizationNumber: '1', ceremonyType: 'wage_increase', proposedDate: '2026-09-18', status: 'authorized', formalAuthorizationIssued: false, spaceReservationId: 'r1', spaceName: 'Templo', reservationStartsAtUtc: '2026-09-18T22:00:00Z', reservationEndsAtUtc: '2026-09-19T01:00:00Z', createdAtUtc: '2026-09-08T12:00:00Z' }] }
  const document = { id: 'd1', documentType: 'ceremony_authorization', documentCode: 'AUT-CER-1', title: 'Autorización', content: 'Contenido', organizationId: 'o1', relatedCeremonyRequestId: 'c1', spaceReservationId: 'r1', status: 'issued', issuedAtUtc: '2026-09-08T12:00:00Z', issuedBySubject: 'subject' }
  const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify(queue))).mockResolvedValueOnce(new Response(JSON.stringify(document))); vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token' })
  const response = await client.getSecretariatCeremonyQueue(); expect(response.items[0].formalAuthorizationIssued).toBe(false); expect(fetch.mock.calls[0][0]).toBe('/api/institutional/gran-secretaria/ceremonias-autorizadas')
  await client.issueSecretariatCeremonyAuthorization('c1', 'r1'); const [url, options] = fetch.mock.calls[1]; expect(url).toBe('/api/gran-secretaria/ceremonias/c1/autorizacion'); expect(options.method).toBe('POST'); expect(JSON.parse(options.body as string)).toEqual({ spaceReservationId: 'r1' })
})

it('uploads the signed Plancha de Autorización as multipart and downloads it back', async () => {
  const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify({ id: 'd1', hasFile: true }), { status: 201, headers: { 'Content-Type': 'application/json' } })).mockResolvedValueOnce(new Response('%PDF', { status: 200 }))
  vi.stubGlobal('fetch', fetch)
  const client = new PmgmApiClient({ getAccessToken: async () => 'token' })
  await client.issueSignedSecretariatCeremonyAuthorization('c1', new File(['%PDF-1.4'], 'plancha.pdf', { type: 'application/pdf' }), 'r1')
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/gran-secretaria/ceremonias/c1/autorizacion-firmada'); expect(options.method).toBe('POST')
  expect(options.body).toBeInstanceOf(FormData); expect((options.body as FormData).get('spaceReservationId')).toBe('r1')
  expect(new Headers(options.headers).has('Content-Type')).toBe(false)
  await client.downloadSecretariatSignedDocument('d1'); expect(fetch.mock.calls[1][0]).toBe('/api/gran-secretaria/documentos/d1/archivo')
})

it('never sends an institutional request without a token', async () => {
  const fetch = vi.fn(); vi.stubGlobal('fetch', fetch); await expect(new PmgmApiClient().getCandidatePortal()).rejects.toThrow('Debe ingresar'); expect(fetch).not.toHaveBeenCalled()
})

it.each([401, 403])('handles HTTP %s without retrying or demo fallback', async status => {
  const fetch = vi.fn().mockResolvedValue(new Response(null, { status })); const onUnauthorized = vi.fn().mockResolvedValue(undefined); vi.stubGlobal('fetch', fetch)
  await expect(new PmgmApiClient({ getAccessToken: async () => 'token', onUnauthorized }).getCandidatePortal()).rejects.toThrow(); expect(fetch).toHaveBeenCalledTimes(1); expect(onUnauthorized).toHaveBeenCalledTimes(status === 401 ? 1 : 0)
})

it('demo does not request token or network', async () => {
  const fetch = vi.fn(), token = vi.fn(); vi.stubGlobal('fetch', fetch); const client = new PmgmApiClient({ useMocks: true, getAccessToken: token })
  await client.getSystemInfo(); await client.getRegimenInteriorSummary(); await client.getCeremonyReviewQueue(); await client.getTreasuryWorkshopRegularity('11111111-1111-1111-1111-111111111111'); await client.getHospitalariaWorkshopRegularity('11111111-1111-1111-1111-111111111111'); await client.getSecretariatAvailability('2026-09-08T18:00:00Z', '2026-09-08T20:00:00Z'); await client.getSecretariatCeremonyQueue()
  expect(fetch).not.toHaveBeenCalled(); expect(token).not.toHaveBeenCalled()
})

it('applies the seven-day and unanimity contract to demo initial deliberation', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  const observed = await client.recordInitialDeliberation('c1', { deliberationDate: '2026-09-18', presentVoters: 12, votesInFavor: 12, sourceReference: 'ACTA-1' })
  const rejected = await client.recordInitialDeliberation('c1', { deliberationDate: '2026-09-19', presentVoters: 12, votesInFavor: 11, sourceReference: 'ACTA-2' })
  const approved = await client.recordInitialDeliberation('c1', { deliberationDate: '2026-09-19', presentVoters: 12, votesInFavor: 12, sourceReference: 'ACTA-3' })
  expect(observed).toMatchObject({ validationStatus: 'observed', code: 'initial_deliberation.waiting_period' })
  expect(rejected).toMatchObject({ validationStatus: 'rejected', code: 'initial_deliberation.unanimity' })
  expect(approved).toMatchObject({ validationStatus: 'approved', code: 'initial_deliberation.approved' })
})

it('posts initial deliberation evidence to the protected workflow endpoint', async () => {
  const response = { id: 'v1', validationStatus: 'approved', code: 'initial_deliberation.approved', reason: 'Aprobada', ceremonyStatus: 'under_review' }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).recordInitialDeliberation('c1', { deliberationDate: '2026-09-19', presentVoters: 12, votesInFavor: 12, minimumWaitingDays: 7, sourceReference: 'ACTA-1' })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/insinuados/solicitudes/c1/deliberacion-inicial'); expect(options.method).toBe('POST'); expect(JSON.parse(options.body as string)).toMatchObject({ presentVoters: 12, votesInFavor: 12, sourceReference: 'ACTA-1' })
})

it('publishes the circuit demo candidate with the configured twenty-day rule', async () => {
  const result = await new PmgmApiClient({ useMocks: true }).publishCeremonyCandidate('eeeeeeee-2222-2222-2222-222222222222')
  expect(result).toMatchObject({ status: 'published', requiredDays: 20, ruleCode: 'initiation.publication.minimum_days', notificationsCreated: 34 })
})

it('accepts more than three interviews when every interview has private evidence', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  const interviews = Array.from({ length: 4 }, (_, index) => ({ interviewDate: `2026-09-${23 + index}`, interviewerDisplayName: `Entrevistador ${index + 1}`, summary: `Resumen ${index + 1}`, result: 'favorable' as const, documentVersionId: `version-${index + 1}` }))
  const result = await client.recordInterviewPackage('c1', { asOfDate: '2026-09-26', interviews, confidentialQuestionnaireAvailable: true, confidentialQuestionnaireReference: 'CUEST-1', autobiographyAvailable: true, autobiographyReference: 'AUTO-1' })
  expect(result).toMatchObject({ validationStatus: 'approved', completedInterviews: 4 })
})

it('uploads interview Word or PDF with summary and favorable/desfavorable result metadata', async () => {
  const response = { interviewId: 'i1', documentVersionId: 'v1', fileName: 'entrevista.pdf', result: 'desfavorable', summary: 'Resumen reservado', sizeBytes: 4 }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  const file = new File(['%PDF'], 'entrevista.pdf', { type: 'application/pdf' })
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).uploadInterviewDocument('c1', 'i1', file, { interviewDate: '2026-09-23', interviewerDisplayName: 'Entrevistador Uno', summary: 'Resumen reservado', result: 'desfavorable' })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/insinuados/solicitudes/c1/entrevistas/i1/contenido'); expect(options.method).toBe('PUT'); expect(options.headers.get('X-Interview-Result')).toBe('desfavorable'); expect(decodeURIComponent(options.headers.get('X-Interview-Summary'))).toBe('Resumen reservado')
})

it('validates and records only aggregate third-degree open-vote results', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  await expect(client.recordThirdDegreeReview('c1', { reviewDate: '2026-10-12', presentVoters: 12, votesInFavor: 10, votesAgainst: 1, abstentions: 0, openVoteApproved: true, sourceReference: 'EXTRACTO-10' })).rejects.toThrow('coincidir')
  const result = await client.recordThirdDegreeReview('c1', { reviewDate: '2026-10-12', presentVoters: 12, votesInFavor: 12, votesAgainst: 0, abstentions: 0, openVoteApproved: true, sourceReference: 'EXTRACTO-10' })
  expect(result.thirdDegree).toMatchObject({ status: 'approved', code: 'third_degree_review.approved' })
})

it('exposes order-level third-degree rejection alerts only as protected antecedents', async () => {
  const alerts = await new PmgmApiClient({ useMocks: true }).getOrderRejectionAlerts()
  expect(alerts.total).toBe(1)
  expect(alerts.items[0]).toMatchObject({ workshopName: 'Taller Demostrativo Nº 7', reason: 'Rechazo en Cámara del Medio / tercer grado' })
})

it('posts the third-degree extract reference and aggregate vote to the protected endpoint', async () => {
  const response = { thirdDegree: { id: 'v3', status: 'approved', code: 'third_degree_review.approved', reason: 'Aprobada' }, status: 'under_review' }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).recordThirdDegreeReview('c1', { reviewDate: '2026-10-12', presentVoters: 12, votesInFavor: 10, votesAgainst: 2, abstentions: 0, openVoteApproved: true, sourceReference: 'EXTRACTO-10' })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/insinuados/solicitudes/c1/revision-tercer-grado'); expect(options.method).toBe('POST'); expect(JSON.parse(options.body as string)).toMatchObject({ presentVoters: 12, votesInFavor: 10, votesAgainst: 2, sourceReference: 'EXTRACTO-10' })
})

it('demo eligibility shows and updates the latest first-degree ballot requirement', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  const requestId = 'eeeeeeee-2222-2222-2222-222222222222'
  const before = await client.getCeremonyEligibility(requestId)
  expect(before.requirements.find(item => item.code === 'candidate_final_ballot')?.status).toBe('observed')
  expect(before.canAuthorize).toBe(false)

  await client.recordFinalBallot(requestId, {
    ballotDate: '2026-09-20', sourceReference: 'EXTRACTO-DEMO-01', ballotApproved: true,
    ballots: [{ procedureNumber: 1, eligibleVoters: 12, whiteBallots: 12, blackBallots: 0 }],
  })
  const approved = await client.getCeremonyEligibility(requestId)
  expect(approved.requirements.find(item => item.code === 'candidate_final_ballot')?.status).toBe('approved')
  expect(approved.canAuthorize).toBe(false) // Siguen pendientes otras validaciones del expediente.

  await client.recordFinalBallot(requestId, {
    ballotDate: '2026-09-21', sourceReference: 'EXTRACTO-DEMO-02', ballotApproved: false,
    ballots: [{ procedureNumber: 1, eligibleVoters: 12, whiteBallots: 8, blackBallots: 4 }],
  })
  const rejected = await client.getCeremonyEligibility(requestId)
  expect(rejected.requirements.find(item => item.code === 'candidate_final_ballot')?.status).toBe('rejected')
  expect(rejected.canAuthorize).toBe(false)
})

it('validates anonymous final-ballot rounds without recording individual choices', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  await expect(client.recordFinalBallot('c1', { ballotDate: '2026-10-12', ballots: [{ procedureNumber: 1, eligibleVoters: 12, whiteBallots: 10, blackBallots: 1 }], ballotApproved: true, sourceReference: 'EXTRACTO-10' })).rejects.toThrow('habilitadas')
  const result = await client.recordFinalBallot('c1', { ballotDate: '2026-10-12', ballots: [{ procedureNumber: 1, eligibleVoters: 12, whiteBallots: 11, blackBallots: 1 }], ballotApproved: true, sourceReference: 'EXTRACTO-10' })
  expect(result).toMatchObject({ validationStatus: 'approved', ceremonyStatus: 'under_review' })
})

it('posts final-ballot rounds and extract reference to the protected endpoint', async () => {
  const response = { id: 'v5', validationStatus: 'approved', asOfDate: '2026-10-12', code: 'first_degree_ballot.approved', reason: 'Aprobado', ceremonyStatus: 'under_review' }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).recordFinalBallot('c1', { ballotDate: '2026-10-12', ballots: [{ procedureNumber: 1, eligibleVoters: 12, whiteBallots: 11, blackBallots: 1 }], ballotApproved: true, sourceReference: 'EXTRACTO-10' })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/insinuados/solicitudes/c1/balotaje'); expect(options.method).toBe('POST'); expect(JSON.parse(options.body as string)).toMatchObject({ ballots: [{ procedureNumber: 1, whiteBallots: 11, blackBallots: 1 }], sourceReference: 'EXTRACTO-10' })
})

it('submits the same initiation case with venerable and secretariat confirmation', async () => {
  const client = new PmgmApiClient({ useMocks: true })
  await expect(client.submitInitiationRequest('c1', { submissionDate: '2026-10-13', proposedCeremonyDate: '2026-10-12', venerableApproval: true, secretaryDisplayName: 'Secretaría', sourceReference: 'SOL-1' })).rejects.toThrow('anterior')
  const result = await client.submitInitiationRequest('c1', { submissionDate: '2026-10-13', proposedCeremonyDate: '2026-11-07', venerableApproval: true, secretaryDisplayName: 'Secretaría', sourceReference: 'SOL-1' })
  expect(result).toMatchObject({ validationStatus: 'approved', proposedDate: '2026-11-07', alreadySubmitted: false })
})

it('posts formal initiation submission without re-entering candidate identity', async () => {
  const response = { id: 'v6', validationStatus: 'approved', proposedDate: '2026-11-07', ceremonyStatus: 'under_review', alreadySubmitted: false }
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(response))); vi.stubGlobal('fetch', fetch)
  await new PmgmApiClient({ getAccessToken: async () => 'token' }).submitInitiationRequest('c1', { submissionDate: '2026-10-13', proposedCeremonyDate: '2026-11-07', venerableApproval: true, secretaryDisplayName: 'Secretaría', sourceReference: 'SOL-1' })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/insinuados/solicitudes/c1/solicitud-iniciacion'); expect(options.method).toBe('POST'); expect(JSON.parse(options.body as string)).toMatchObject({ proposedCeremonyDate: '2026-11-07', venerableApproval: true, sourceReference: 'SOL-1' })
})
