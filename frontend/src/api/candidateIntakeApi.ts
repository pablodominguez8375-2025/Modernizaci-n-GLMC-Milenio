import { parseChileanRut } from '../chileanRut'
import type { CandidatePortalResponse } from './pmgmApi'
import {
  prepareCandidateFormCapture, visibleCandidateFormFields,
  type ActiveCandidateFormSchema, type CandidateFormCaptureDetail,
  type CandidateFormCaptureHistory, type CandidateFormCaptureInfo,
  type SaveCandidateFormCapture,
} from './candidateFormTypes'
import { mockActiveCandidateSchema, mockFormVersion } from './candidateFormMock'
import { renderDemoCandidateCaptureCsv } from './candidateFormCsv'
import { PRIVATE_DOCX_MEDIA, renderDemoCandidateCaptureDocx } from './candidateFormDocx'
import { PRIVATE_PDF_MEDIA, renderDemoCandidateCapturePdf } from './candidateFormPdf'

export type CandidateReviewStatus = 'pending_grand_secretariat' | 'observed' | 'rejected' | 'approved'

export interface CandidateReviewQueueItem {
  ceremonyRequestId: string
  displayName: string
  workshopName: string
  workshopNumber: string | null
  insinuationDate: string
  submittedAtUtc: string
  photoAvailable: boolean
  reviewStatus: CandidateReviewStatus | string
}

export interface CandidateReviewQueueResponse {
  total: number
  items: CandidateReviewQueueItem[]
}

export interface CandidateWorkshopQueueItem {
  ceremonyRequestId: string
  organizationId?: string | null
  sponsorMemberId?: string | null
  firstNames: string
  lastNames: string
  rutOrInstitutionalId?: string | null
  displayName: string
  workshopName: string
  workshopNumber: string | null
  proposedDate: string | null
  requestStatus: string
  profileAvailable: boolean
  photoAvailable: boolean
  reviewStatus: CandidateReviewStatus | string
  createdAtUtc: string
  orderLevelAlert: CandidateOrderBlockAlert | null
}
export interface CandidateOrderBlockAlert { previousCeremonyRequestId: string; previousWorkshopName: string; rejectionDate: string; reason: string }
export interface CandidateOrderRejectionAlert { personId: string; firstNames: string; lastNames: string; workshopName: string; workshopNumber: string | null; rejectionDate: string; sourceReference: string | null; notes: string | null; reason: string }
export interface CandidateOrderRejectionAlertResponse { total: number; items: CandidateOrderRejectionAlert[] }

export interface CandidateWorkshopQueueResponse {
  total: number
  items: CandidateWorkshopQueueItem[]
}

export interface CandidateIntakeProfile {
  ceremonyRequestId: string
  candidateOriginKind?: 'brother' | 'internet' | 'social_media' | 'other' | null
  recommenderMemberId?: string | null
  candidateOriginOtherDescription?: string | null
  sponsorMemberId?: string | null
  firstNames: string
  paternalSurname: string | null
  maternalSurname: string | null
  rutOrInstitutionalId: string | null
  birthDate: string | null
  nationality: string | null
  civilStatus: string | null
  occupation: string | null
  employerName: string | null
  workAddress: string | null
  workPosition: string | null
  workPhone: string | null
  phone: string | null
  email: string | null
  address: string | null
  city: string | null
  workshopName: string
  workshopNumber: string | null
  orient: string | null
  presenters: string[]
  insinuationDate: string
  firstDegreePresentationDate: string | null
  responsibleSecretaryName: string | null
  reviewStatus: CandidateReviewStatus | string
  photoAvailable: boolean
  completenessPercent: number
  missingRequirements: string[]
  interviewSummary: string | null
  internalObservations: string | null
  submittedAtUtc: string
  updatedAtUtc: string
}

export interface CandidateIntakeUpsertPayload {
  firstNames: string
  paternalSurname: string
  maternalSurname?: string | null
  rutOrInstitutionalId?: string | null
  birthDate?: string | null
  nationality?: string | null
  civilStatus?: string | null
  occupation?: string | null
  employerName?: string | null
  workAddress?: string | null
  workPosition?: string | null
  workPhone?: string | null
  phone?: string | null
  email?: string | null
  address?: string | null
  city?: string | null
  orient?: string | null
  presenters: string[]
  insinuationDate: string
  firstDegreePresentationDate?: string | null
  responsibleSecretaryName?: string | null
  interviewSummary?: string | null
  internalObservations?: string | null
}

export interface CandidateWorkflowStage {
  id: string
  status: string
  asOfDate: string
  sourceReference: string | null
  notes: string | null
  recordedAtUtc: string
}

export interface CandidateWorkflowPublication {
  id: string
  status: string
  publishedFromUtc: string
  publishedUntilUtc: string | null
  requiredDays: number
  ruleCode: string
}

export interface CandidateWorkflowResponse {
  requestId: string
  status: string
  initialDeliberation: CandidateWorkflowStage | null
  interviewPackage: CandidateWorkflowStage | null
  thirdDegreeReview: CandidateWorkflowStage | null
  finalBallot: CandidateWorkflowStage | null
  initiationRequest: CandidateWorkflowStage | null
  publication: CandidateWorkflowPublication | null
}

export interface CandidateInterviewCase {
  id: string
  organizationId: string
  displayName: string
  workshop: string
}
export interface CandidateEligibleInterviewer { id: string; name: string }
export interface CandidateInterviewAssignment {
  id: string
  ceremonyRequestId?: string
  organizationId?: string
  position: number
  interviewerMemberId?: string
  interviewerName?: string
  candidateName?: string
  councilBody?: string
  councilDecisionDate?: string
  councilMinuteReference?: string
  scheduledDate: string | null
  status: string
  assignedAtUtc?: string
  acceptedAtUtc?: string | null
  notificationQueuedAtUtc?: string | null
  notified?: boolean
  reportDocumentVersionId?: string | null
  reportDate?: string | null
  reportResult?: string | null
  reportSummary?: string | null
  hasReport: boolean
}
export interface CandidateAssignInterviewers {
  interviewerMemberIds: string[]
  councilBody: 'administration_council' | 'masters_chamber'
  councilDecisionDate: string
  councilMinuteReference: string
  scheduledDates: (string | null)[]
  replacementReason: string | null
}

export interface InitialDeliberationPayload {
  deliberationDate: string
  presentVoters: number
  votesInFavor: number
  sourceReference: string
}

export interface CandidateInterviewUploadMetadata {
  interviewDate: string
  interviewerDisplayName: string
  summary: string
  result: 'favorable' | 'desfavorable'
}

export interface CandidateInterviewEvidencePayload extends CandidateInterviewUploadMetadata {
  documentVersionId: string
}

export interface InterviewPackagePayload {
  asOfDate: string
  interviews: CandidateInterviewEvidencePayload[]
  confidentialQuestionnaireAvailable: boolean
  confidentialQuestionnaireReference: string | null
  autobiographyAvailable: boolean
  autobiographyReference: string | null
}

export interface ThirdDegreeReviewPayload {
  reviewDate: string
  presentVoters: number
  votesInFavor: number
  votesAgainst: number
  abstentions: number
  openVoteApproved: boolean
  sourceReference: string
}

export interface FinalBallotRoundPayload {
  procedureNumber: number
  eligibleVoters: number
  whiteBallots: number
  blackBallots: number
}

export interface FinalBallotPayload {
  ballotDate: string
  ballots: FinalBallotRoundPayload[]
  ballotApproved: boolean
  sourceReference: string
}

export interface SubmitInitiationPayload {
  submissionDate: string
  proposedCeremonyDate: string
  venerableApproval: boolean
  secretaryDisplayName: string
  sourceReference: string
}

export interface CandidateInterviewUploadResult {
  interviewId: string
  documentVersionId: string
  fileName: string
  result: string
  summary: string
  sizeBytes: number
}

export type PublishedCandidate = CandidatePortalResponse['items'][number] & { photoUrl: string | null }
export type PublishedCandidatePortalResponse = Omit<CandidatePortalResponse, 'items'> & { items: PublishedCandidate[] }
export type CandidateReviewDecision = 'observed' | 'rejected'
export type AccessTokenProvider = () => Promise<string | null>

export interface CandidateWorkshopOrganization { id: string; name: string; number: string | null }
export interface CandidateEligibleSponsor { id: string; name: string }
const chileToday = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'America/Santiago' }).format(new Date())

export interface CreateCandidateWorkshopRequest {
  organizationId: string; firstNames: string; lastNames: string; rutOrInstitutionalId: string;
  rejectionCausesRemedied?: boolean; rePresentationSourceReference?: string | null
  /** Origen del candidato (Issue #613): independiente del patrocinio formal. */
  originKind?: 'brother' | 'internet' | 'social_media' | 'other' | null
  recommenderMemberId?: string | null
  originOtherDescription?: string | null
  /** Tipo de identificación (#609/#643): `chilean_rut` valida módulo 11 en servidor; `other` conserva el valor tal cual. */
  identityType?: 'chilean_rut' | 'other' | null
}

export interface CorrectCandidateOriginPayload {
  originKind: 'brother' | 'internet' | 'social_media' | 'other'
  recommenderMemberId?: string | null
  originOtherDescription?: string | null
  /** Motivo obligatorio de 10 a 500 caracteres; queda en el historial append-only. */
  reason: string
}

export interface CandidateIntakeApiClientOptions {
  baseUrl?: string
  getAccessToken?: AccessTokenProvider
  useMocks?: boolean
  onUnauthorized?: () => Promise<void>
}

class CandidateIntakeApiHttpError extends Error {
  constructor(readonly status: number, message: string) {
    super(message)
    this.name = 'CandidateIntakeApiHttpError'
  }
}

const demoRequestId = 'eeeeeeee-2222-2222-2222-222222222222'
const demoSecondRequestId = 'eeeeeeee-3333-3333-3333-333333333333'

const demoProfile: CandidateIntakeProfile = {
  ceremonyRequestId: demoRequestId,
  sponsorMemberId: '10000000-0000-4000-8000-000000000001',
  candidateOriginKind: 'internet',
  firstNames: 'Tomás Ignacio',
  paternalSurname: 'Valdés',
  maternalSurname: 'Riquelme',
  rutOrInstitutionalId: 'DEMO-16.543.219-X',
  birthDate: '1990-08-14',
  nationality: 'Chilena · demo',
  civilStatus: 'Soltero · demo',
  occupation: 'Profesional · dato ficticio',
  employerName: 'Organización Demostrativa SpA',
  workAddress: 'Avenida Ficticia 1000, Santiago',
  workPosition: 'Coordinador de proyectos · demo',
  workPhone: '+56 2 2000 0000',
  phone: '+56 9 0000 4321',
  email: 'insinuado.demo@ejemplo.cl',
  address: 'Dirección ficticia 2345, Depto. 702',
  city: 'Santiago · demo',
  workshopName: 'Taller Demostrativo Nº 23',
  workshopNumber: '23',
  orient: 'Santiago',
  presenters: ['H∴ Presentante Uno · demo', 'H∴ Presentante Dos · demo'],
  insinuationDate: '2026-08-12',
  firstDegreePresentationDate: '2026-08-28',
  responsibleSecretaryName: 'H∴ Secretario Demostrativo',
  reviewStatus: 'pending_grand_secretariat',
  photoAvailable: true,
  completenessPercent: 100,
  missingRequirements: [],
  interviewSummary: 'Registro demostrativo: la entrevista evidencia interés por el conocimiento, el servicio y el perfeccionamiento personal.',
  internalObservations: 'Expediente ficticio utilizado exclusivamente para QA y demostración.',
  submittedAtUtc: '2026-09-10T14:30:00Z',
  updatedAtUtc: '2026-09-10T14:30:00Z',
}

const demoQueueSeed: CandidateReviewQueueItem[] = [
  {
    ceremonyRequestId: demoRequestId,
    displayName: 'Tomás Ignacio Valdés Riquelme',
    workshopName: 'Taller Demostrativo Nº 23',
    workshopNumber: '23',
    insinuationDate: '2026-08-12',
    submittedAtUtc: '2026-09-10T14:30:00Z',
    photoAvailable: true,
    reviewStatus: 'pending_grand_secretariat',
  },
  {
    ceremonyRequestId: demoSecondRequestId,
    displayName: 'Persona Demostrativa Dos',
    workshopName: 'Taller Demostrativo Nº 1',
    workshopNumber: '1',
    insinuationDate: '2026-08-20',
    submittedAtUtc: '2026-09-09T17:15:00Z',
    photoAvailable: false,
    reviewStatus: 'observed',
  },
]

const demoWorkshopQueueSeed: CandidateWorkshopQueueItem[] = [
  {
    ceremonyRequestId: demoRequestId,
    organizationId: 'demo-workshop-23',
    sponsorMemberId: '10000000-0000-4000-8000-000000000001',
    firstNames: 'Tomás Ignacio',
    lastNames: 'Valdés Riquelme',
    displayName: 'Tomás Ignacio Valdés Riquelme',
    workshopName: 'Taller Demostrativo Nº 23',
    workshopNumber: '23',
    proposedDate: '2026-10-03',
    orderLevelAlert: { previousCeremonyRequestId: 'eeeeeeee-4444-4444-4444-444444444444', previousWorkshopName: 'Taller Demostrativo Nº 7', rejectionDate: '2026-09-30', reason: 'Rechazo en Cámara del Medio / tercer grado' },
    requestStatus: 'under_review',
    profileAvailable: true,
    photoAvailable: true,
    reviewStatus: 'pending_grand_secretariat',
    createdAtUtc: '2026-09-08T13:15:00Z',
  },
  {
    ceremonyRequestId: demoSecondRequestId,
    organizationId: 'demo-workshop-23',
    firstNames: 'Persona Demostrativa',
    lastNames: 'Dos',
    displayName: 'Persona Demostrativa Dos',
    workshopName: 'Taller Demostrativo Nº 23',
    workshopNumber: '23',
    proposedDate: null,
    requestStatus: 'under_review',
    profileAvailable: false,
    photoAvailable: false,
    reviewStatus: 'pending_grand_secretariat',
    createdAtUtc: '2026-09-10T12:00:00Z',
    orderLevelAlert: null,
  },
]

const demoPublishedCandidates: PublishedCandidatePortalResponse = {
  culture: 'es-CL',
  portal: 'Insinuados en período de publicación',
  total: 2,
  items: [
    {
      displayName: 'Persona Demostrativa Uno',
      workshopName: 'Taller Demostrativo Nº 1',
      workshopNumber: '1',
      publishedFromUtc: '2026-08-25T15:00:00Z',
      publishedUntilUtc: null,
      requiredDays: 20,
      elapsedDays: 13,
      complianceDateUtc: '2026-09-14T15:00:00Z',
      ruleCode: 'initiation.publication.minimum_days',
      status: 'published',
      photoUrl: '/api/candidate-publications/11111111-aaaa-4aaa-8aaa-111111111111/photo',
    },
    {
      displayName: 'Persona Demostrativa Dos',
      workshopName: 'Taller Demostrativo Nº 23',
      workshopNumber: '23',
      publishedFromUtc: '2026-08-15T18:00:00Z',
      publishedUntilUtc: null,
      requiredDays: 20,
      elapsedDays: 23,
      complianceDateUtc: '2026-09-04T18:00:00Z',
      ruleCode: 'initiation.publication.minimum_days',
      status: 'published',
      photoUrl: null,
    },
  ],
}

const demoWorkflowSeed: CandidateWorkflowResponse = {
  requestId: demoRequestId,
  status: 'under_review',
  initialDeliberation: {
    id: 'demo-stage-initial',
    status: 'approved',
    asOfDate: '2026-09-04',
    sourceReference: 'ACTA-DEMO-1G-2026-09-04',
    notes: 'Se cumple el plazo mínimo desde la presentación en 1.er grado y la votación inicial fue unánime.',
    recordedAtUtc: '2026-09-04T22:00:00Z',
  },
  interviewPackage: null,
  thirdDegreeReview: null,
  finalBallot: null,
  initiationRequest: null,
  publication: null,
}

function cloneWorkflow(value: CandidateWorkflowResponse): CandidateWorkflowResponse {
  return {
    ...value,
    initialDeliberation: value.initialDeliberation ? { ...value.initialDeliberation } : null,
    interviewPackage: value.interviewPackage ? { ...value.interviewPackage } : null,
    thirdDegreeReview: value.thirdDegreeReview ? { ...value.thirdDegreeReview } : null,
    finalBallot: value.finalBallot ? { ...value.finalBallot } : null,
    initiationRequest: value.initiationRequest ? { ...value.initiationRequest } : null,
    publication: value.publication ? { ...value.publication } : null,
  }
}

function demoStage(status: string, asOfDate: string, sourceReference: string, notes: string): CandidateWorkflowStage {
  return {
    id: crypto.randomUUID(),
    status,
    asOfDate,
    sourceReference,
    notes,
    recordedAtUtc: new Date().toISOString(),
  }
}

function daysBetween(fromDate: string, toDate: string): number {
  return Math.floor((Date.parse(`${toDate}T12:00:00Z`) - Date.parse(`${fromDate}T12:00:00Z`)) / 86_400_000)
}

export interface CeremonyAnnexItem {
  code: string
  label: string
  required: boolean
  condition: string | null
  present: boolean
  file: { fileName: string; sizeBytes: number; uploadedAtUtc: string } | null
}

const demoInitiationAnnexes: Array<Pick<CeremonyAnnexItem, 'code' | 'label' | 'required' | 'condition'>> = [
  { code: 'formulario_solicitud_ceremonias', label: 'Formulario de Solicitud de Ceremonias 2026', required: true, condition: null },
  { code: 'taller_ultimo_pago_cuota', label: 'Cuadro del Taller del último pago y comprobante de la cuota mensual', required: true, condition: null },
  { code: 'derecho_ceremonia_beneficiario', label: 'Comprobante del derecho de la ceremonia con nombre del beneficiario', required: true, condition: null },
  { code: 'fondo_defuncion_incorporacion', label: 'Incorporación al Fondo de Defunción (personas menores de 70 años)', required: false, condition: 'Sólo logias de Chile, iniciación de personas menores de 70 años' },
  { code: 'fondo_defuncion_reposiciones', label: 'Reposiciones del Fondo de Defunción', required: true, condition: null },
  { code: 'cuota_hospitalidad', label: 'Cuota de Hospitalidad', required: true, condition: null },
  { code: 'antecedentes_cedula', label: 'Certificado de antecedentes y cédula de identidad', required: true, condition: null },
  { code: 'decreto_1719_extranjero', label: 'Decreto n.º 1719', required: false, condition: 'Sólo si la persona es extranjera' },
]

export class CandidateIntakeApiClient {
  private readonly mockAnnexFiles = new Map<string, File>()

  /** Anexos del Protocolo 2026 de la solicitud de ceremonia de iniciación y los archivos ya subidos. */
  async getCeremonyAnnexes(requestId: string): Promise<{ annexes: CeremonyAnnexItem[] }> {
    if (this.useMocks) {
      return { annexes: demoInitiationAnnexes.map(item => {
        const file = this.mockAnnexFiles.get(`${requestId}:${item.code}`)
        return { ...item, present: Boolean(file), file: file ? { fileName: file.name, sizeBytes: file.size, uploadedAtUtc: new Date().toISOString() } : null }
      }) }
    }
    return this.request<{ annexes: CeremonyAnnexItem[] }>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(requestId)}/protocolo`)
  }

  /** PDF, Word, JPG o PNG hasta 15 MB. Reemplaza el archivo anterior del mismo anexo. */
  async uploadCeremonyAnnex(requestId: string, code: string, file: File): Promise<void> {
    if (file.size > 15 * 1024 * 1024) throw new Error('El archivo excede 15 MB.')
    if (!/\.(pdf|docx|jpe?g|png)$/i.test(file.name)) throw new Error('Solo se aceptan archivos PDF, Word (.docx), JPG o PNG.')
    if (this.useMocks) {
      if (!demoInitiationAnnexes.some(item => item.code === code)) throw new Error('El anexo indicado no existe para esta solicitud.')
      this.mockAnnexFiles.set(`${requestId}:${code}`, file)
      return
    }
    const form = new FormData(); form.append('file', file)
    await this.request<unknown>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(requestId)}/anexos/${encodeURIComponent(code)}/archivo`, { method: 'POST', body: form })
  }

  async downloadCeremonyAnnex(requestId: string, code: string): Promise<Blob> {
    if (this.useMocks) {
      const file = this.mockAnnexFiles.get(`${requestId}:${code}`)
      if (!file) throw new Error('El documento no está cargado.')
      return file
    }
    const response = await this.fetchAuthorized(`/api/gran-secretaria/ceremonias/${encodeURIComponent(requestId)}/anexos/${encodeURIComponent(code)}/archivo`, { headers: { Accept: '*/*' } })
    if (!response.ok) throw await this.toError(response)
    return response.blob()
  }

  private readonly mockInterviewerAssignments = new Map<string, CandidateInterviewAssignment[]>()

  async getInterviewCases(): Promise<{ items: CandidateInterviewCase[] }> {
    if (this.useMocks) return {
      items: this.mockWorkshopQueue.filter(item => item.profileAvailable).map(item => ({
        id: item.ceremonyRequestId,
        organizationId: 'd0000000-0000-4000-8000-000000000023',
        displayName: item.displayName,
        workshop: item.workshopName
      }))
    }
    return this.request('/api/insinuados/taller/expedientes-para-entrevista')
  }

  async getEligibleInterviewers(requestId: string): Promise<{ items: CandidateEligibleInterviewer[]; excluded?: CandidateEligibleInterviewer[] }> {
    if (this.useMocks) return { items: [
      { id: '10000000-0000-4000-8000-000000000001', name: 'Maestro de Prueba Uno' },
      { id: '10000000-0000-4000-8000-000000000002', name: 'Maestra de Prueba Dos' },
      { id: '10000000-0000-4000-8000-000000000003', name: 'Maestro de Prueba Tres' },
      { id: '10000000-0000-4000-8000-000000000004', name: 'Maestra de Prueba Cuatro' },
    ] }
    return this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/maestros-entrevistadores')
  }

  async getAssignedInterviewers(requestId: string): Promise<{ items: CandidateInterviewAssignment[] }> {
    if (this.useMocks) return { items: [...(this.mockInterviewerAssignments.get(requestId) ?? [])] }
    return this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/entrevistadores-designados')
  }

  async assignInterviewers(requestId: string, payload: CandidateAssignInterviewers):
    Promise<{ assignmentIds: string[]; assigned: number; notificationsPending: string[] }> {
    if (this.useMocks) {
      const ids = payload.interviewerMemberIds
      if (ids.length < 3 || new Set(ids).size !== ids.length || !payload.councilMinuteReference.trim())
        throw new CandidateIntakeApiHttpError(400, 'Se requieren tres Maestros diferentes y acta verificable.')
      const old = this.mockInterviewerAssignments.get(requestId) ?? []
      if (old.some(x => x.status === 'assigned' || x.status === 'completed') && !payload.replacementReason)
        throw new CandidateIntakeApiHttpError(409, 'Ingrese motivo del cambio de designaciones.')
      const masters = (await this.getEligibleInterviewers(requestId)).items
      const added: CandidateInterviewAssignment[] = ids.map((id, i) => ({
        id: crypto.randomUUID(), position: i + 1, interviewerMemberId: id,
        interviewerName: masters.find(x => x.id === id)?.name ?? 'Maestro asignado',
        ceremonyRequestId: requestId, scheduledDate: payload.scheduledDates[i] ?? null,
        councilBody: payload.councilBody, councilDecisionDate: payload.councilDecisionDate,
        councilMinuteReference: payload.councilMinuteReference, status: 'assigned',
        notified: true, hasReport: false, assignedAtUtc: new Date().toISOString(),
      }))
      this.mockInterviewerAssignments.set(requestId, [
        ...old.map(x => ({ ...x, status: 'replaced' })), ...added
      ])
      return { assignmentIds: added.map(x => x.id), assigned: ids.length, notificationsPending: [] }
    }
    return this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/entrevistadores-designados', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload)
    })
  }

  async rescheduleInterviewer(
    requestId: string, assignmentId: string, scheduledDate: string, reason: string
  ): Promise<{ changed: boolean; notificationPending: boolean; scheduledDate: string }> {
    if (this.useMocks) {
      const assignment = (this.mockInterviewerAssignments.get(requestId) ?? [])
        .find(x => x.id === assignmentId)
      if (!assignment || assignment.status !== 'assigned' || assignment.hasReport)
        throw new CandidateIntakeApiHttpError(409, 'La entrevista ya fue concluida o reemplazada.')
      const today = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'America/Santiago', year: 'numeric', month: '2-digit', day: '2-digit',
      }).format(new Date())
      const limit = new Date(`${today}T12:00:00Z`)
      const targetYear = limit.getUTCFullYear() + 2
      const targetMonth = limit.getUTCMonth()
      limit.setUTCFullYear(targetYear)
      // DateOnly.AddYears clamps February 29 to February 28.
      if (limit.getUTCMonth() !== targetMonth) limit.setUTCDate(0)
      const parsed = new Date(`${scheduledDate}T12:00:00Z`)
      if (!/^\d{4}-\d{2}-\d{2}$/.test(scheduledDate) || !Number.isFinite(parsed.getTime()) ||
          parsed.toISOString().slice(0, 10) !== scheduledDate ||
          scheduledDate < today || scheduledDate > limit.toISOString().slice(0, 10) ||
          (assignment.councilDecisionDate && scheduledDate < assignment.councilDecisionDate) ||
          reason.trim().length < 10 || reason.trim().length > 1000)
        throw new CandidateIntakeApiHttpError(400, 'Registre una fecha futura y un motivo válido.')
      const changed = assignment.scheduledDate !== scheduledDate
      assignment.scheduledDate = scheduledDate
      return { changed, notificationPending: false, scheduledDate }
    }
    return this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/entrevistadores-designados/' + encodeURIComponent(assignmentId) + '/reprogramar', {
      method: 'PATCH', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ scheduledDate, reason })
    })
  }

  async retryInterviewerNotifications(requestId: string): Promise<{ notificationsPending: string[] }> {
    if (this.useMocks) return { notificationsPending: [] }
    return this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/entrevistadores-notificaciones', { method: 'POST' })
  }

  async getMyInterviewAssignments(): Promise<{ items: CandidateInterviewAssignment[] }> {
    if (this.useMocks) return { items: [...this.mockInterviewerAssignments.values()].flat().filter(x => x.status !== 'replaced') }
    return this.request('/api/insinuados/entrevistas/mis-designaciones')
  }

  async acceptAssignedInterview(requestId: string, assignmentId: string): Promise<void> {
    if (this.useMocks) {
      const item = (this.mockInterviewerAssignments.get(requestId) ?? []).find(x => x.id === assignmentId)
      if (!item || item.status !== 'assigned') throw new CandidateIntakeApiHttpError(409, 'Asignación no disponible.')
      item.acceptedAtUtc ??= new Date().toISOString()
      return
    }
    await this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/entrevistadores-designados/' + encodeURIComponent(assignmentId) + '/aceptar', { method: 'POST' })
  }

  async deliverAssignedInterview(requestId: string, assignmentId: string, documentVersionId: string): Promise<void> {
    if (this.useMocks) {
      const assignments = this.mockInterviewerAssignments.get(requestId) ?? []
      const item = assignments.find(x => x.id === assignmentId)
      if (!item || item.status !== 'assigned' || !item.acceptedAtUtc) throw new CandidateIntakeApiHttpError(409, 'Debe aceptar la entrevista antes de entregar el informe.')
      item.status = 'completed'
      item.hasReport = true
      item.reportDocumentVersionId = documentVersionId
      return
    }
    await this.request('/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/entrevistadores-designados/' + encodeURIComponent(assignmentId) + '/entregar', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ documentVersionId })
    })
  }


  private readonly baseUrl: string
  private readonly getAccessToken?: AccessTokenProvider
  readonly useMocks: boolean
  private readonly onUnauthorized?: () => Promise<void>
  private readonly mockQueue = demoQueueSeed.map(item => ({ ...item }))
  private readonly mockWorkshopQueue = demoWorkshopQueueSeed.map(item => ({ ...item }))
  private readonly mockSponsorAssignments = new Map<string, string>([[demoRequestId, '10000000-0000-4000-8000-000000000001']])
  private readonly mockIdentifications = new Set<string>()
  private readonly mockProfiles = new Map<string, CandidateIntakeProfile>([[demoRequestId, { ...demoProfile, presenters: [...demoProfile.presenters] }]])
  private readonly mockWorkflows = new Map<string, CandidateWorkflowResponse>([[demoRequestId, cloneWorkflow(demoWorkflowSeed)]])
  // QA only: browser-memory storage. Nothing is sent to or retained by the public demo.
  private readonly mockPhotos = new Map<string, Blob>()
  private readonly mockCandidateFormCaptures = new Map<string, CandidateFormCaptureDetail[]>([
    [demoRequestId, [{
      ceremonyRequestId: demoRequestId, captureRevision: 1, schemaVersion: 1,
      scopeKey: 'order', capturedAtUtc: '2026-10-08T14:00:00Z',
      values: {
        custom_motivation: 'Me interesa aprender y contribuir a proyectos solidarios. Dato completamente ficticio.',
        custom_interest: 'Docencia', custom_volunteer: true,
      },
    }]],
  ])

  constructor(options: CandidateIntakeApiClientOptions = {}) {
    this.baseUrl = (options.baseUrl ?? '').replace(/\/$/, '')
    this.getAccessToken = options.getAccessToken
    this.useMocks = options.useMocks ?? false
    this.onUnauthorized = options.onUnauthorized
  }

  async getPublishedCandidates(): Promise<PublishedCandidatePortalResponse> {
    if (this.useMocks) {
      return { ...demoPublishedCandidates, items: demoPublishedCandidates.items.map(item => ({ ...item })) }
    }
    return this.request<PublishedCandidatePortalResponse>('/api/candidate-publications/active')
  }

  async getWorkshopQueue(): Promise<CandidateWorkshopQueueResponse> {
    if (this.useMocks) return { total: this.mockWorkshopQueue.length, items: this.mockWorkshopQueue.map(item => ({ ...item })) }
    return this.request<CandidateWorkshopQueueResponse>('/api/insinuados/taller/solicitudes')
  }

  async getWorkshopOrganizations(): Promise<{ total: number; items: CandidateWorkshopOrganization[] }> {
    if (this.useMocks) return { total: 1, items: [{ id: 'demo-workshop-23', name: 'Taller Demostrativo Nº 23', number: '23' }] }
    return this.request('/api/insinuados/taller/organizaciones')
  }

  /** Private, scoped roster: only active Master-degree members of the receiving workshop. */
  async getEligibleSponsors(organizationId: string, q = ''): Promise<{ items: CandidateEligibleSponsor[] }> {
    if (this.useMocks) {
      if (organizationId !== 'demo-workshop-23') return { items: [] }
      const rows: CandidateEligibleSponsor[] = [
        { id: '10000000-0000-4000-8000-000000000001', name: 'Maestro de Prueba Uno' },
        { id: '10000000-0000-4000-8000-000000000002', name: 'Maestra de Prueba Dos' },
        { id: '10000000-0000-4000-8000-000000000003', name: 'Maestro de Prueba Tres' },
      ]
      return { items: rows.filter(row => row.name.toLocaleLowerCase('es-CL').includes(q.trim().toLocaleLowerCase('es-CL'))) }
    }
    const query = q.trim() ? '?q=' + encodeURIComponent(q.trim()) : ''
    return this.request('/api/insinuados/taller/organizaciones/' +
      encodeURIComponent(organizationId) + '/patrocinadores' + query)
  }

  /** Search active members across the Order, limited to this authorized intake context.
   * Results contain only member ID and display name; origin is not sponsorship.
   */
  async getEligibleRecommenders(organizationId: string, query: string):
    Promise<{ items: Array<{ id: string; name: string }> }> {
    const term = query.trim()
    if (term.length < 3) return { items: [] }
    if (term.length > 80) throw new Error('Máximo 80 caracteres para buscar un recomendante.')
    if (this.useMocks) {
      if (organizationId !== 'demo-workshop-23') return { items: [] }
      const choices = [
        { id: 'rec-1', name: 'Hermano Ejemplo Uno · otro Taller' },
        { id: 'rec-2', name: 'Hermana Ejemplo Dos · Compañera' },
        { id: 'rec-3', name: 'Hermano Ejemplo Tres · Aprendiz' },
        { id: 'rec-4', name: 'Hermana Ejemplo Cuatro · Maestra' },
      ]
      return { items: choices.filter(item => item.name.toLocaleLowerCase('es-CL')
        .includes(term.toLocaleLowerCase('es-CL'))) }
    }
    return this.request('/api/insinuados/taller/organizaciones/' +
      encodeURIComponent(organizationId) + '/recomendantes?q=' + encodeURIComponent(term))
  }

  /** Stores the official member ID; free-text presenter names do not accredit sponsorship. */
  async assignWorkshopSponsor(requestId: string, sponsorMemberId: string): Promise<{ sponsorMemberId: string; unchanged: boolean }> {
    if (this.useMocks) {
      const row = this.mockWorkshopQueue.find(item => item.ceremonyRequestId === requestId)
      if (!row) throw new CandidateIntakeApiHttpError(404, 'Expediente demostrativo inexistente.')
      const eligible = (await this.getEligibleSponsors(row.organizationId ?? '')).items
      if (!eligible.some(item => item.id === sponsorMemberId))
        throw new CandidateIntakeApiHttpError(400, 'Seleccione un Maestro activo del Taller receptor.')
      const old = this.mockSponsorAssignments.get(requestId)
      if (old && old !== sponsorMemberId)
        throw new CandidateIntakeApiHttpError(409, 'Un patrocinio confirmado requiere corrección institucional auditada.')
      this.mockSponsorAssignments.set(requestId, sponsorMemberId)
      row.sponsorMemberId = sponsorMemberId
      const profile = this.mockProfiles.get(requestId)
      if (profile) this.mockProfiles.set(requestId, { ...profile, sponsorMemberId })
      return { sponsorMemberId, unchanged: old === sponsorMemberId }
    }
    return this.request('/api/insinuados/taller/solicitudes/' +
      encodeURIComponent(requestId) + '/patrocinador', {
        method: 'PUT', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ sponsorMemberId }),
      })
  }

  /** Corrección auditada del origen (Issue #613). */
  async correctCandidateOrigin(requestId: string, payload: CorrectCandidateOriginPayload): Promise<void> {
    if (this.useMocks) return
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/origen/corregir`, {
      method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload),
    })
  }

  async createWorkshopRequest(payload: CreateCandidateWorkshopRequest): Promise<CandidateWorkshopQueueItem> {
    if (this.useMocks) {
      if (payload.identityType && payload.identityType !== 'chilean_rut' && payload.identityType !== 'other')
        throw new CandidateIntakeApiHttpError(400, 'Seleccione RUT chileno u otra identificación.')
      if (payload.identityType === 'chilean_rut') {
        const parsed = parseChileanRut(payload.rutOrInstitutionalId)
        if (!parsed) throw new CandidateIntakeApiHttpError(400, 'El RUT chileno informado no es válido. Revise el número y el dígito verificador.')
        payload = { ...payload, rutOrInstitutionalId: parsed.normalized }
      }
      const normalizedId = payload.rutOrInstitutionalId.trim().replace(/[.\s-]/g, '').toUpperCase()
      const duplicate = this.mockIdentifications.has(normalizedId)
      if (duplicate) throw new CandidateIntakeApiHttpError(409, 'Ya existe un expediente demostrativo para este postulante.')
      // Antecedentes sintéticos exclusivos de QA: permiten recorrer los casos antes y después del año.
      const rejectionDate = normalizedId === 'RECHAZO2025' ? '2025-09-30'
        : normalizedId === 'RECHAZO2026' ? '2026-09-30' : null
      const reference = payload.rePresentationSourceReference?.trim() ?? ''
      if (rejectionDate) {
        const earliest = String(Number(rejectionDate.slice(0, 4)) + 1) + rejectionDate.slice(4)
        if (chileToday() < earliest) throw new CandidateIntakeApiHttpError(409, `La nueva presentación sólo puede efectuarse desde el ${earliest}.`)
        if (!payload.rejectionCausesRemedied) throw new CandidateIntakeApiHttpError(409, 'Debe quedar constancia de que fueron subsanadas las causas del rechazo anterior.')
        if (!reference || reference.length > 240) throw new CandidateIntakeApiHttpError(409, 'Debe indicar una referencia documental de la subsanación (máximo 240 caracteres).')
      } else if (payload.rejectionCausesRemedied || reference) {
        throw new CandidateIntakeApiHttpError(409, 'La constancia de subsanación sólo corresponde a una nueva presentación después de un rechazo registrado.')
      }
      const item: CandidateWorkshopQueueItem = {
        ceremonyRequestId: crypto.randomUUID(),
        organizationId: payload.organizationId,
        sponsorMemberId: null,
        firstNames: payload.firstNames.trim(),
        lastNames: payload.lastNames.trim(),
        rutOrInstitutionalId: payload.rutOrInstitutionalId.trim().toUpperCase(),
        displayName: `${payload.firstNames.trim()} ${payload.lastNames.trim()}`,
        workshopName: 'Taller Demostrativo Nº 23',
        workshopNumber: '23',
        proposedDate: null,
        requestStatus: 'draft',
        profileAvailable: false,
        photoAvailable: false,
        reviewStatus: 'pending_grand_secretariat',
        createdAtUtc: new Date().toISOString(),
        orderLevelAlert: null,
      }
      this.mockIdentifications.add(normalizedId)
      this.mockWorkshopQueue.unshift(item)
      return { ...item }
    }
    return this.request<CandidateWorkshopQueueItem>('/api/insinuados/taller/solicitudes', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload),
    })
  }

  async getOrderRejectionAlerts(): Promise<CandidateOrderRejectionAlertResponse> {
    if (this.useMocks) return { total: 1, items: [{ personId: 'person-demo-blocked', firstNames: 'Persona Rechazada', lastNames: 'Demostrativa', workshopName: 'Taller Demostrativo Nº 7', workshopNumber: '7', rejectionDate: '2026-09-30', sourceReference: 'ACTA-RECHAZO-DEMO-2026-007', notes: 'Antecedente reservado para consulta de Régimen Interior.', reason: 'Rechazo en balotaje de 1.er grado' }] }
    return this.request<CandidateOrderRejectionAlertResponse>('/api/insinuados/regimen-interior/alertas-rechazo')
  }

  async getGrandSecretariatQueue(status?: CandidateReviewStatus | string): Promise<CandidateReviewQueueResponse> {
    if (this.useMocks) {
      const items = status ? this.mockQueue.filter(item => item.reviewStatus === status) : this.mockQueue
      return { total: items.length, items: items.map(item => ({ ...item })) }
    }
    const query = new URLSearchParams()
    if (status) query.set('status', status)
    return this.request<CandidateReviewQueueResponse>(`/api/insinuados/revision-gran-secretaria${query.size ? `?${query}` : ''}`)
  }

  async getProfile(requestId: string): Promise<CandidateIntakeProfile> {
    if (this.useMocks) {
      const profile = this.mockProfiles.get(requestId)
      if (!profile) throw new CandidateIntakeApiHttpError(404, 'La ficha aún no ha sido ingresada.')
      return { ...profile, presenters: [...profile.presenters] }
    }
    return this.request<CandidateIntakeProfile>(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/ficha`)
  }

  /** Server is the only authority for fields, scope and active version. */
  async getCandidateFormSchema(requestId: string): Promise<ActiveCandidateFormSchema> {
    if (this.useMocks) {
      if (!this.mockProfiles.has(requestId))
        throw new CandidateIntakeApiHttpError(404, 'Primero debe ingresar la ficha institucional.')
      const published = mockActiveCandidateSchema()
      if (!published) throw new CandidateIntakeApiHttpError(404, 'Aún no hay una definición vigente.')
      return {
        formCode: 'candidate_profile', schemaVersion: published.version,
        scopeKey: 'order', effectiveFromUtc: published.effectiveFromUtc,
        expectedCaptureRevision: (this.mockCandidateFormCaptures.get(requestId) ?? []).at(-1)?.captureRevision ?? 0,
        fields: structuredClone(visibleCandidateFormFields(published.fields)),
      }
    }
    return this.request<ActiveCandidateFormSchema>(
      '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/formularios/capturas/schema')
  }

  async getCandidateFormCaptureHistory(requestId: string): Promise<CandidateFormCaptureHistory> {
    if (this.useMocks) {
      if (!this.mockProfiles.has(requestId)) throw new CandidateIntakeApiHttpError(404, 'Expediente inexistente.')
      const rows = this.mockCandidateFormCaptures.get(requestId) ?? []
      const captures: CandidateFormCaptureInfo[] = [...rows].reverse().map(row => ({
        captureRevision: row.captureRevision, schemaVersion: row.schemaVersion,
        scopeKey: row.scopeKey, capturedAtUtc: row.capturedAtUtc, payloadSha256: 'b'.repeat(64),
      }))
      return { requestId, total: captures.length, captures }
    }
    return this.request<CandidateFormCaptureHistory>(
      '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/formularios/capturas')
  }

  async getCandidateFormCapture(requestId: string, captureRevision: number): Promise<CandidateFormCaptureDetail> {
    if (this.useMocks) {
      const found = (this.mockCandidateFormCaptures.get(requestId) ?? [])
        .find(row => row.captureRevision === captureRevision)
      if (!found) throw new CandidateIntakeApiHttpError(404, 'No existe esa revisión histórica.')
      return { ...structuredClone(found), fields: mockFormVersion(found.schemaVersion).fields.filter(field => !field.isCore) }
    }
    return this.request<CandidateFormCaptureDetail>(
      '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/formularios/capturas/' + encodeURIComponent(String(captureRevision)))
  }

  /**
   * A one-revision export, authorized and audited by the backend.
   * Mocks contain fabricated data and never contact a service.
   */
  async exportCandidateFormCaptureCsv(requestId: string, captureRevision: number): Promise<Blob> {
    if (this.useMocks) {
      const detail = await this.getCandidateFormCapture(requestId, captureRevision)
      return new Blob([renderDemoCandidateCaptureCsv(detail)], { type: 'text/csv;charset=utf-8' })
    }
    const path = '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/formularios/capturas/' + encodeURIComponent(String(captureRevision)) + '/export.csv'
    const response = await this.fetchAuthorized(path, { method: 'GET' })
    if (!response.ok) throw await this.toError(response)
    if (!(response.headers.get('Content-Type') ?? '').toLowerCase().startsWith('text/csv'))
      throw new Error('La respuesta de exportación no es un archivo CSV autorizado.')
    return response.blob()
  }

  /**
   * Word export is produced by the protected backend, one revision at a time.
   * The showcase variant is only fictional content in volatile memory.
   */
  async exportCandidateFormCaptureDocx(requestId: string, captureRevision: number): Promise<Blob> {
    if (this.useMocks) {
      const detail = await this.getCandidateFormCapture(requestId, captureRevision)
      return renderDemoCandidateCaptureDocx(detail)
    }
    const path = '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/formularios/capturas/' + encodeURIComponent(String(captureRevision)) + '/export.docx'
    const response = await this.fetchAuthorized(path, { method: 'GET' })
    if (!response.ok) throw await this.toError(response)
    if (!(response.headers.get('Content-Type') ?? '').toLowerCase().startsWith(PRIVATE_DOCX_MEDIA))
      throw new Error('La respuesta de exportación no es un documento Word autorizado.')
    const file = await response.blob()
    const signature = new Uint8Array(await file.slice(0, 4).arrayBuffer())
    if (signature[0] !== 0x50 || signature[1] !== 0x4b ||
        signature[2] !== 0x03 || signature[3] !== 0x04)
      throw new Error('El archivo Word recibido no tiene la estructura de un paquete válido.')
    return file
  }

  /** Export exactly one private historic revision; audited server-side. */
  async exportCandidateFormCapturePdf(requestId: string, captureRevision: number): Promise<Blob> {
    if (this.useMocks) {
      const detail = await this.getCandidateFormCapture(requestId, captureRevision)
      return renderDemoCandidateCapturePdf(detail)
    }
    const path = '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) +
      '/formularios/capturas/' + encodeURIComponent(String(captureRevision)) + '/export.pdf'
    const response = await this.fetchAuthorized(path, { method: 'GET' })
    if (!response.ok) throw await this.toError(response)
    if (!(response.headers.get('Content-Type') ?? '').toLowerCase().startsWith(PRIVATE_PDF_MEDIA))
      throw new Error('La respuesta no corresponde a un PDF institucional autorizado.')
    const blob = await response.blob()
    const bytes = new Uint8Array(await blob.slice(0, 5).arrayBuffer())
    if (new TextDecoder('ascii').decode(bytes) !== '%PDF-')
      throw new Error('El archivo PDF recibido no tiene una cabecera válida.')
    return blob
  }

  async saveCandidateFormCapture(requestId: string, payload: SaveCandidateFormCapture): Promise<CandidateFormCaptureInfo> {
    if (this.useMocks) {
      const profile = this.mockProfiles.get(requestId)
      if (!profile) throw new CandidateIntakeApiHttpError(404, 'Primero guarde la ficha institucional.')
      if (profile.reviewStatus === 'approved' || profile.reviewStatus === 'rejected')
        throw new CandidateIntakeApiHttpError(409, 'El expediente está cerrado o publicado.')
      const schema = await this.getCandidateFormSchema(requestId)
      if (schema.schemaVersion !== payload.schemaVersion)
        throw new CandidateIntakeApiHttpError(409, 'La configuración cambió. Recargue antes de guardar.')
      const rows = this.mockCandidateFormCaptures.get(requestId) ?? []
      if ((rows.at(-1)?.captureRevision ?? 0) !== payload.expectedCaptureRevision)
        throw new CandidateIntakeApiHttpError(409, 'Otra sesión actualizó la captura. Recargue el historial.')
      const result = prepareCandidateFormCapture(schema.fields, payload.values)
      if (result.errors.length > 0 || Object.keys(result.values).length === 0)
        throw new CandidateIntakeApiHttpError(400, result.errors.join(' ') || 'La captura no tiene campos válidos.')
      const row: CandidateFormCaptureDetail = {
        ceremonyRequestId: requestId, captureRevision: rows.length + 1,
        schemaVersion: schema.schemaVersion, scopeKey: schema.scopeKey,
        capturedAtUtc: new Date().toISOString(), values: structuredClone(result.values),
      }
      this.mockCandidateFormCaptures.set(requestId, [...rows, row])
      return { captureRevision: row.captureRevision, schemaVersion: row.schemaVersion,
        scopeKey: row.scopeKey, capturedAtUtc: row.capturedAtUtc, payloadSha256: 'b'.repeat(64) }
    }
    return this.request<CandidateFormCaptureInfo>(
      '/api/insinuados/solicitudes/' + encodeURIComponent(requestId) + '/formularios/capturas',
      { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
  }

  async saveProfile(requestId: string, payload: CandidateIntakeUpsertPayload): Promise<CandidateIntakeProfile> {
    if (this.useMocks) {
      const queueItem = this.mockWorkshopQueue.find(item => item.ceremonyRequestId === requestId)
      if (!queueItem) throw new CandidateIntakeApiHttpError(404, 'La solicitud demostrativa no existe.')
      const now = new Date().toISOString()
      const existing = this.mockProfiles.get(requestId)
      const profile: CandidateIntakeProfile = {
        ceremonyRequestId: requestId,
        sponsorMemberId: this.mockSponsorAssignments.get(requestId) ?? null,
        firstNames: payload.firstNames.trim(),
        paternalSurname: payload.paternalSurname.trim(),
        maternalSurname: payload.maternalSurname?.trim() || null,
        rutOrInstitutionalId: payload.rutOrInstitutionalId?.trim() || null,
        birthDate: payload.birthDate || null,
        nationality: payload.nationality?.trim() || null,
        civilStatus: payload.civilStatus?.trim() || null,
        occupation: payload.occupation?.trim() || null,
        employerName: payload.employerName?.trim() || null,
        workAddress: payload.workAddress?.trim() || null,
        workPosition: payload.workPosition?.trim() || null,
        workPhone: payload.workPhone?.trim() || null,
        phone: payload.phone?.trim() || null,
        email: payload.email?.trim() || null,
        address: payload.address?.trim() || null,
        city: payload.city?.trim() || null,
        workshopName: queueItem.workshopName,
        workshopNumber: queueItem.workshopNumber,
        orient: payload.orient?.trim() || null,
        presenters: payload.presenters.map(value => value.trim()).filter(Boolean),
        insinuationDate: payload.insinuationDate,
        firstDegreePresentationDate: payload.firstDegreePresentationDate || null,
        responsibleSecretaryName: payload.responsibleSecretaryName?.trim() || null,
        reviewStatus: 'pending_grand_secretariat',
        photoAvailable: existing?.photoAvailable ?? false,
        completenessPercent: 0,
        missingRequirements: [],
        interviewSummary: payload.interviewSummary?.trim() || null,
        internalObservations: payload.internalObservations?.trim() || null,
        submittedAtUtc: existing?.submittedAtUtc ?? now,
        updatedAtUtc: now,
      }
      profile.missingRequirements = candidateMissingRequirements(profile)
      profile.completenessPercent = Math.floor(((20 - profile.missingRequirements.length) * 100) / 20)
      this.mockProfiles.set(requestId, profile)
      queueItem.firstNames = profile.firstNames
      queueItem.lastNames = [profile.paternalSurname, profile.maternalSurname].filter(Boolean).join(' ')
      queueItem.displayName = [profile.firstNames, queueItem.lastNames].filter(Boolean).join(' ')
      queueItem.profileAvailable = true
      queueItem.reviewStatus = 'pending_grand_secretariat'
      return { ...profile, presenters: [...profile.presenters] }
    }
    return this.request<CandidateIntakeProfile>(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/ficha`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
  }

  async attachPhotoVersion(requestId: string, photoVersionId: string): Promise<void> {
    if (this.useMocks) {
      const profile = this.mockProfiles.get(requestId)
      if (!profile) throw new CandidateIntakeApiHttpError(404, 'Primero debe registrar la ficha del insinuado.')
      profile.photoAvailable = true
      profile.missingRequirements = candidateMissingRequirements(profile)
      profile.completenessPercent = Math.floor(((20 - profile.missingRequirements.length) * 100) / 20)
      profile.reviewStatus = 'pending_grand_secretariat'
      profile.updatedAtUtc = new Date().toISOString()
      const queueItem = this.mockWorkshopQueue.find(item => item.ceremonyRequestId === requestId)
      if (queueItem) {
        queueItem.photoAvailable = true
        queueItem.reviewStatus = 'pending_grand_secretariat'
      }
      return
    }
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/foto`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ photoVersionId }),
    })
  }

  async uploadPhoto(requestId: string, file: File): Promise<void> {
    if (this.useMocks) {
      if (!['image/jpeg', 'image/png'].includes(file.type)) throw new Error('La fotografía debe ser JPG o PNG.')
      if (file.size <= 0 || file.size > 10_485_760) throw new Error('La fotografía debe contener información y pesar como máximo 10 MB.')
      const profile = this.mockProfiles.get(requestId)
      if (!profile) throw new CandidateIntakeApiHttpError(404, 'Primero debe registrar la ficha del insinuado.')
      this.mockPhotos.set(requestId, file)
      profile.photoAvailable = true
      profile.reviewStatus = 'pending_grand_secretariat'
      profile.updatedAtUtc = new Date().toISOString()
      profile.missingRequirements = candidateMissingRequirements(profile)
      profile.completenessPercent = Math.floor(((20 - profile.missingRequirements.length) * 100) / 20)
      const queueItem = this.mockWorkshopQueue.find(item => item.ceremonyRequestId === requestId)
      if (queueItem) { queueItem.photoAvailable = true; queueItem.reviewStatus = 'pending_grand_secretariat' }
      return
    }
    const response = await this.fetchAuthorized(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/foto/contenido`, {
      method: 'PUT',
      headers: { 'Content-Type': file.type, 'X-File-Name': encodeURIComponent(file.name) },
      body: file,
    })
    if (!response.ok) throw await this.toError(response)
  }

  async getWorkflow(requestId: string): Promise<CandidateWorkflowResponse> {
    if (this.useMocks) {
      const workflow = this.mockWorkflow(requestId)
      return cloneWorkflow(workflow)
    }
    return this.request<CandidateWorkflowResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/flujo`)
  }

  async recordInitialDeliberation(requestId: string, payload: InitialDeliberationPayload): Promise<void> {
    if (this.useMocks) {
      const profile = this.mockProfiles.get(requestId)
      if (!profile?.firstDegreePresentationDate) throw new CandidateIntakeApiHttpError(409, 'Debe registrar la presentación en 1.er grado antes de la deliberación.')
      const minimumDays = 7
      const elapsed = daysBetween(profile.firstDegreePresentationDate, payload.deliberationDate)
      if (elapsed < minimumDays) throw new CandidateIntakeApiHttpError(409, `Deben transcurrir al menos ${minimumDays} días desde la presentación en 1.er grado.`)
      const unanimous = payload.presentVoters > 0 && payload.votesInFavor === payload.presentVoters
      const workflow = this.mockWorkflow(requestId)
      workflow.initialDeliberation = demoStage(
        unanimous ? 'approved' : 'rejected',
        payload.deliberationDate,
        payload.sourceReference,
        unanimous ? 'Deliberación inicial unánime.' : 'La aprobación inicial no obtuvo unanimidad.')
      workflow.status = unanimous ? 'under_review' : 'rejected'
      const row = this.mockWorkshopQueue.find(item => item.ceremonyRequestId === requestId)
      if (row) row.requestStatus = workflow.status
      return
    }
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/deliberacion-inicial`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
  }

  async uploadInterviewDocument(
    requestId: string,
    interviewId: string,
    file: File,
    metadata: CandidateInterviewUploadMetadata,
  ): Promise<CandidateInterviewUploadResult> {
    if (this.useMocks) {
      if (!['application/pdf', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'].includes(file.type))
        throw new Error('El antecedente de entrevista debe ser PDF o DOCX.')
      return {
        interviewId,
        documentVersionId: crypto.randomUUID(),
        fileName: file.name,
        result: metadata.result,
        summary: metadata.summary,
        sizeBytes: file.size,
      }
    }
    const response = await this.fetchAuthorized(
      `/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/entrevistas/${encodeURIComponent(interviewId)}/contenido`,
      {
        method: 'PUT',
        headers: {
          'Content-Type': file.type,
          'X-File-Name': encodeURIComponent(file.name),
          'X-Interviewer': encodeURIComponent(metadata.interviewerDisplayName),
          'X-Interview-Summary': encodeURIComponent(metadata.summary),
          'X-Interview-Result': metadata.result,
          'X-Interview-Date': metadata.interviewDate,
        },
        body: file,
      },
    )
    if (!response.ok) throw await this.toError(response)
    return response.json() as Promise<CandidateInterviewUploadResult>
  }

  async recordInterviewPackage(requestId: string, payload: InterviewPackagePayload): Promise<void> {
    if (this.useMocks) {
      const workflow = this.mockWorkflow(requestId)
      if (workflow.initialDeliberation?.status !== 'approved' || !workflow.publication)
        throw new CandidateIntakeApiHttpError(409, 'La deliberación y publicación deben estar aprobadas antes de registrar entrevistas.')
      const complete = payload.interviews.length >= 3 &&
        payload.confidentialQuestionnaireAvailable && Boolean(payload.confidentialQuestionnaireReference?.trim()) &&
        payload.autobiographyAvailable && Boolean(payload.autobiographyReference?.trim())
      if (!complete) throw new CandidateIntakeApiHttpError(400, 'El expediente requiere tres entrevistas, cuestionario confidencial y autobiografía.')
      workflow.interviewPackage = demoStage('approved', payload.asOfDate, payload.interviews.map(item => item.documentVersionId).join(' | '), 'Paquete de entrevistas y antecedentes completo.')
      return
    }
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/antecedentes`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
  }

  async recordThirdDegreeReview(requestId: string, payload: ThirdDegreeReviewPayload): Promise<void> {
    if (this.useMocks) {
      const workflow = this.mockWorkflow(requestId)
      if (workflow.interviewPackage?.status !== 'approved') throw new CandidateIntakeApiHttpError(409, 'Las entrevistas deben estar validadas antes de la revisión de 3.er grado.')
      const totalsOk = payload.presentVoters > 0 &&
        payload.votesInFavor + payload.votesAgainst + payload.abstentions === payload.presentVoters
      if (!totalsOk) throw new CandidateIntakeApiHttpError(400, 'La suma de votos debe coincidir con las personas presentes.')
      workflow.thirdDegreeReview = demoStage(payload.openVoteApproved ? 'approved' : 'rejected', payload.reviewDate, payload.sourceReference, payload.openVoteApproved ? 'Votación abierta favorable.' : 'Votación abierta desfavorable.')
      workflow.status = payload.openVoteApproved ? 'under_review' : 'rejected'
      return
    }
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/revision-tercer-grado`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
  }

  async recordFinalBallot(requestId: string, payload: FinalBallotPayload): Promise<void> {
    if (this.useMocks) {
      const workflow = this.mockWorkflow(requestId)
      if (workflow.thirdDegreeReview?.status !== 'approved' || !workflow.publication)
        throw new CandidateIntakeApiHttpError(409, 'La revisión de 3.er grado y la publicación deben estar aprobadas antes del balotaje.')
      if (daysBetween(workflow.publication.publishedFromUtc.slice(0, 10), payload.ballotDate) < workflow.publication.requiredDays)
        throw new CandidateIntakeApiHttpError(409, `Deben transcurrir al menos ${workflow.publication.requiredDays} días corridos desde la publicación.`)
      workflow.finalBallot = demoStage(payload.ballotApproved ? 'approved' : 'rejected', payload.ballotDate, payload.sourceReference, payload.ballotApproved ? 'Balotaje definitivo favorable.' : 'Balotaje definitivo desfavorable.')
      workflow.status = payload.ballotApproved ? 'under_review' : 'rejected'
      return
    }
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/balotaje`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
  }

  async submitInitiationRequest(requestId: string, payload: SubmitInitiationPayload): Promise<void> {
    if (this.useMocks) {
      const workflow = this.mockWorkflow(requestId)
      if (workflow.finalBallot?.status !== 'approved') throw new CandidateIntakeApiHttpError(409, 'El balotaje definitivo debe estar aprobado.')
      workflow.initiationRequest = demoStage('approved', payload.submissionDate, payload.sourceReference, `Solicitud preparada por ${payload.secretaryDisplayName}.`)
      workflow.status = 'under_review'
      const row = this.mockWorkshopQueue.find(item => item.ceremonyRequestId === requestId)
      if (row) { row.proposedDate = payload.proposedCeremonyDate; row.requestStatus = 'under_review' }
      return
    }
    await this.request(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/solicitud-iniciacion`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
  }

  private mockWorkflow(requestId: string): CandidateWorkflowResponse {
    const existing = this.mockWorkflows.get(requestId)
    if (existing) return existing
    const created: CandidateWorkflowResponse = {
      requestId,
      status: 'under_review',
      initialDeliberation: null,
      interviewPackage: null,
      thirdDegreeReview: null,
      finalBallot: null,
      initiationRequest: null,
      publication: null,
    }
    this.mockWorkflows.set(requestId, created)
    return created
  }

  async review(requestId: string, decision: CandidateReviewDecision, notes?: string): Promise<void> {
    if (this.useMocks) {
      const item = this.mockQueue.find(value => value.ceremonyRequestId === requestId)
      if (item) item.reviewStatus = decision
      const profile = this.mockProfiles.get(requestId)
      if (profile) {
        profile.reviewStatus = decision
        profile.updatedAtUtc = new Date().toISOString()
        profile.internalObservations = notes?.trim() || profile.internalObservations
      }
      const workshopItem = this.mockWorkshopQueue.find(value => value.ceremonyRequestId === requestId)
      if (workshopItem) workshopItem.reviewStatus = decision
      return
    }
    await this.request(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/revision-publicacion-insinuado`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ decision, sourceReference: 'gran-secretaria-ui', notes: notes?.trim() || null }),
    })
  }

  async approveAndPublish(requestId: string): Promise<void> {
    if (this.useMocks) {
      const profile = this.mockProfiles.get(requestId)
      if (profile?.missingRequirements.length) throw new CandidateIntakeApiHttpError(409, `La ficha no está completa: ${profile.missingRequirements.join(', ')}.`)
      const workflow = this.mockWorkflow(requestId)
      if (workflow.initialDeliberation?.status !== 'approved')
        throw new CandidateIntakeApiHttpError(409, 'La deliberación inicial debe estar aprobada antes de publicar al insinuado.')
      const item = this.mockQueue.find(value => value.ceremonyRequestId === requestId)
      if (item) item.reviewStatus = 'approved'
      if (profile) {
        profile.reviewStatus = 'approved'
        profile.updatedAtUtc = new Date().toISOString()
      }
      const workshopItem = this.mockWorkshopQueue.find(value => value.ceremonyRequestId === requestId)
      if (workshopItem) workshopItem.reviewStatus = 'approved'
      workflow.publication = {
        id: crypto.randomUUID(),
        status: 'published',
        publishedFromUtc: '2026-08-20T15:00:00Z',
        publishedUntilUtc: null,
        requiredDays: 20,
        ruleCode: 'initiation.publication.minimum_days',
      }
      return
    }
    await this.request(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/aprobar-publicacion-insinuado`, { method: 'POST' })
  }

  async getPrivatePhoto(requestId: string): Promise<Blob | null> {
    if (this.useMocks) return this.mockPhotos.get(requestId) ?? null
    const response = await this.fetchAuthorized(`/api/insinuados/solicitudes/${encodeURIComponent(requestId)}/foto`, { headers: { Accept: 'image/jpeg,image/png' } })
    if (response.status === 404) return null
    if (!response.ok) throw await this.toError(response)
    return response.blob()
  }

  async getPublishedPhoto(photoUrl: string): Promise<Blob | null> {
    if (this.useMocks) return null
    if (!photoUrl.startsWith('/api/candidate-publications/')) throw new Error('La ruta de fotografía publicada no es válida.')
    const response = await this.fetchAuthorized(photoUrl, { headers: { Accept: 'image/jpeg,image/png' } })
    if (response.status === 404) return null
    if (!response.ok) throw await this.toError(response)
    return response.blob()
  }

  private async request<T = unknown>(path: string, init: RequestInit = {}): Promise<T> {
    const response = await this.fetchAuthorized(path, init)
    if (!response.ok) throw await this.toError(response)
    if (response.status === 204) return undefined as T
    return response.json() as Promise<T>
  }

  private async fetchAuthorized(path: string, init: RequestInit): Promise<Response> {
    const headers = new Headers(init.headers)
    if (!headers.has('Accept')) headers.set('Accept', 'application/json')
    const token = await this.getAccessToken?.()
    if (!token) throw new Error('Debe ingresar para consultar el expediente de insinuados.')
    headers.set('Authorization', `Bearer ${token}`)
    return fetch(`${this.baseUrl}${path}`, { ...init, credentials: 'omit', redirect: 'error', cache: 'no-store', headers })
  }

  private async toError(response: Response): Promise<CandidateIntakeApiHttpError> {
    if (response.status === 401) await this.onUnauthorized?.()
    let message = ''
    try {
      const body = await response.clone().json() as { message?: string }
      message = typeof body.message === 'string' ? body.message : ''
    } catch { /* respuesta sin JSON */ }
    if (response.status === 403) message = 'Su cuenta no tiene permiso para acceder a este expediente.'
    return new CandidateIntakeApiHttpError(response.status, message || `La API respondió ${response.status} ${response.statusText}.`)
  }
}

export function createDefaultCandidateIntakeApiClient(getAccessToken?: AccessTokenProvider, onUnauthorized?: () => Promise<void>): CandidateIntakeApiClient {
  const baseUrl = import.meta.env.VITE_API_BASE_URL ?? ''
  const useMocks = import.meta.env.VITE_USE_MOCKS === 'true'
  const url = new URL(baseUrl || '/', window.location.origin)
  if (url.origin !== window.location.origin || url.username || url.password || url.search || url.hash) {
    throw new Error('La API debe usar el mismo origen mediante el proxy institucional.')
  }
  return new CandidateIntakeApiClient({ baseUrl, useMocks, getAccessToken, onUnauthorized })
}

function candidateMissingRequirements(profile: CandidateIntakeProfile): string[] {
  return [
    [profile.firstNames, 'Nombres'], [profile.paternalSurname, 'Apellido paterno'], [profile.rutOrInstitutionalId, 'RUT o identificación'],
    [profile.birthDate, 'Fecha de nacimiento'], [profile.nationality, 'Nacionalidad'], [profile.civilStatus, 'Estado civil'],
    [profile.phone, 'Teléfono personal'], [profile.email, 'Correo electrónico'], [profile.address, 'Dirección personal'], [profile.city, 'Ciudad'],
    [profile.occupation, 'Actividad, profesión u oficio'], [profile.employerName, 'Empleador'], [profile.workAddress, 'Dirección laboral'],
    [profile.workPosition, 'Cargo o función'], [profile.workPhone, 'Teléfono laboral'], [profile.orient, 'Oriente'],
    [profile.presenters.length ? 'sí' : '', 'Presentantes'], [profile.firstDegreePresentationDate, 'Fecha de presentación en primer grado'],
    [profile.responsibleSecretaryName, 'Secretario responsable'], [profile.photoAvailable ? 'sí' : '', 'Fotografía tipo pasaporte'],
  ].filter(([value]) => !value).map(([, label]) => label as string)
}
