import type { MuseumEntry, MuseumEntryInput, MuseumManagementFilter, MuseumManagementPage } from './pmgmApi'

/**
 * Demo del Museo: mismas reglas y mensajes que la API real (MuseumEndpoints/MuseumRules), con datos sintéticos.
 * La demo lee como Maestro (ve todo lo publicado); en el sistema real cada Hermano ve lo publicado para su grado.
 */
const PERSON_CATEGORIES = ['founder', 'grand_master', 'pioneer', 'benefactor', 'other']
const KINDS = ['news', 'person', 'milestone', 'album', 'museum_history']
export const HISTORY_EXISTS = 'La Historia del Museo ya existe: edítela en lugar de crear otra.'
const PLACEMENTS = ['top', 'left', 'right']

export function validateMuseumEntry(input: MuseumEntryInput): string | null {
  if (!input.kind || (input.kind !== 'order_news' && !KINDS.includes(input.kind))) return 'Elija el tipo de contenido: noticia, persona destacada, hito histórico de la Gran Logia Mixta, galería o historia del Museo.'
  const title = input.title?.trim() ?? ''
  if (title.length < 3 || title.length > 200) return 'Escriba un título de 3 a 200 caracteres.'
  if ((input.summary?.trim().length ?? 0) > 500) return 'El resumen admite hasta 500 caracteres.'
  if ((input.body?.length ?? 0) > 20000) return 'El texto admite hasta 20.000 caracteres.'
  const degree = input.minimumDegree ?? 1
  if (degree < 1 || degree > 3) return 'El grado mínimo debe ser Aprendiz, Compañero o Maestro.'
  if (input.imagePlacement && !PLACEMENTS.includes(input.imagePlacement)) return 'La fotografía puede ir arriba, a la izquierda o a la derecha del texto.'
  const place = input.meetingPlace?.trim() ?? ''
  if (input.meetingStartsAtUtc || input.meetingEndsAtUtc || place) {
    if (input.kind !== 'order_news') return 'Solo una novedad de Comunicaciones lleva evento presencial.'
    if (!input.meetingStartsAtUtc || !input.meetingEndsAtUtc) return 'Indique la fecha, la hora de inicio y la hora de término del evento.'
    if (input.meetingEndsAtUtc <= input.meetingStartsAtUtc) return 'La hora de término del evento debe ser posterior a la de inicio.'
    if (place.length < 3 || place.length > 200) return 'Indique el lugar del evento en 3 a 200 caracteres.'
  }
  const yearOk = (y?: number | null) => y == null || (y >= 1700 && y <= 2100)
  if (input.kind === 'person') {
    if (!input.category || !PERSON_CATEGORIES.includes(input.category)) return 'Elija la categoría de la persona destacada.'
    if (!yearOk(input.birthYear) || !yearOk(input.deathYear)) return 'Los años deben estar entre 1700 y 2100.'
    if (input.birthYear != null && input.deathYear != null && input.deathYear < input.birthYear) return 'El año de fallecimiento no puede ser anterior al de nacimiento.'
  } else if (input.kind === 'milestone') {
    if (input.eventYear == null || !yearOk(input.eventYear)) return 'Indique el año del hito histórico (1700 a 2100).'
  }
  return null
}

export const seedMuseumEntry = (e: Partial<MuseumEntry> & Pick<MuseumEntry, 'id' | 'kind' | 'title'>): MuseumEntry => ({
  summary: null, body: null, sources: null, category: null, birthYear: null, deathYear: null, eventYear: null, eventYearEnd: null, eventNote: null,
  minimumDegree: 1, imagePlacement: 'top', status: 'published', publishedAtUtc: '2026-12-01T12:00:00Z', notifiedAtUtc: null, updatedAtUtc: '2026-12-01T12:00:00Z', ...e,
})

const museumSeed = (): MuseumEntry[] => [
  seedMuseumEntry({ id: 'museo-demo-n1', kind: 'news', title: 'Nueva sala de exposición permanente', summary: 'Texto sintético de demostración sobre la apertura de una sala.', body: 'Contenido de ejemplo. En el sistema real, la persona que administra el Museo redacta aquí la noticia.' }),
  seedMuseumEntry({ id: 'museo-demo-p1', kind: 'person', title: 'Persona destacada Demo Uno', category: 'founder', birthYear: 1850, deathYear: 1920, eventYear: 1890, eventYearEnd: 1892, eventNote: 'Presidió el primer consejo (ejemplo)', summary: 'Biografía sintética de demostración.', body: 'Vida y acciones del personaje (texto de ejemplo, sin datos reales).', sources: 'Fuente de ejemplo' }),
  seedMuseumEntry({ id: 'museo-demo-p2', kind: 'person', title: 'Persona destacada Demo Dos', category: 'pioneer', birthYear: 1900, eventYear: 1935, eventNote: 'Presidió el Gran Consejo (ejemplo)', summary: 'Visible solo para Maestros.', minimumDegree: 3 }),
  seedMuseumEntry({ id: 'museo-demo-h1', kind: 'milestone', title: 'Fundación de la Orden (hito de ejemplo)', eventYear: 1926, summary: 'Hito sintético de demostración.' }),
  seedMuseumEntry({ id: 'museo-demo-h2', kind: 'milestone', title: 'Primer templo propio (hito de ejemplo)', eventYear: 1950, summary: 'Otro hito sintético.' }),
  seedMuseumEntry({ id: 'museo-demo-hm', kind: 'museum_history', title: 'Historia del Museo (texto de ejemplo)', summary: 'Cómo nació y creció el Museo de la Orden (texto sintético).', body: 'Texto de demostración. En el sistema real, quien administra el Museo escribe aquí el relato de cómo nació y creció el Museo, con sus fotos.' }),
  seedMuseumEntry({ id: 'museo-demo-g1', kind: 'album', title: 'Galería de ejemplo: los primeros años', summary: 'Fotografías sintéticas con su historia.', body: 'La persona que administra el Museo cuenta aquí la historia de la galería (texto de ejemplo).' }),
  seedMuseumEntry({ id: 'museo-demo-d1', kind: 'news', title: 'Borrador de noticia', status: 'draft', publishedAtUtc: null }),
]

export class MuseumDemo {
  private next = 1
  private entries: MuseumEntry[]
  constructor(entries: MuseumEntry[] = museumSeed()) { this.entries = entries }

  list(kind?: string): MuseumEntry[] { return this.entries.filter(x => x.status === 'published' && (!kind || x.kind === kind)).map(x => ({ ...x, body: null, sources: null })) }
  all(): MuseumEntry[] { return this.entries.map(x => ({ ...x })) }
  /** Mismos filtros y paginación que GET /api/museo/gestion. */
  manage(f: MuseumManagementFilter): MuseumManagementPage {
    const text = f.q?.trim().toLowerCase()
    const rows = this.entries.filter(x => (!f.kind || x.kind === f.kind) && (!f.status || x.status === f.status) && (!f.degree || x.minimumDegree === f.degree)
      && (!text || x.title.toLowerCase().includes(text) || (x.summary ?? '').toLowerCase().includes(text)))
    const size = Math.min(Math.max(f.pageSize ?? 10, 1), 50), pages = Math.max(1, Math.ceil(rows.length / size)), page = Math.min(Math.max(f.page ?? 1, 1), pages)
    return { items: rows.slice((page - 1) * size, page * size).map(x => ({ ...x })), total: rows.length, page, pageSize: size }
  }
  get(id: string): MuseumEntry {
    const e = this.entries.find(x => x.id === id && x.status === 'published')
    if (!e) throw new Error('El contenido no existe.')
    return { ...e }
  }
  create(input: MuseumEntryInput): MuseumEntry {
    const error = validateMuseumEntry(input); if (error) throw new Error(error)
    if (input.kind === 'museum_history' && this.entries.some(x => x.kind === 'museum_history')) throw new Error(HISTORY_EXISTS)
    const e = seedMuseumEntry({ id: `${input.kind === 'order_news' ? 'novedad' : 'museo'}-demo-nuevo-${this.next++}`, kind: input.kind!, title: input.title!.trim(), status: 'draft', publishedAtUtc: null })
    this.apply(e, input); this.entries.unshift(e); return { ...e }
  }
  update(id: string, input: MuseumEntryInput): MuseumEntry {
    const e = this.require(id)
    if (input.kind && input.kind !== e.kind) throw new Error('No se puede cambiar el tipo de un contenido ya creado.')
    const error = validateMuseumEntry({ ...input, kind: e.kind }); if (error) throw new Error(error)
    this.apply(e, input); return { ...e }
  }
  publish(id: string, notify: boolean): MuseumEntry {
    const e = this.require(id)
    e.status = 'published'; e.publishedAtUtc ??= new Date().toISOString()
    if (notify && !e.notifiedAtUtc) e.notifiedAtUtc = new Date().toISOString()
    return { ...e }
  }
  unpublish(id: string): MuseumEntry { const e = this.require(id); if (e.status === 'published') e.status = 'unpublished'; return { ...e } }
  remove(id: string): void {
    const e = this.require(id)
    if (e.status === 'published') throw new Error('Despublique el contenido antes de eliminarlo.')
    this.entries = this.entries.filter(x => x.id !== id)
  }
  private require(id: string): MuseumEntry { const e = this.entries.find(x => x.id === id); if (!e) throw new Error('El contenido no existe.'); return e }
  private apply(e: MuseumEntry, i: MuseumEntryInput) {
    e.title = i.title!.trim(); e.summary = i.summary?.trim() || null; e.body = i.body?.trim() || null; e.sources = i.sources?.trim() || null
    e.category = e.kind === 'person' ? i.category ?? null : null
    e.birthYear = e.kind === 'person' ? i.birthYear ?? null : null; e.deathYear = e.kind === 'person' ? i.deathYear ?? null : null
    e.eventYear = e.kind === 'milestone' || e.kind === 'person' ? i.eventYear ?? null : null
    e.eventYearEnd = e.kind === 'person' ? i.eventYearEnd ?? null : null; e.eventNote = e.kind === 'person' ? i.eventNote?.trim() || null : null
    const orderNews = e.kind === 'order_news'
    e.meetingStartsAtUtc = orderNews ? i.meetingStartsAtUtc ?? null : null; e.meetingEndsAtUtc = orderNews ? i.meetingEndsAtUtc ?? null : null; e.meetingPlace = orderNews ? i.meetingPlace?.trim() || null : null
    e.minimumDegree = i.minimumDegree ?? 1; e.imagePlacement = i.imagePlacement ?? 'top'; e.updatedAtUtc = new Date().toISOString()
  }
}

export const sharedMuseumDemo = new MuseumDemo()
