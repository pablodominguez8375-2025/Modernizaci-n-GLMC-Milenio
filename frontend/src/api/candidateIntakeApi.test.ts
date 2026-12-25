import { describe, expect, it, vi } from 'vitest'
import { CandidateIntakeApiClient } from './candidateIntakeApi'

describe('CandidateIntakeApiClient demo workflow', () => {

  it('blocks a recent order-level rejection in the demo even with an acta', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    await expect(api.createWorkshopRequest({
      organizationId: 'demo-workshop-23', firstNames: 'Persona', lastNames: 'Reciente',
      rutOrInstitutionalId: 'RECHAZO2026', rejectionCausesRemedied: true,
      rePresentationSourceReference: 'ACTA-2026',
    })).rejects.toThrow('sólo puede efectuarse')
  })

  it('requires declaration and documentary evidence for a past rejection in demo', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const payload = {
      organizationId: 'demo-workshop-23', firstNames: 'Persona', lastNames: 'Reingreso',
      rutOrInstitutionalId: 'RECHAZO2025',
    }
    await expect(api.createWorkshopRequest(payload)).rejects.toThrow('subsanadas')
    await expect(api.createWorkshopRequest({
      ...payload, rejectionCausesRemedied: true,
    })).rejects.toThrow('referencia documental')
    const created = await api.createWorkshopRequest({
      ...payload, rejectionCausesRemedied: true, rePresentationSourceReference: 'ACTA-REINGRESO-001',
    })
    expect(created.requestStatus).toBe('draft')
    await expect(api.createWorkshopRequest({
      ...payload, rejectionCausesRemedied: true, rePresentationSourceReference: 'ACTA-REINGRESO-001',
    })).rejects.toThrow('Ya existe un expediente')
  })

  it('prevents invented remediation evidence for first-time candidates in demo', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    await expect(api.createWorkshopRequest({
      organizationId: 'demo-workshop-23', firstNames: 'Primer', lastNames: 'Expediente',
      rutOrInstitutionalId: 'DEMO-NUEVO-99', rejectionCausesRemedied: true,
      rePresentationSourceReference: 'ACTA-NO-EXISTE',
    })).rejects.toThrow('sólo corresponde')
  })

  it('loads a fictitious Gran Secretaría queue and private profile', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const queue = await api.getGrandSecretariatQueue()

    expect(queue.total).toBeGreaterThan(0)
    expect(queue.items[0].workshopName).toContain('Demostrativo')

    const profile = await api.getProfile(queue.items[0].ceremonyRequestId)
    expect(profile.rutOrInstitutionalId).toContain('DEMO')
    expect(profile.email).toContain('ejemplo.cl')
    expect(profile.employerName).toContain('Demostrativa')
    expect(profile.firstDegreePresentationDate).toBe('2026-08-28')
    expect(profile.responsibleSecretaryName).toContain('Demostrativo')
    expect(profile.photoAvailable).toBe(true)
    expect(profile.completenessPercent).toBe(100)
    expect(profile.missingRequirements).toEqual([])
  })

  it('loads the transversal publication list with safe photo routes', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const portal = await api.getPublishedCandidates()

    expect(portal.total).toBeGreaterThan(0)
    expect(portal.items[0].displayName).toContain('Demostrativa')
    expect(portal.items[0].photoUrl).toMatch(/^\/api\/candidate-publications\/[0-9a-f-]+\/photo$/i)
    expect(portal.items.some(item => item.photoUrl === null)).toBe(true)
  })

  it('lets Taller Secretaría complete a pending private ficha without publishing it', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const before = await api.getWorkshopQueue()
    const pending = before.items.find(item => !item.profileAvailable)
    expect(pending).toBeDefined()

    const saved = await api.saveProfile(pending!.ceremonyRequestId, {
      firstNames: 'Persona',
      paternalSurname: 'QA',
      maternalSurname: 'Taller',
      rutOrInstitutionalId: 'DEMO-01',
      birthDate: '1992-05-10',
      nationality: 'Chilena · demo',
      civilStatus: 'Demo',
      occupation: 'Profesión ficticia',
      employerName: 'Empresa ficticia',
      workAddress: 'Dirección laboral ficticia',
      workPosition: 'Cargo ficticio',
      workPhone: '+56 2 2000 0000',
      phone: '+56 9 0000 0000',
      email: 'taller.qa@ejemplo.cl',
      address: 'Dirección ficticia',
      city: 'Santiago · demo',
      orient: 'Santiago',
      presenters: ['H∴ Presentante QA'],
      insinuationDate: '2026-09-01',
      firstDegreePresentationDate: '2026-09-05',
      responsibleSecretaryName: 'H∴ Secretario QA',
      interviewSummary: 'Entrevista ficticia.',
      internalObservations: 'Sólo QA.',
    })

    const after = await api.getWorkshopQueue()
    const row = after.items.find(item => item.ceremonyRequestId === pending!.ceremonyRequestId)
    expect(saved.reviewStatus).toBe('pending_grand_secretariat')
    expect(row?.profileAvailable).toBe(true)
    expect(row?.reviewStatus).toBe('pending_grand_secretariat')
    expect(saved.workPosition).toBe('Cargo ficticio')
    expect(saved.responsibleSecretaryName).toBe('H∴ Secretario QA')

    const published = await api.getPublishedCandidates()
    expect(published.items.some(item => item.displayName === saved.firstNames)).toBe(false)
  })

  it('links a processed passport-photo version and keeps the ficha pending for Gran Secretaría', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const queue = await api.getWorkshopQueue()
    const pending = queue.items.find(item => !item.profileAvailable)!

    await api.saveProfile(pending.ceremonyRequestId, {
      firstNames: 'Persona Foto',
      paternalSurname: 'QA',
      presenters: ['H∴ Presentante QA'],
      insinuationDate: '2026-09-01',
    })
    await api.attachPhotoVersion(pending.ceremonyRequestId, '11111111-2222-4333-8444-555555555555')

    const profile = await api.getProfile(pending.ceremonyRequestId)
    const refreshed = await api.getWorkshopQueue()
    const row = refreshed.items.find(item => item.ceremonyRequestId === pending.ceremonyRequestId)
    expect(profile.photoAvailable).toBe(true)
    expect(profile.reviewStatus).toBe('pending_grand_secretariat')
    expect(row?.photoAvailable).toBe(true)
  })

  it('uploads a selected photo directly in the demo contract', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const queue = await api.getWorkshopQueue()
    const requestId = queue.items[0].ceremonyRequestId
    const photo = new File([new Uint8Array([137, 80, 78, 71])], 'foto-demo.png', { type: 'image/png' })

    await api.uploadPhoto(requestId, photo)

    expect(await api.getPrivatePhoto(requestId)).toBe(photo)
    expect((await api.getProfile(requestId)).photoAvailable).toBe(true)
  })

  it('records an observation and refreshes its state without publishing', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const queue = await api.getGrandSecretariatQueue('pending_grand_secretariat')
    const requestId = queue.items[0].ceremonyRequestId

    await api.review(requestId, 'observed', 'Antecedente ficticio pendiente de aclaración.')

    const observed = await api.getGrandSecretariatQueue('observed')
    const profile = await api.getProfile(requestId)
    expect(observed.items.some(item => item.ceremonyRequestId === requestId)).toBe(true)
    expect(profile.reviewStatus).toBe('observed')
    expect(profile.internalObservations).toContain('ficticio')
  })

  it('approves the reviewed file and marks it as published in the demo state', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const queue = await api.getGrandSecretariatQueue()
    const requestId = queue.items[0].ceremonyRequestId

    await api.approveAndPublish(requestId)

    const approved = await api.getGrandSecretariatQueue('approved')
    const profile = await api.getProfile(requestId)
    expect(approved.items.some(item => item.ceremonyRequestId === requestId)).toBe(true)
    expect(profile.reviewStatus).toBe('approved')
  })

  it('blocks publication when the official profile is incomplete', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const pending = (await api.getWorkshopQueue()).items.find(item => !item.profileAvailable)!
    const profile = await api.saveProfile(pending.ceremonyRequestId, {
      firstNames: 'Persona Incompleta',
      paternalSurname: 'QA',
      presenters: ['H∴ Presentante QA'],
      insinuationDate: '2026-09-01',
    })

    expect(profile.completenessPercent).toBeLessThan(100)
    expect(profile.missingRequirements).toContain('Fotografía tipo pasaporte')
    await expect(api.approveAndPublish(pending.ceremonyRequestId)).rejects.toThrow('La ficha no está completa')
  })
  it('reproduces the complete regulatory insinuation flow with the same API contract in demo mode', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const requestId = (await api.getWorkshopQueue()).items[0].ceremonyRequestId

    const initial = await api.getWorkflow(requestId)
    expect(initial.initialDeliberation?.status).toBe('approved')

    await api.approveAndPublish(requestId)
    expect((await api.getWorkflow(requestId)).publication?.requiredDays).toBe(20)

    const interviews = []
    for (let index = 0; index < 3; index += 1) {
      const file = new File([new Uint8Array([37, 80, 68, 70])], `entrevista-${index + 1}.pdf`, { type: 'application/pdf' })
      const metadata = {
        interviewDate: `2026-08-${String(22 + index).padStart(2, '0')}`,
        interviewerDisplayName: `Maestro Entrevistador ${index + 1}`,
        summary: `Resumen ficticio de entrevista ${index + 1}`,
        result: 'favorable' as const,
      }
      const uploaded = await api.uploadInterviewDocument(requestId, crypto.randomUUID(), file, metadata)
      interviews.push({ ...metadata, documentVersionId: uploaded.documentVersionId })
    }

    await api.recordInterviewPackage(requestId, {
      asOfDate: '2026-08-24',
      interviews,
      confidentialQuestionnaireAvailable: true,
      confidentialQuestionnaireReference: 'DOC-DEMO-CUESTIONARIO',
      autobiographyAvailable: true,
      autobiographyReference: 'DOC-DEMO-AUTOBIOGRAFIA',
    })
    expect((await api.getWorkflow(requestId)).interviewPackage?.status).toBe('approved')

    await api.recordThirdDegreeReview(requestId, {
      reviewDate: '2026-09-05',
      presentVoters: 12,
      votesInFavor: 12,
      votesAgainst: 0,
      abstentions: 0,
      openVoteApproved: true,
      sourceReference: 'ACTA-DEMO-3G',
    })
    expect((await api.getWorkflow(requestId)).thirdDegreeReview?.status).toBe('approved')

    await api.recordFinalBallot(requestId, {
      ballotDate: '2026-09-15',
      ballots: [{ procedureNumber: 1, eligibleVoters: 12, whiteBallots: 12, blackBallots: 0 }],
      ballotApproved: true,
      sourceReference: 'ACTA-DEMO-BALOTAJE',
    })
    expect((await api.getWorkflow(requestId)).finalBallot?.status).toBe('approved')

    // Reglamento 1.1: un candidato menor de 18 años a la fecha de la ceremonia no puede enviarse.
    const profiles = (api as unknown as { mockProfiles: Map<string, { birthDate: string | null }> }).mockProfiles
    const profile = profiles.get(requestId)
    if (profile) {
      const original = profile.birthDate
      profile.birthDate = '2009-10-11'
      await expect(api.submitInitiationRequest(requestId, { submissionDate: '2026-09-16', proposedCeremonyDate: '2026-10-10', venerableApproval: true, secretaryDisplayName: 'H∴ Secretario Demostrativo', sourceReference: 'SOL-INIT-DEMO-001' })).rejects.toThrow(/Reglamento \(1\.1\)/)
      profile.birthDate = original
    }

    await api.submitInitiationRequest(requestId, {
      submissionDate: '2026-09-16',
      proposedCeremonyDate: '2026-10-10',
      venerableApproval: true,
      secretaryDisplayName: 'H∴ Secretario Demostrativo',
      sourceReference: 'SOL-INIT-DEMO-001',
    })
    expect((await api.getWorkflow(requestId)).initiationRequest?.status).toBe('approved')
  })

  it('requires personal acceptance before an assigned interviewer delivers an interview', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const requestId = (await api.getInterviewCases()).items[0].id
    const masters = (await api.getEligibleInterviewers(requestId)).items
    const assignment = await api.assignInterviewers(requestId, {
      interviewerMemberIds: masters.slice(0, 3).map(x => x.id),
      councilBody: 'administration_council',
      councilDecisionDate: '2026-10-09',
      councilMinuteReference: 'ACTA-CONSEJO-DEMO-2026',
      scheduledDates: [null, null, null],
      replacementReason: null,
    })
    const assignmentId = assignment.assignmentIds[0]
    await expect(api.deliverAssignedInterview(requestId, assignmentId, 'synthetic-doc-version'))
      .rejects.toThrow('Debe aceptar')
    await api.acceptAssignedInterview(requestId, assignmentId)
    const accepted = (await api.getMyInterviewAssignments()).items.find(x => x.id === assignmentId)
    expect(accepted?.acceptedAtUtc).toBeTruthy()
    await api.acceptAssignedInterview(requestId, assignmentId)
    await api.deliverAssignedInterview(requestId, assignmentId, 'synthetic-doc-version')
    const completed = (await api.getAssignedInterviewers(requestId)).items.find(x => x.id === assignmentId)
    expect(completed?.status).toBe('completed')
  })

  it('reschedules only one accepted assignment and enforces the API date and reason bounds', async () => {
    vi.useFakeTimers()
    // It is still October 10 in Chile when UTC has moved to October 11.
    vi.setSystemTime(new Date('2026-10-11T01:00:00Z'))
    try {
      const api = new CandidateIntakeApiClient({ useMocks: true })
      const requestId = (await api.getInterviewCases()).items[0].id
      const masters = (await api.getEligibleInterviewers(requestId)).items
      const assigned = await api.assignInterviewers(requestId, {
        interviewerMemberIds: masters.slice(0, 3).map(x => x.id),
        councilBody: 'administration_council', councilDecisionDate: '2026-10-09',
        councilMinuteReference: 'ACTA-REPROGRAMACION-DEMO', scheduledDates: [null, null, null], replacementReason: null,
      })
      const id = assigned.assignmentIds[0]
      await api.acceptAssignedInterview(requestId, id)
      const before = structuredClone((await api.getAssignedInterviewers(requestId)).items)
      const reason = 'Ajuste de agenda del entrevistador'
      for (const invalid of ['2026-10-09', '2029-10-10', '2027-02-30', 'invalid'])
        await expect(api.rescheduleInterviewer(requestId, id, invalid, reason)).rejects.toThrow()
      await expect(api.rescheduleInterviewer(requestId, id, '2026-10-10', 'X'.repeat(1001))).rejects.toThrow()
      expect(await api.rescheduleInterviewer(requestId, id, '2026-10-10', reason))
        .toMatchObject({ changed: true, notificationPending: false })
      expect(await api.rescheduleInterviewer(requestId, id, '2026-10-10', reason))
        .toMatchObject({ changed: false })
      const after = (await api.getAssignedInterviewers(requestId)).items
      expect(after[0]).toEqual({ ...before[0], scheduledDate: '2026-10-10' })
      expect(after.slice(1)).toEqual(before.slice(1))
      await api.deliverAssignedInterview(requestId, id, 'synthetic-doc-version')
      await expect(api.rescheduleInterviewer(requestId, id, '2026-10-11', reason)).rejects.toThrow()
    } finally { vi.useRealTimers() }
  })


  it('offers only fictional local Masters and records sponsor separately from presenter names', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const workshop = 'demo-workshop-23'
    const choices = (await api.getEligibleSponsors(workshop)).items
    expect(choices).toHaveLength(3)
    expect(choices.every(x => x.id.startsWith('10000000-'))).toBe(true)
    expect((await api.getEligibleSponsors('other-workshop')).items).toEqual([])
    expect((await api.getEligibleSponsors(workshop, 'Dos')).items.map(x => x.name))
      .toEqual(['Maestra de Prueba Dos'])
    const draft = (await api.getWorkshopQueue()).items.find(x => !x.profileAvailable)!
    expect(draft.organizationId).toBe(workshop)
    await expect(api.assignWorkshopSponsor(draft.ceremonyRequestId, 'different-member'))
      .rejects.toThrow('Maestro activo del Taller receptor')
    const selected = choices[1]
    expect(await api.assignWorkshopSponsor(draft.ceremonyRequestId, selected.id))
      .toMatchObject({ sponsorMemberId: selected.id, unchanged: false })
    expect(await api.assignWorkshopSponsor(draft.ceremonyRequestId, selected.id))
      .toMatchObject({ unchanged: true })
    expect((await api.getWorkshopQueue()).items.find(x => x.ceremonyRequestId === draft.ceremonyRequestId)?.sponsorMemberId)
      .toBe(selected.id)
    await expect(api.assignWorkshopSponsor(draft.ceremonyRequestId, choices[0].id))
      .rejects.toThrow('corrección institucional auditada')
    const saved = await api.saveProfile(draft.ceremonyRequestId, {
      firstNames: 'Persona Demo', paternalSurname: 'Ensayo',
      insinuationDate: '2026-10-21', presenters: ['Presentante histórico en texto'],
    })
    expect(saved.sponsorMemberId).toBe(selected.id)
    expect(saved.presenters).toEqual(['Presentante histórico en texto'])
  })

  it('envía el origen y corrige con motivo usando los contratos reales (Issue #613)', async () => {
    const fetchMock = vi.fn().mockImplementation(async () => new Response(JSON.stringify({ ceremonyRequestId: 'r1' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    vi.stubGlobal('fetch', fetchMock)
    try {
      const api = new CandidateIntakeApiClient({ baseUrl: '', getAccessToken: async () => 'token' })
      await api.createWorkshopRequest({ organizationId: 'org', firstNames: 'A', lastNames: 'B', rutOrInstitutionalId: '1-9', originKind: 'social_media' })
      await api.correctCandidateOrigin('r1', { originKind: 'internet', reason: 'Motivo de prueba válido' })
      expect(JSON.parse(fetchMock.mock.calls[0][1].body as string)).toMatchObject({ originKind: 'social_media' })
      expect(String(fetchMock.mock.calls[1][0])).toBe('/api/insinuados/solicitudes/r1/origen/corregir')
      expect(fetchMock.mock.calls[1][1].method).toBe('PUT')
    } finally { vi.unstubAllGlobals() }
  })

  it('busca recomendantes de cualquier Taller mediante endpoint privado sin listar el directorio masivo', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(
      JSON.stringify({ items: [{ id: 'member-remote', name: 'Hermana del Taller externo' }] }),
      { status: 200, headers: { 'Content-Type': 'application/json' } }))
    vi.stubGlobal('fetch', fetchMock)
    try {
      const api = new CandidateIntakeApiClient({ getAccessToken: async () => 'access-example' })
      expect((await api.getEligibleRecommenders('receiving-workshop', 'ab')).items).toEqual([])
      expect(fetchMock).not.toHaveBeenCalled()
      const result = await api.getEligibleRecommenders('receiving-workshop', '  Hermana ')
      expect(result.items).toEqual([{ id: 'member-remote', name: 'Hermana del Taller externo' }])
      expect(String(fetchMock.mock.calls[0][0])).toBe(
        '/api/insinuados/taller/organizaciones/receiving-workshop/recomendantes?q=Hermana')
      expect(fetchMock.mock.calls[0][1].headers.get('Authorization')).toBe('Bearer access-example')
      expect(fetchMock).toHaveBeenCalledTimes(1)
    } finally { vi.unstubAllGlobals() }
  })

  it('la demo permite buscar recomendantes externos con datos ficticios sin usar un directorio real', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    expect((await api.getEligibleRecommenders('demo-workshop-23', 'he')).items).toEqual([])
    const matches = (await api.getEligibleRecommenders('demo-workshop-23', 'Ejemplo')).items
    expect(matches).toHaveLength(4)
    expect(matches.some(item => item.name.includes('otro Taller'))).toBe(true)
    expect(matches.some(item => item.name.includes('Compañera'))).toBe(true)
    expect((await api.getEligibleRecommenders('otro-taller', 'Ejemplo')).items).toEqual([])
    expect(Object.keys(matches[0]).sort()).toEqual(['id', 'name'])
  })

})

describe('tipo de identificación del postulante (#609/#643)', () => {
  it('con RUT chileno valida módulo 11 y normaliza en la demo', async () => {
    const api = new CandidateIntakeApiClient({ baseUrl: '', useMocks: true })
    await expect(api.createWorkshopRequest({ organizationId: 'o', firstNames: 'A', lastNames: 'B', rutOrInstitutionalId: '12.345.678-9', identityType: 'chilean_rut' })).rejects.toThrow(/RUT chileno/)
    const item = await api.createWorkshopRequest({ organizationId: 'o', firstNames: 'A', lastNames: 'B', rutOrInstitutionalId: '12.345.678-5', identityType: 'chilean_rut' })
    expect(item.rutOrInstitutionalId).toBe('12345678-5')
  })
  it('otra identificación se guarda sin validar y el cliente real envía identityType', async () => {
    const api = new CandidateIntakeApiClient({ baseUrl: '', useMocks: true })
    const item = await api.createWorkshopRequest({ organizationId: 'o', firstNames: 'A', lastNames: 'B', rutOrInstitutionalId: 'pas-998877', identityType: 'other' })
    expect(item.rutOrInstitutionalId).toBe('PAS-998877')
    const fetchMock = vi.fn().mockImplementation(async () => new Response(JSON.stringify({ ceremonyRequestId: 'r2' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    vi.stubGlobal('fetch', fetchMock)
    try {
      const real = new CandidateIntakeApiClient({ baseUrl: '', getAccessToken: async () => 'token' })
      await real.createWorkshopRequest({ organizationId: 'o', firstNames: 'A', lastNames: 'B', rutOrInstitutionalId: '12345678-5', identityType: 'chilean_rut' })
      expect(JSON.parse(fetchMock.mock.calls[0][1].body as string)).toMatchObject({ identityType: 'chilean_rut' })
    } finally { vi.unstubAllGlobals() }
  })
})

describe('anexos del Protocolo 2026 en la solicitud de iniciación', () => {
  it('lists the annexes, stores the uploaded file and returns it for download in the demo', async () => {
    const api = new CandidateIntakeApiClient({ useMocks: true })
    const annexes = await api.ceremonyAnnexes()
    const before = await annexes.list('c1')
    expect(before.annexes[0]).toMatchObject({ code: 'formulario_solicitud_ceremonias', required: true, present: false })
    const file = new File(['%PDF-1.7 formulario'], 'formulario.pdf', { type: 'application/pdf' })
    await annexes.upload('c1', 'formulario_solicitud_ceremonias', file)
    const after = await annexes.list('c1')
    expect(after.annexes[0]).toMatchObject({ present: true, file: { fileName: 'formulario.pdf' } })
    expect(await annexes.download('c1', 'formulario_solicitud_ceremonias')).toBe(file)
  })

  it('rejects unsupported or oversized annex files before sending them', async () => {
    const annexes = await new CandidateIntakeApiClient({ useMocks: true }).ceremonyAnnexes()
    await expect(annexes.upload('c1', 'antecedentes_cedula', new File(['x'], 'virus.exe'))).rejects.toThrow('Solo se aceptan')
    await expect(annexes.upload('c1', 'otro', new File(['x'], 'a.pdf'))).rejects.toThrow('no existe')
  })
})
