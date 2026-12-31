import { PhysicalLoansDemo, todayInChile } from './physicalLoansDemo'
import type { BookCatalog, BookCondition, BookCopy, BookFields, BookOrigin, BookReport, CatalogFilter, ImportResult, LibraryPlace, LoanReport, LoanReportResult, NewBook, ReportCounts, PhysicalBook, ReportResult, ReportRow, SheetRow, WithdrawalKind } from './physicalLibrary'

import { cleanDewey, deweyClassOf, validateDewey, DEWEY_INVALID } from './dewey'
/**
 * Demo de la Biblioteca física: mismas reglas y mensajes que PhysicalLibraryEndpoints/PhysicalLibraryRules, con datos sintéticos.
 * La demo lee como Maestro (ve todos los grados); en el sistema real el servidor entrega solo los del grado del Hermano e inferiores.
 */
export type Work = Omit<PhysicalBook, 'copies'>
export interface Copy { id: string; number: number; bookId: string; placeId: string; shelf: string | null; condition: BookCondition; origin: BookOrigin; acquiredOn: string | null; originReference: string | null; withdrawnOn: string | null; withdrawalKind: WithdrawalKind | null; withdrawalNote: string | null }

const PAGE_SIZE = 24
const clean = (v?: string | null) => (v ?? '').trim().replace(/\s+/g, ' ') || null
const key = (v: string) => clean(v)!.toLowerCase()
const workKey = (title: string, author: string) => `${key(title)}|${key(author)}`
const fold = (v?: string | null) => (clean(v) ?? '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '')
export const label = (n: number) => `LIB-${String(n).padStart(6, '0')}`
const between = (v: string | null, min: number, max: number) => v !== null && v.length >= min && v.length <= max
const validDate = (v?: string | null): v is string => Boolean(v && /^\d{4}-\d{2}-\d{2}$/.test(v) && v >= '1900-01-01' && v <= todayInChile())

function bookError(p: BookFields): string | null {
  if (!between(clean(p.title), 2, 200)) return 'Escriba el título (2 a 200 caracteres).'
  if (!between(clean(p.author), 2, 200)) return 'Escriba el autor (2 a 200 caracteres). Si no se conoce, escriba «Sin autor».'
  if (![1, 2, 3].includes(p.minimumDegree)) return 'Elija el grado que puede verlo: Aprendiz, Compañero o Maestro.'
  if ((p.description?.length ?? 0) > 1000) return 'La descripción admite hasta 1.000 caracteres.'
  if ((p.isbn?.length ?? 0) > 20) return 'El ISBN admite hasta 20 caracteres.'
  if (validateDewey(p.deweyNumber)) return DEWEY_INVALID
  if ((p.publisher?.length ?? 0) > 200) return 'La editorial admite hasta 200 caracteres.'
  if (p.publicationYear != null && (p.publicationYear < 1400 || p.publicationYear > 2100)) return 'El año de publicación no es válido.'
  return null
}
const copyError = (shelf: string | null | undefined, condition: string) => (shelf?.trim().length ?? 0) > 60 ? 'El estante admite hasta 60 caracteres.'
  : !['good', 'regular', 'deteriorated'].includes(condition) ? 'Elija el estado del libro: bueno, regular o deteriorado.' : null
function acquisitionError(origin: string | null, on: string | null | undefined, reference: string | null | undefined, quantity: number): string | null {
  if (!origin || !['purchase', 'donation', 'transfer', 'initial'].includes(origin)) return 'Elija el origen: compra, donación, transferencia o ya existía.'
  if (origin === 'initial' && on) return 'Un libro que ya existía se registra sin fecha de ingreso.'
  if (origin !== 'initial' && !validDate(on)) return 'Indique la fecha de ingreso (no futura).'
  if ((reference?.length ?? 0) > 300) return 'El respaldo admite hasta 300 caracteres.'
  if (!Number.isInteger(quantity) || quantity < 1 || quantity > 50) return 'La cantidad debe estar entre 1 y 50.'
  return null
}
const DEGREES: Record<string, number> = { aprendiz: 1, '1': 1, todos: 1, companero: 2, '2': 2, maestro: 3, '3': 3 }
const ORIGINS: Record<string, BookOrigin> = { '': 'initial', 'ya existia': 'initial', existente: 'initial', compra: 'purchase', donacion: 'donation', transferencia: 'transfer' }
function sheetDate(v: string): string | null | undefined {
  const text = clean(v); if (!text) return null
  const m = /^(\d{1,2})[-/](\d{1,2})[-/](\d{4})$/.exec(text)
  const iso = m ? `${m[3]}-${m[2].padStart(2, '0')}-${m[1].padStart(2, '0')}` : /^\d{4}-\d{2}-\d{2}$/.test(text) ? text : undefined
  if (!iso) return undefined
  const date = new Date(`${iso}T00:00:00Z`)
  return Number.isNaN(date.getTime()) || date.toISOString().slice(0, 10) !== iso ? undefined : iso
}

export class PhysicalLibraryDemo {
  private places: LibraryPlace[] = [{ id: 'lugar-valparaiso', name: 'Valparaíso', active: true }, { id: 'lugar-santiago', name: 'Santiago', active: true }, { id: 'lugar-concepcion', name: 'Concepción', active: true }]
  works: Work[] = []
  copies: Copy[] = []
  private next = 1
  readonly loans = new PhysicalLoansDemo(this)

  constructor() {
    const add = (title: string, minimumDegree: number, description: string, copies: Array<Partial<Copy> & { placeId: string; shelf: string }>) => {
      const id = `libro-demo-${this.works.length + 1}`
      this.works.push({ id, title, author: 'Varios autores (demostración)', description, isbn: null, publisher: null, publicationYear: null, minimumDegree })
      for (const c of copies) this.copies.push({ id: `ejemplar-demo-${this.next}`, number: this.next++, bookId: id, condition: 'good', origin: 'initial', acquiredOn: null, originReference: null, withdrawnOn: null, withdrawalKind: null, withdrawalNote: null, ...c })
    }
    add('Símbolos y valores', 1, 'Texto sintético: introducción a los símbolos principales.', [{ placeId: 'lugar-valparaiso', shelf: 'A-2' }, { placeId: 'lugar-santiago', shelf: 'C-1' }])
    add('Historia de la Orden', 1, 'Texto sintético de demostración.', [{ placeId: 'lugar-valparaiso', shelf: 'A-1' }])
    add('El trabajo en el Taller', 1, 'Texto sintético de demostración.', [{ placeId: 'lugar-valparaiso', shelf: 'A-3', condition: 'regular' }])
    add('Geometría y construcción', 2, 'Texto sintético de demostración.', [{ placeId: 'lugar-valparaiso', shelf: 'B-1' }])
    add('El arte de construir', 2, 'Texto sintético de demostración.', [{ placeId: 'lugar-santiago', shelf: 'C-2', origin: 'donation', acquiredOn: '2026-12-18', originReference: 'Donante de ejemplo' }])
    add('Ética y fraternidad', 3, 'Texto sintético de demostración.', [{ placeId: 'lugar-concepcion', shelf: 'A-1', origin: 'purchase', acquiredOn: '2026-10-14', originReference: 'Factura de ejemplo' }])
    add('Reflexiones de Maestro', 3, 'Texto sintético de demostración.', [{ placeId: 'lugar-valparaiso', shelf: 'B-3', origin: 'donation', acquiredOn: '2026-12-03' }])
    add('Cartas a un Aprendiz', 1, 'Texto sintético de demostración.', [{ placeId: 'lugar-valparaiso', shelf: 'A-1', withdrawnOn: '2026-08-20', withdrawalKind: 'loss', withdrawalNote: 'No apareció en el conteo (ejemplo)' }])
    add('Manual antiguo', 3, 'Texto sintético de demostración.', [{ placeId: 'lugar-santiago', shelf: 'C-1', withdrawnOn: '2026-12-09', withdrawalKind: 'damage', withdrawalNote: 'Dañado por humedad (ejemplo)' }])
    const dewey: Record<string, string> = { 'Símbolos y valores': '366.1', 'Historia de la Orden': '366.109', 'Ética y fraternidad': '170', 'Geometría y construcción': '516' }
    for (const w of this.works) w.deweyNumber = dewey[w.title] ?? null
    // Más ejemplares de un mismo título en la misma biblioteca: uno con libres (LIB-000001) y otro sin ninguno (LIB-000007).
    for (const n of [1, 7]) this.copies.push({ ...this.copies.find(c => c.number === n)!, id: `ejemplar-demo-${this.next}`, number: this.next++ })
    this.loans.seed()
  }

  placeName(id: string) { return this.places.find(x => x.id === id)?.name ?? '' }
  private copyDto(c: Copy): BookCopy { return { id: c.id, label: label(c.number), placeId: c.placeId, place: this.placeName(c.placeId), shelf: c.shelf, condition: c.condition, ...this.loans.availability(c.id) } }
  private requirePlace(id: string) { if (!this.places.some(x => x.id === id && x.active)) throw new Error('Elija la ubicación (biblioteca física).') }
  private requireActive(id: string): Copy {
    const c = this.copies.find(x => x.id === id); if (!c) throw new Error('El ejemplar no existe.')
    return c
  }

  list(f: CatalogFilter, canManage: boolean): BookCatalog {
    const q = clean(f.q)?.toLowerCase()
    const byLabel = canManage && q ? /^lib-(\d+)$/.exec(q) : null
    const match = this.copies.filter(c => !c.withdrawnOn && (!f.placeId || c.placeId === f.placeId) && (!byLabel || c.number === Number(byLabel[1])))
    const works = this.works.filter(w => match.some(c => c.bookId === w.id) && (!f.degree || w.minimumDegree === f.degree) && (!f.deweyClass || deweyClassOf(w.deweyNumber) === f.deweyClass)
      && (!q || byLabel || w.title.toLowerCase().includes(q) || w.author.toLowerCase().includes(q))).sort((a, b) => a.title.localeCompare(b.title, 'es'))
    const page = Math.min(Math.max(f.page ?? 1, 1), Math.max(1, Math.ceil(works.length / PAGE_SIZE)))
    return {
      canManage, degree: 3, total: works.length, page, pageSize: PAGE_SIZE,
      places: this.places.filter(x => canManage || x.active).map(x => ({ ...x })).sort((a, b) => a.name.localeCompare(b.name, 'es')),
      items: works.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE).map(w => ({ ...w, copies: this.copies.filter(c => c.bookId === w.id && !c.withdrawnOn).map(c => this.copyDto(c)) })),
    }
  }

  private apply(w: Work, p: BookFields) {
    w.title = clean(p.title)!; w.author = clean(p.author)!; w.minimumDegree = p.minimumDegree; w.description = p.description?.trim() || null
    w.isbn = clean(p.isbn); w.deweyNumber = cleanDewey(p.deweyNumber); w.publisher = clean(p.publisher); w.publicationYear = p.publicationYear ?? null
  }
  private addCopies(bookId: string, p: Pick<NewBook, 'placeId' | 'shelf' | 'condition' | 'origin' | 'acquiredOn' | 'originReference' | 'quantity'>): string[] {
    return Array.from({ length: p.quantity }, () => {
      const number = this.next++
      this.copies.push({ id: `ejemplar-demo-${number}`, number, bookId, placeId: p.placeId, shelf: clean(p.shelf), condition: p.condition, origin: p.origin, acquiredOn: p.acquiredOn || null, originReference: clean(p.originReference), withdrawnOn: null, withdrawalKind: null, withdrawalNote: null })
      return label(number)
    })
  }
  createBook(p: NewBook): { id: string; labels: string[] } {
    const error = bookError(p) ?? copyError(p.shelf, p.condition) ?? acquisitionError(p.origin, p.acquiredOn, p.originReference, p.quantity); if (error) throw new Error(error)
    this.requirePlace(p.placeId)
    let w = this.works.find(x => workKey(x.title, x.author) === workKey(p.title, p.author))
    if (w && w.minimumDegree !== p.minimumDegree) throw new Error('Ese libro ya está registrado con otro grado. Corrija el grado o edite el libro existente.')
    if (!w) { w = { id: `libro-demo-${this.works.length + 1}`, title: '', author: '', description: null, isbn: null, publisher: null, publicationYear: null, minimumDegree: 1 }; this.apply(w, p); this.works.push(w) }
    return { id: w.id, labels: this.addCopies(w.id, p) }
  }
  updateBook(id: string, p: BookFields): { id: string } {
    const w = this.works.find(x => x.id === id); if (!w) throw new Error('El libro no existe.')
    const error = bookError(p); if (error) throw new Error(error)
    if (this.works.some(x => x.id !== id && workKey(x.title, x.author) === workKey(p.title, p.author))) throw new Error('Ya existe otro libro con ese título y autor.')
    this.apply(w, p); return { id }
  }
  updateCopy(id: string, p: { placeId: string; shelf: string | null; condition: BookCondition }): { id: string } {
    const c = this.requireActive(id); if (c.withdrawnOn) throw new Error('Un libro dado de baja no se puede modificar.')
    const error = copyError(p.shelf, p.condition); if (error) throw new Error(error)
    if (p.placeId !== c.placeId) this.requirePlace(p.placeId)
    c.placeId = p.placeId; c.shelf = clean(p.shelf); c.condition = p.condition; return { id }
  }
  withdrawCopy(id: string, p: { kind: WithdrawalKind; on: string; note: string }): { id: string } {
    const c = this.requireActive(id)
    if (this.loans.availability(id).availability !== 'available') throw new Error('El libro está prestado o apartado: registre primero su devolución o anule el pedido.')
    if (!['damage', 'loss', 'transfer', 'obsolete'].includes(p.kind)) throw new Error('Elija el motivo de la baja: dañado, perdido, entregado a otra institución o en desuso.')
    if (!validDate(p.on)) throw new Error('Indique la fecha de la baja (no futura).')
    if (c.acquiredOn && p.on < c.acquiredOn) throw new Error('La baja no puede ser anterior al ingreso del libro.')
    if (!between(clean(p.note), 3, 300)) throw new Error('Explique la baja (3 a 300 caracteres).')
    if (c.withdrawnOn) throw new Error('El libro ya fue dado de baja.')
    c.withdrawnOn = p.on; c.withdrawalKind = p.kind; c.withdrawalNote = clean(p.note); return { id }
  }
  private placeNameFor(name: string, id?: string): string {
    const value = clean(name); if (!between(value, 2, 80)) throw new Error('Escriba el nombre de la ubicación (2 a 80 caracteres).')
    if (this.places.some(x => x.id !== id && key(x.name) === key(value!))) throw new Error('Ya existe una ubicación con ese nombre.')
    return value!
  }
  createPlace(name: string): LibraryPlace {
    const place = { id: `lugar-demo-${this.places.length + 1}`, name: this.placeNameFor(name), active: true }
    this.places.push(place); return { ...place }
  }
  updatePlace(id: string, p: { name: string; active: boolean }): LibraryPlace {
    const place = this.places.find(x => x.id === id); if (!place) throw new Error('La ubicación no existe.')
    const name = this.placeNameFor(p.name, id)
    if (!p.active && place.active && this.copies.some(c => c.placeId === id && !c.withdrawnOn)) throw new Error('Tiene libros: trasládelos a otra ubicación antes de desactivarla.')
    place.name = name; place.active = p.active; return { ...place }
  }
  importSheet(rows: SheetRow[], apply: boolean): ImportResult {
    if (rows.length < 1 || rows.length > 1000) throw new Error('La planilla debe tener entre 1 y 1000 filas.')
    const known = new Map(this.works.map(w => [workKey(w.title, w.author), w.minimumDegree])); const errors: ImportResult['errors'] = []; const ready: NewBook[] = []
    let newBooks = 0
    rows.forEach((r, i) => {
      const fields = { title: r.title, author: r.author, minimumDegree: DEGREES[fold(r.degree)] ?? 0 }
      const origin = ORIGINS[fold(r.origin)] ?? null; const quantity = clean(r.quantity) ? Number(r.quantity) : 1; const on = sheetDate(r.acquiredOn)
      const place = this.places.find(x => x.active && clean(r.place) && key(x.name) === key(r.place))
      let error = bookError(fields) ?? copyError(r.shelf, 'good') ?? (place ? null : 'La ubicación no existe. Créela primero en «Ubicaciones».')
        ?? (on === undefined ? 'La fecha debe escribirse como 25-12-2026.' : null) ?? acquisitionError(origin, on, null, quantity)
      if (!error) {
        const k = workKey(r.title, r.author); const degree = known.get(k)
        if (degree !== undefined && degree !== fields.minimumDegree) error = 'Ese libro ya figura con otro grado.'
        else { if (degree === undefined) { known.set(k, fields.minimumDegree); newBooks++ } ready.push({ ...fields, placeId: place!.id, shelf: r.shelf, condition: 'good', origin: origin!, acquiredOn: on, quantity }) }
      }
      if (error) errors.push({ row: i + 1, title: clean(r.title), message: error })
    })
    const applied = apply && errors.length === 0
    if (applied) ready.forEach(p => this.createBook(p))
    return { applied, rows: rows.length, newBooks, copies: ready.reduce((n, p) => n + p.quantity, 0), errors }
  }
  private counts(f: { placeId?: string; from?: string; to?: string }): ReportCounts {
    const all = this.copies.filter(c => !f.placeId || c.placeId === f.placeId)
    const inRange = (d: string | null) => d !== null && (!f.from || d >= f.from) && (!f.to || d <= f.to)
    return { inventario: all.filter(c => !c.withdrawnOn).length, nuevos: all.filter(c => inRange(c.acquiredOn)).length, bajas: all.filter(c => inRange(c.withdrawnOn)).length, prestamos: this.loans.report('prestamos', f).length, ultimos: this.loans.report('ultimos', f).length }
  }
  loanReport(type: LoanReport, f: { placeId?: string; from?: string; to?: string }): LoanReportResult { return { counts: this.counts(f), truncated: false, items: this.loans.report(type, f) } }
  report(type: BookReport, f: { placeId?: string; from?: string; to?: string }): ReportResult {
    const all = this.copies.filter(c => !f.placeId || c.placeId === f.placeId)
    const inRange = (d: string | null) => d !== null && (!f.from || d >= f.from) && (!f.to || d <= f.to)
    const sets: Record<BookReport, Copy[]> = {
      inventario: all.filter(c => !c.withdrawnOn),
      nuevos: all.filter(c => inRange(c.acquiredOn)).sort((a, b) => b.acquiredOn!.localeCompare(a.acquiredOn!) || b.number - a.number),
      bajas: all.filter(c => inRange(c.withdrawnOn)).sort((a, b) => b.withdrawnOn!.localeCompare(a.withdrawnOn!) || b.number - a.number),
    }
    return {
      counts: this.counts(f), truncated: false,
      items: sets[type].map((c): ReportRow => {
        const w = this.works.find(x => x.id === c.bookId)!
        return { id: c.id, label: label(c.number), title: w.title, author: w.author, minimumDegree: w.minimumDegree, place: this.placeName(c.placeId), shelf: c.shelf, condition: c.condition, origin: c.origin, acquiredOn: c.acquiredOn, originReference: c.originReference, status: c.withdrawnOn ? 'withdrawn' : 'active', withdrawnOn: c.withdrawnOn, withdrawalKind: c.withdrawalKind, withdrawalNote: c.withdrawalNote, ...this.loans.availability(c.id) }
      }),
    }
  }
}

export const sharedPhysicalLibraryDemo = new PhysicalLibraryDemo()
