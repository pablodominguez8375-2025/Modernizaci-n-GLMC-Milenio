import type { MuseumEntry, MuseumEntryInput, MuseumManagementFilter, MuseumManagementPage, PmgmApiClient } from './pmgmApi'
import { MuseumFilesClient } from './museumFiles'
import { MuseumDemo, seedMuseumEntry } from './museumDemo'

type Fetcher = (path: string, init?: RequestInit, accept?: string) => Promise<Response>
/** Operaciones que usa el editor compartido por el Museo y las Novedades. */
export type PublicationApi = Pick<PmgmApiClient, 'getMuseumEntries' | 'getMuseumEntry' | 'getMuseumManagement' | 'createMuseumEntry' | 'updateMuseumEntry' | 'publishMuseumEntry' | 'unpublishMuseumEntry' | 'deleteMuseumEntry'>

const BASE = '/api/comunicaciones/novedades'
const KIND = 'order_news'

const demo = new MuseumDemo([
  seedMuseumEntry({ id: 'novedad-demo-1', kind: KIND, title: 'Calendario de actividades del primer semestre', summary: 'Ya están disponibles las fechas de las actividades de nuestra Orden (texto de demostración).', body: 'Contenido de ejemplo. En el sistema real, Comunicaciones redacta aquí la novedad completa.\n\nEl texto admite varios párrafos y una o más fotos.', publishedAtUtc: '2026-12-28T12:00:00Z', imagePlacement: 'right' }),
  seedMuseumEntry({ id: 'novedad-demo-2', kind: KIND, title: 'Jornada solidaria de los Talleres', summary: 'Resumen sintético de una actividad solidaria.', body: 'Contenido de ejemplo de una segunda novedad.', publishedAtUtc: '2026-12-15T12:00:00Z' }),
  seedMuseumEntry({ id: 'novedad-demo-3', kind: KIND, title: 'Borrador de novedad', summary: 'Aún no la ve ningún hermano.', status: 'draft', publishedAtUtc: null }),
])

/** Novedades de Comunicaciones: el mismo motor del Museo (texto, fotos, vista previa y aviso), con contenidos y permisos propios. */
export class OrderNewsClient implements PublicationApi {
  readonly files: MuseumFilesClient
  constructor(private readonly fetcher: Fetcher, private readonly useMocks: boolean) { this.files = new MuseumFilesClient(fetcher, useMocks, BASE) }

  private async call<T>(path: string, method: string, body: unknown, run: (d: MuseumDemo) => T): Promise<T> {
    if (this.useMocks) return run(demo)
    const init: RequestInit = body === undefined ? { method } : { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
    return (await this.fetcher(`${BASE}${path}`, init)).json() as Promise<T>
  }

  async getMuseumEntries(): Promise<MuseumEntry[]> { return (await this.call('', 'GET', undefined, d => ({ items: d.list() }))).items }
  getMuseumEntry(id: string): Promise<MuseumEntry> { return this.call(`/${encodeURIComponent(id)}`, 'GET', undefined, d => d.get(id)) }
  getMuseumManagement(f: MuseumManagementFilter = {}): Promise<MuseumManagementPage> {
    const q = new URLSearchParams({ pagina: String(f.page ?? 1), tamano: String(f.pageSize ?? 10) })
    if (f.status) q.set('estado', f.status)
    if (f.degree) q.set('grado', String(f.degree))
    if (f.q?.trim()) q.set('q', f.q.trim())
    return this.call(`/gestion?${q}`, 'GET', undefined, d => d.manage({ ...f, kind: undefined }))
  }
  createMuseumEntry(input: MuseumEntryInput): Promise<MuseumEntry> { const p = { ...input, kind: KIND }; return this.call('', 'POST', p, d => d.create(p)) }
  updateMuseumEntry(id: string, input: MuseumEntryInput): Promise<MuseumEntry> { const p = { ...input, kind: KIND }; return this.call(`/${encodeURIComponent(id)}`, 'PUT', p, d => d.update(id, p)) }
  async publishMuseumEntry(id: string, notify: boolean): Promise<MuseumEntry> { return (await this.call(`/${encodeURIComponent(id)}/publicar`, 'POST', { notify }, d => ({ entry: d.publish(id, notify) }))).entry }
  unpublishMuseumEntry(id: string): Promise<MuseumEntry> { return this.call(`/${encodeURIComponent(id)}/despublicar`, 'POST', undefined, d => d.unpublish(id)) }
  async deleteMuseumEntry(id: string): Promise<void> { await this.call(`/${encodeURIComponent(id)}`, 'DELETE', undefined, d => { d.remove(id); return {} }) }
}
