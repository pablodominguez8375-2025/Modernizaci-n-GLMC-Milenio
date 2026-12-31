import type { MuseumEntry, MuseumEntryInput, MuseumManagementFilter, MuseumManagementPage, PmgmApiClient } from './pmgmApi'
import { MuseumFilesClient } from './museumFiles'
import { santiagoLocalToUtcIso } from '../calendarExport'
import { demoPublished } from './calendarDemoStore'
import { demoGeneratedNotices } from './notificationDemoStore'
import { meetingLabel, newsCalendarEvent } from '../newsMeeting'
import { demoCollaborations } from './areaCollaborators'
import { MuseumDemo, seedMuseumEntry } from './museumDemo'

type Fetcher = (path: string, init?: RequestInit, accept?: string) => Promise<Response>
/** Operaciones que usa el editor compartido por el Museo y las Novedades. */
export type PublicationApi = Pick<PmgmApiClient, 'getMuseumEntries' | 'getMuseumEntry' | 'getMuseumManagement' | 'createMuseumEntry' | 'updateMuseumEntry' | 'publishMuseumEntry' | 'unpublishMuseumEntry' | 'deleteMuseumEntry'>

/** Demostración: lo mismo que hace el servidor, el evento con fecha entra en la Agenda y sale al retirarlo. */
function syncDemoAgenda(entry: MuseumEntry | null, id: string) {
  const index = demoPublished.findIndex(x => x.sourceEntityType === 'order-news' && x.sourceEntityId === id)
  if (index >= 0) demoPublished.splice(index, 1)
  const event = entry?.status === 'published' ? newsCalendarEvent(entry) : null
  if (event) demoPublished.push(event)
}

function demoNotice(entry: MuseumEntry) {
  const when = meetingLabel(entry)
  demoGeneratedNotices.unshift({
    id: `aviso-${entry.id}`, typeCode: 'communications.news.published', subject: `Novedades de la Orden: ${entry.title}`,
    body: `Comunicaciones publicó una novedad: «${entry.title}».${when ? ` Evento presencial: ${when}${entry.meetingPlace ? `, ${entry.meetingPlace}` : ''}.` : ''} Puede leerla en el menú Comunicaciones, categoría Novedades.`,
    actionUrl: `/novedades/${entry.id}`, classification: 'internal', mandatory: false, actionRequired: false, actionStatus: null,
    relatedResourceType: 'museum_entry', relatedResourceId: entry.id, createdAtUtc: new Date().toISOString(), readAtUtc: null,
  })
}

/** Lo que la persona puede hacer en Novedades: administrar todo, o las acciones que Comunicaciones le delegó como colaborador. */
export interface NewsRights { manage: boolean; actions: string[] }
const ALL = ['view', 'create', 'write', 'edit', 'delete']

const BASE = '/api/comunicaciones/novedades'
const KIND = 'order_news'

/** Evento de ejemplo siempre próximo: dentro de dos semanas, de 19:30 a 21:00. */
function demoMeeting() {
  const day = new Date(Date.now() + 14 * 86_400_000).toISOString().slice(0, 10)
  return { meetingStartsAtUtc: santiagoLocalToUtcIso(day, '19:30'), meetingEndsAtUtc: santiagoLocalToUtcIso(day, '21:00'), meetingPlace: 'Templo Principal' }
}

const demo = new MuseumDemo([
  seedMuseumEntry({ id: 'novedad-demo-1', kind: KIND, title: 'Calendario de actividades del primer semestre', summary: 'Ya están disponibles las fechas de las actividades de nuestra Orden (texto de demostración).', body: 'Contenido de ejemplo. En el sistema real, Comunicaciones redacta aquí la novedad completa.\n\nEl texto admite varios párrafos y una o más fotos.', publishedAtUtc: '2026-12-28T12:00:00Z', imagePlacement: 'right' }),
  seedMuseumEntry({ id: 'novedad-demo-evento', kind: KIND, title: 'Encuentro de Talleres (evento de ejemplo)', summary: 'Actividad presencial de demostración, con fecha y lugar.', body: 'Contenido de ejemplo de un evento presencial.', publishedAtUtc: '2026-12-20T12:00:00Z', ...demoMeeting() }),
  seedMuseumEntry({ id: 'novedad-demo-2', kind: KIND, title: 'Jornada solidaria de los Talleres', summary: 'Resumen sintético de una actividad solidaria.', body: 'Contenido de ejemplo de una segunda novedad.', publishedAtUtc: '2026-12-15T12:00:00Z' }),
  seedMuseumEntry({ id: 'novedad-demo-3', kind: KIND, title: 'Borrador de novedad', summary: 'Aún no la ve ningún hermano.', status: 'draft', publishedAtUtc: null }),
])

/** Demostración: Comunicaciones administra; un perfil nombrado colaborador prepara borradores, igual que en el servidor. */
export function demoNewsRights(subject: string, manage: boolean): NewsRights {
  if (manage) return { manage: true, actions: ALL }
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date())
  const mine = demoCollaborations.items.filter(x => x.isActive && x.area === 'communications' && x.category === 'order_news' && x.subject === subject && x.effectiveFrom <= today && (!x.effectiveTo || x.effectiveTo >= today))
  return { manage: false, actions: ALL.filter(a => mine.some(x => (x.actions as string[]).includes(a))) }
}

/** Novedades de Comunicaciones: el mismo motor del Museo (texto, fotos, vista previa y aviso), con contenidos y permisos propios. */
export class OrderNewsClient implements PublicationApi {
  readonly files: MuseumFilesClient
  /** Derechos informados por el servidor con el último listado. */
  rights: NewsRights = { manage: false, actions: [] }
  constructor(private readonly fetcher: Fetcher, private readonly useMocks: boolean, private readonly demoRights: () => NewsRights = () => ({ manage: true, actions: ALL })) { this.files = new MuseumFilesClient(fetcher, useMocks, BASE) }

  private async call<T>(path: string, method: string, body: unknown, run: (d: MuseumDemo) => T): Promise<T> {
    if (this.useMocks) return run(demo)
    const init: RequestInit = body === undefined ? { method } : { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
    return (await this.fetcher(`${BASE}${path}`, init)).json() as Promise<T>
  }

  async getMuseumEntries(): Promise<MuseumEntry[]> {
    const page = await this.call<{ items: MuseumEntry[]; rights?: NewsRights }>('', 'GET', undefined, d => ({ items: d.list(), rights: this.demoRights() }))
    this.rights = page.rights ?? { manage: false, actions: [] }
    return page.items
  }
  getMuseumEntry(id: string): Promise<MuseumEntry> { return this.call(`/${encodeURIComponent(id)}`, 'GET', undefined, d => d.get(id)) }
  getMuseumManagement(f: MuseumManagementFilter = {}): Promise<MuseumManagementPage> {
    const q = new URLSearchParams({ pagina: String(f.page ?? 1), tamano: String(f.pageSize ?? 10) })
    if (f.status) q.set('estado', f.status)
    if (f.degree) q.set('grado', String(f.degree))
    if (f.q?.trim()) q.set('q', f.q.trim())
    return this.call(`/gestion?${q}`, 'GET', undefined, d => d.manage({ ...f, kind: undefined }))
  }
  createMuseumEntry(input: MuseumEntryInput): Promise<MuseumEntry> { const p = { ...input, kind: KIND }; return this.call('', 'POST', p, d => d.create(p)) }
  updateMuseumEntry(id: string, input: MuseumEntryInput): Promise<MuseumEntry> { const p = { ...input, kind: KIND }; return this.call(`/${encodeURIComponent(id)}`, 'PUT', p, d => { const e = d.update(id, p); syncDemoAgenda(e, id); return e }) }
  async publishMuseumEntry(id: string, notify: boolean): Promise<MuseumEntry> { return (await this.call(`/${encodeURIComponent(id)}/publicar`, 'POST', { notify }, d => { const first = !d.all().find(x => x.id === id)?.notifiedAtUtc; const entry = d.publish(id, notify); syncDemoAgenda(entry, id); if (notify && first) demoNotice(entry); return { entry } })).entry }
  unpublishMuseumEntry(id: string): Promise<MuseumEntry> { return this.call(`/${encodeURIComponent(id)}/despublicar`, 'POST', undefined, d => { const e = d.unpublish(id); syncDemoAgenda(null, id); return e }) }
  async deleteMuseumEntry(id: string): Promise<void> { await this.call(`/${encodeURIComponent(id)}`, 'DELETE', undefined, d => { d.remove(id); return {} }) }
}
