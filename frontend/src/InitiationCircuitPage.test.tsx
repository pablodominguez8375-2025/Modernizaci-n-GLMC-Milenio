import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import InitiationCircuitPage, { buildCircuitStages, circuitProgress } from './InitiationCircuitPage'
import { PmgmApiClient, type CeremonyReviewQueueItem } from './api/pmgmApi'
import { CandidateIntakeApiClient, type CandidateWorkflowResponse } from './api/candidateIntakeApi'

const stage = (status: string) => ({ id: 's', status, asOfDate: '2026-10-01', sourceReference: null, notes: null, recordedAtUtc: '2026-10-01T00:00:00Z' })
const workflow = (patch: Partial<CandidateWorkflowResponse> = {}): CandidateWorkflowResponse => ({ requestId: 'r', status: 'under_review', initialDeliberation: null, interviewPackage: null, thirdDegreeReview: null, finalBallot: null, initiationRequest: null, publication: null, ...patch })
const ceremony = (status: string, reqs: Array<[string, string]>): CeremonyReviewQueueItem => ({ id: 'r', organizationId: 'o', organizationName: 'T', organizationNumber: '23', ceremonyType: 'initiation', subjectDisplayName: 'X', proposedDate: null, status,
  eligibility: { status: 'pending', canAuthorize: false, publication: null, requirements: reqs.map(([code, st]) => ({ code, name: code, status: st, reason: 'motivo' })) }, actions: {} as CeremonyReviewQueueItem['actions'], createdAtUtc: '2026-10-01T00:00:00Z' })

describe('InitiationCircuitPage', () => {
  it('sin datos reales solo el ingreso está cerrado y la siguiente etapa queda en curso', () => {
    const stages = buildCircuitStages(workflow(), null)
    expect(stages).toHaveLength(14)
    expect(stages[0].state).toBe('done')
    expect(stages[1].state).toBe('current')
    expect(stages.slice(2).every(x => x.state === 'pending')).toBe(true)
    expect(circuitProgress(stages)).toEqual({ done: 1, total: 14 })
  })

  it('marca las etapas según el flujo reglamentario real y la publicación por días corridos', () => {
    const now = new Date('2026-10-10T12:00:00Z')
    const stages = buildCircuitStages(workflow({ initialDeliberation: stage('approved'), publication: { id: 'p', status: 'published', publishedFromUtc: '2026-10-01T00:00:00Z', publishedUntilUtc: null, requiredDays: 20, ruleCode: 'x' } }), null, now)
    expect(stages[1].state).toBe('done')
    expect(stages[2].state).toBe('current')
    expect(stages[2].detail).toContain('9 de 20')
    const later = buildCircuitStages(workflow({ initialDeliberation: stage('approved'), publication: { id: 'p', status: 'published', publishedFromUtc: '2026-10-01T00:00:00Z', publishedUntilUtc: null, requiredDays: 20, ruleCode: 'x' } }), null, new Date('2026-10-25T00:00:00Z'))
    expect(later[2].state).toBe('done')
  })

  it('una etapa observada o rechazada detiene el avance y no se marca como cerrada', () => {
    const observed = buildCircuitStages(workflow({ initialDeliberation: stage('approved'), interviewPackage: stage('observed') }), null)
    expect(observed[3].state).toBe('observed')
    expect(observed[4].state).toBe('pending')
    expect(buildCircuitStages(workflow({ initialDeliberation: stage('rejected') }), null)[1].state).toBe('blocked')
  })

  it('toma las aprobaciones de departamento de la solicitud de ceremonia', () => {
    const stages = buildCircuitStages(workflow(), ceremony('under_review', [['regimen_interior', 'approved'], ['gran_tesoreria', 'observed'], ['gran_hospitalaria', 'rejected']]))
    expect(stages[7].state).toBe('done')
    expect(stages[8].state).toBe('observed')
    expect(stages[9].state).toBe('pending')
    expect(buildCircuitStages(workflow(), ceremony('completed', []))[13].state).toBe('done')
  })

  it('ya no muestra el expediente ficticio fijo ni el simulador', () => {
    const html = renderToStaticMarkup(<InitiationCircuitPage api={new PmgmApiClient({ useMocks: false })} candidateApi={new CandidateIntakeApiClient({ useMocks: true })} />)
    expect(html).toContain('Circuito de Iniciación')
    expect(html).not.toContain('INI-DEMO-2026-001')
    expect(html).not.toContain('Registrar etapa y continuar')
    expect(html).not.toContain('datos ficticios')
  })
})
