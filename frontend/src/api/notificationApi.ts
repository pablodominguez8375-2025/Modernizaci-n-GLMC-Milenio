import { demoGeneratedNotices } from './notificationDemoStore'

export interface NotificationInboxItem {
  id: string
  typeCode: string
  subject: string
  body: string
  actionUrl: string | null
  classification: string
  mandatory: boolean
  actionRequired: boolean
  actionStatus: 'pending' | 'approved' | 'rejected' | 'observed' | null
  relatedResourceType: string | null
  relatedResourceId: string | null
  createdAtUtc: string
  readAtUtc: string | null
}

/**
 * Demo pública: a quién le llega cada aviso. En el sistema real el backend entrega a cada persona solo sus
 * propios avisos (/api/notifications/me); aquí se imita ese reparto para que la demo muestre lo que corresponde.
 * 'todos' = cualquier perfil · 'gestion' = perfiles con funciones de gestión · 'administrador' = Administrador del sistema.
 */
export const demoNoticeAudience: Record<string, 'todos' | 'gestion' | 'administrador'> = {
  'candidate.publication.approved': 'todos',
  'calendar.space.reserved': 'todos',
  'calendar.activity.published': 'todos',
  'initiation.approval.required': 'gestion',
  'ceremony.authorized': 'gestion',
  'candidate.publication.deadline': 'gestion',
  'lodge.minutes.approved': 'gestion',
  'privacy.retention.review': 'administrador',
  'grandarchive.official.published': 'todos',
  'communications.news.published': 'todos',
}
export function demoNoticeVisible(typeCode: string, profileKey: string): boolean {
  const audience = demoNoticeAudience[typeCode] ?? 'gestion'
  if (audience === 'todos') return true
  if (profileKey === 'brother') return false
  if (audience === 'administrador') return profileKey === 'systemAdmin'
  return true
}

export type AccessTokenProvider = () => Promise<string | null>

export interface NotificationApiClientOptions {
  baseUrl?: string
  getAccessToken?: AccessTokenProvider
  useMocks?: boolean
  onUnauthorized?: () => Promise<void>
}

class NotificationApiHttpError extends Error {
  constructor(readonly status: number, message: string) {
    super(message)
    this.name = 'NotificationApiHttpError'
  }
}

const demoInbox: NotificationInboxItem[] = [
  {
    id: '9a000007-0000-0000-0000-000000000007',
    typeCode: 'grandarchive.official.published',
    subject: 'Nuevo documento oficial',
    body: 'Decreto publicado en Documentos oficiales: Decreto N.º 14 · Calendario de la Gran Asamblea 2026.',
    actionUrl: '/official-documents',
    classification: 'internal',
    mandatory: false,
    actionRequired: false,
    actionStatus: null,
    relatedResourceType: 'grand_archive_record',
    relatedResourceId: 'ga-demo-2',
    createdAtUtc: '2026-10-23T15:00:00Z',
    readAtUtc: null,
  },
  {
    id: '9a000006-0000-0000-0000-000000000006',
    typeCode: 'candidate.publication.approved',
    subject: 'Nueva insinuación publicada',
    body: 'Gran Secretaría aprobó la ficha de Persona Demostrativa Uno, presentada por Taller Demostrativo Nº 1. Revise la publicación institucional.',
    actionUrl: '/candidates',
    classification: 'internal',
    mandatory: false,
    actionRequired: true,
    actionStatus: 'pending',
    relatedResourceType: 'ceremony_request',
    relatedResourceId: 'eeeeeeee-2222-2222-2222-222222222222',
    createdAtUtc: '2026-09-10T15:05:00Z',
    readAtUtc: null,
  },
  {
    id: '9a000007-0000-0000-0000-000000000007',
    typeCode: 'initiation.approval.required',
    subject: 'Aprobación requerida: solicitud de Iniciación',
    body: 'El expediente INI-DEMO-2026-001 espera su decisión. Revise insinuado, entrevistas, tenidas, balotaje y validaciones antes de aprobar, observar o rechazar.',
    actionUrl: '/initiation-circuit?caseId=INI-DEMO-2026-001&stage=7',
    classification: 'restricted',
    mandatory: true,
    actionRequired: true,
    actionStatus: 'pending',
    relatedResourceType: 'ceremony_request',
    relatedResourceId: 'eeeeeeee-2222-2222-2222-222222222222',
    createdAtUtc: '2026-09-12T14:05:00Z',
    readAtUtc: null,
  },
  {
    id: '9a000001-0000-0000-0000-000000000001',
    typeCode: 'ceremony.authorized',
    subject: 'Ceremonia autorizada',
    body: 'La solicitud de Aumento de Salario del Taller Libertad Nº 23 fue autorizada por Gran Secretaría y quedó incorporada al calendario institucional.',
    actionUrl: '/ceremonies',
    classification: 'internal',
    mandatory: true,
    actionRequired: false,
    actionStatus: null,
    relatedResourceType: null,
    relatedResourceId: null,
    createdAtUtc: '2026-09-09T13:20:00Z',
    readAtUtc: null,
  },
  {
    id: '9a000009-0000-0000-0000-000000000009',
    typeCode: 'calendar.activity.published',
    subject: 'Nueva actividad para su grado: Docencia de Aprendices',
    body: 'Comunicaciones publicó una actividad para el grado Aprendiz en el calendario institucional. Puede agregarla a su calendario de Google, Outlook u otro.',
    actionUrl: '/calendar',
    classification: 'internal',
    mandatory: false,
    actionRequired: false,
    actionStatus: null,
    relatedResourceType: 'calendar_event',
    relatedResourceId: 'ca100002-0000-0000-0000-000000000002',
    createdAtUtc: new Date().toISOString(),
    readAtUtc: null,
  },
  {
    id: '9a000002-0000-0000-0000-000000000002',
    typeCode: 'candidate.publication.deadline',
    subject: 'Plazo de publicación próximo a cumplirse',
    body: 'Un insinuado del Taller Demostrativo Nº 1 completará el período mínimo de publicación dentro de los próximos días.',
    actionUrl: '/candidates',
    classification: 'internal',
    mandatory: false,
    actionRequired: false,
    actionStatus: null,
    relatedResourceType: null,
    relatedResourceId: null,
    createdAtUtc: '2026-09-09T11:10:00Z',
    readAtUtc: null,
  },
  {
    id: '9a000003-0000-0000-0000-000000000003',
    typeCode: 'calendar.space.reserved',
    subject: 'Templo Principal reservado',
    body: 'La reserva del Templo Principal para la ceremonia del 18 de septiembre quedó confirmada y sin conflictos detectados.',
    actionUrl: '/calendar',
    classification: 'internal',
    mandatory: false,
    actionRequired: false,
    actionStatus: null,
    relatedResourceType: null,
    relatedResourceId: null,
    createdAtUtc: '2026-09-08T19:45:00Z',
    readAtUtc: null,
  },
  {
    id: '9a000004-0000-0000-0000-000000000004',
    typeCode: 'privacy.retention.review',
    subject: 'Revisión de retención documental',
    body: 'Existe una revisión programada de conservación documental conforme al manifiesto de privacidad y Ley 21.719.',
    actionUrl: '/documents',
    classification: 'confidential',
    mandatory: true,
    actionRequired: true,
    actionStatus: 'pending',
    relatedResourceType: 'document_retention_review',
    relatedResourceId: 'retention-demo-2026',
    createdAtUtc: '2026-09-08T15:30:00Z',
    readAtUtc: '2026-09-08T17:00:00Z',
  },
  {
    id: '9a000005-0000-0000-0000-000000000005',
    typeCode: 'lodge.minutes.approved',
    subject: 'Acta aprobada',
    body: 'La última versión del acta de Tenida Regular fue aprobada y quedó preservada con historial de versiones.',
    actionUrl: '/lodge',
    classification: 'internal',
    mandatory: false,
    actionRequired: false,
    actionStatus: null,
    relatedResourceType: null,
    relatedResourceId: null,
    createdAtUtc: '2026-09-07T22:10:00Z',
    readAtUtc: '2026-09-08T09:00:00Z',
  },
]

export class NotificationApiClient {
  private readonly baseUrl: string
  private readonly getAccessToken?: AccessTokenProvider
  readonly useMocks: boolean
  private readonly onUnauthorized?: () => Promise<void>
  private readonly mockInbox = demoInbox.map(item => ({ ...item }))
  private mockProfileKey: string | null = null

  constructor(options: NotificationApiClientOptions = {}) {
    this.baseUrl = (options.baseUrl ?? '').replace(/\/$/, '')
    this.getAccessToken = options.getAccessToken
    this.useMocks = options.useMocks ?? false
    this.onUnauthorized = options.onUnauthorized
  }

  /** Solo demo: perfil con el que se mira la bandeja. */
  setMockProfile(profileKey: string) { this.mockProfileKey = profileKey }

  async getMine(filters: { unreadOnly?: boolean; limit?: number } = {}): Promise<NotificationInboxItem[]> {
    if (this.useMocks) {
      const unreadOnly = filters.unreadOnly ?? false
      const limit = Math.max(1, Math.min(filters.limit ?? 50, 100))
      return [...demoGeneratedNotices, ...this.mockInbox]
        .filter(item => this.mockProfileKey === null || demoNoticeVisible(item.typeCode, this.mockProfileKey))
        .filter(item => !unreadOnly || item.readAtUtc === null)
        .slice(0, limit)
        .map(item => this.mockProfileKey === 'brother' ? { ...item, mandatory: false, actionRequired: false, actionStatus: null } : { ...item })
    }

    const query = new URLSearchParams()
    query.set('unreadOnly', String(filters.unreadOnly ?? false))
    query.set('limit', String(filters.limit ?? 50))
    return this.request<NotificationInboxItem[]>(`/api/notifications/me?${query}`)
  }

  async markRead(messageId: string): Promise<void> {
    if (this.useMocks) {
      const item = [...demoGeneratedNotices, ...this.mockInbox].find(value => value.id === messageId)
      if (item && item.readAtUtc === null) item.readAtUtc = new Date().toISOString()
      return
    }
    await this.request<void>(`/api/notifications/${encodeURIComponent(messageId)}/read`, { method: 'POST' }, false)
  }

  private async request<T>(path: string, init: RequestInit = {}, expectsJson = true): Promise<T> {
    const headers = new Headers(init.headers)
    headers.set('Accept', 'application/json')
    const token = await this.getAccessToken?.()
    if (!token) throw new Error('Debe ingresar para consultar las notificaciones institucionales.')
    headers.set('Authorization', `Bearer ${token}`)
    const response = await fetch(`${this.baseUrl}${path}`, { ...init, credentials: 'omit', redirect: 'error', cache: 'no-store', headers })
    if (!response.ok) {
      if (response.status === 401) await this.onUnauthorized?.()
      let message = ''
      try {
        const body = await response.clone().json() as { message?: string }
        message = typeof body.message === 'string' ? body.message : ''
      } catch { /* respuesta sin JSON */ }
      if (response.status === 403) message = 'Su cuenta no tiene permiso para realizar esta operación.'
      throw new NotificationApiHttpError(response.status, message || `La API respondió ${response.status} ${response.statusText}.`)
    }
    if (!expectsJson || response.status === 204) return undefined as T
    return response.json() as Promise<T>
  }
}

export function createDefaultNotificationApiClient(getAccessToken?: AccessTokenProvider, onUnauthorized?: () => Promise<void>): NotificationApiClient {
  const baseUrl = import.meta.env.VITE_API_BASE_URL ?? ''
  const useMocks = import.meta.env.VITE_USE_MOCKS === 'true'
  const url = new URL(baseUrl || '/', window.location.origin)
  if (url.origin !== window.location.origin || url.username || url.password || url.search || url.hash) {
    throw new Error('La API debe usar el mismo origen mediante el proxy institucional.')
  }
  return new NotificationApiClient({ baseUrl, useMocks, getAccessToken, onUnauthorized })
}
