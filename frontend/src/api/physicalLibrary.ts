/** Cliente de la Biblioteca física (#1323). Mismo contrato en la demo y en el sistema; se carga bajo demanda. */
export type BookCondition = 'good' | 'regular' | 'deteriorated'
export type BookOrigin = 'purchase' | 'donation' | 'transfer' | 'initial'
export type WithdrawalKind = 'damage' | 'loss' | 'transfer' | 'obsolete'
export type BookReport = 'inventario' | 'nuevos' | 'bajas'
export type LoanReport = 'prestamos' | 'ultimos'
export type Availability = 'available' | 'loaned' | 'held'
export interface LibraryPlace { id: string; name: string; active: boolean }
export interface BookCopy { id: string; label: string; placeId: string; place: string; shelf: string | null; condition: BookCondition; availability: Availability; dueOn: string | null }
export interface PhysicalBook { hasCover?: boolean; coverVersion?: number; coverAlt?: string | null; id: string; title: string; author: string; description: string | null; isbn: string | null; deweyNumber?: string | null; deweyClass?: string | null; publisher: string | null; publicationYear: number | null; minimumDegree: number; copies: BookCopy[] }
export interface BookCatalog { canManage: boolean; degree: number; total: number; page: number; pageSize: number; places: LibraryPlace[]; items: PhysicalBook[] }
export interface CatalogFilter { q?: string; placeId?: string; degree?: number; deweyClass?: string; page?: number }
export interface BookFields { title: string; author: string; minimumDegree: number; description?: string | null; isbn?: string | null; deweyNumber?: string | null; publisher?: string | null; publicationYear?: number | null }
export interface NewBook extends BookFields { placeId: string; shelf?: string | null; condition: BookCondition; origin: BookOrigin; acquiredOn?: string | null; originReference?: string | null; quantity: number }
export interface SheetRow { title: string; author: string; degree: string; place: string; shelf: string; quantity: string; origin: string; acquiredOn: string }
export interface ImportResult { applied: boolean; rows: number; newBooks: number; copies: number; errors: Array<{ row: number; title: string | null; message: string }> }
export interface ReportRow { id: string; label: string; title: string; author: string; minimumDegree: number; place: string; shelf: string | null; condition: BookCondition; origin: BookOrigin; acquiredOn: string | null; originReference: string | null; status: 'active' | 'withdrawn'; withdrawnOn: string | null; withdrawalKind: WithdrawalKind | null; withdrawalNote: string | null; availability: Availability; dueOn: string | null }
export type ReportCounts = Record<BookReport | LoanReport, number>
export interface ReportResult { counts: ReportCounts; truncated: boolean; items: ReportRow[] }

export interface LoanRow { id: string; label: string; title: string; author: string; minimumDegree: number; place: string; member: string; loanedOn: string; dueOn: string; returnedOn: string | null; renewals: number; overdueDays: number }
export interface LoanReportResult { counts: ReportCounts; truncated: boolean; items: LoanRow[] }
export interface LoanSettings { loanDays: number; renewalDays: number; maxRenewals: number; maxLoans: number; noticeDaysBefore: number; holdDays: number; blockWhenOverdue: boolean; emailNotices: boolean }
export type LoanStatus = 'requested' | 'ready' | 'active' | 'returned'
export interface MyBook { id: string; status: LoanStatus; title: string; author: string; place: string; label: string | null; pickupBy: string | null; loanedOn: string | null; dueOn: string | null; returnedOn: string | null; overdue: boolean; canRenew: boolean; renewalNote: string | null }
export interface DeskItem { id: string; status: LoanStatus; title: string; minimumDegree: number; placeId: string; place: string; label: string | null; member: string; memberActive: boolean; requestedOn: string; pickupBy: string | null; loanedOn: string | null; dueOn: string | null; renewals: number; overdueDays: number; canRenew: boolean; copyAvailable: boolean; /** Lugar en la espera del mismo título y biblioteca, por orden de llegada; solo en pedidos. */ queuePosition: number | null; queueSize: number | null }
export interface LoanMember { id: string; name: string; workshop: string }

export const DEGREE_LABEL: Record<number, string> = { 1: 'Aprendiz', 2: 'Compañero', 3: 'Maestro' }
export const CONDITION_LABEL: Record<BookCondition, string> = { good: 'Bueno', regular: 'Regular', deteriorated: 'Deteriorado' }
export const ORIGIN_LABEL: Record<BookOrigin, string> = { donation: 'Donación', purchase: 'Compra', transfer: 'Transferencia', initial: 'Ya existía' }
export const WITHDRAWAL_LABEL: Record<WithdrawalKind, string> = { damage: 'Dañado', loss: 'Perdido', transfer: 'Entregado a otra institución', obsolete: 'En desuso' }
export const MAX_SHEET_ROWS = 1000

export const SHEET_HEADERS = ['Título', 'Autor', 'Grado', 'Ubicación', 'Estante', 'Cantidad', 'Origen', 'Fecha de ingreso']
const fold = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim().toLowerCase()

/** Lee lo pegado desde Excel (tabulaciones) o un CSV con «;» o «,», incluidas las comillas. Se salta la fila de títulos y las vacías. */
export function parseSheet(text: string): SheetRow[] {
  const clean = text.replace(/^\uFEFF/, '')
  const first = clean.split(/\r?\n/, 1)[0] ?? ''
  const separator = first.includes('\t') ? '\t' : first.includes(';') ? ';' : ','
  const rows: string[][] = []; let row: string[] = []; let cell = ''; let quoted = false
  for (let i = 0; i < clean.length; i++) {
    const c = clean[i]
    if (quoted) { if (c === '"' && clean[i + 1] === '"') { cell += '"'; i++ } else if (c === '"') quoted = false; else cell += c }
    else if (c === '"' && cell === '') quoted = true
    else if (c === separator) { row.push(cell); cell = '' }
    else if (c === '\n') { row.push(cell); rows.push(row); row = []; cell = '' }
    else if (c !== '\r') cell += c
  }
  row.push(cell); rows.push(row)
  return rows.filter(r => r.some(x => x.trim() !== ''))
    .filter((r, i) => !(i === 0 && fold(r[0] ?? '') === 'titulo'))
    .map(r => { const at = (i: number) => (r[i] ?? '').trim(); return { title: at(0), author: at(1), degree: at(2), place: at(3), shelf: at(4), quantity: at(5), origin: at(6), acquiredOn: at(7) } })
}

/** Excel en Windows suele guardar el CSV en Windows-1252: si no es UTF-8 válido, se lee así para no perder las tildes. */
export function decodeSheet(bytes: ArrayBuffer): string {
  try { return new TextDecoder('utf-8', { fatal: true }).decode(bytes) } catch { return new TextDecoder('windows-1252').decode(bytes) }
}

/** Portadas de la demo (en memoria): el contrato es el mismo que el del sistema. */
const demoCovers = new Map<string, { blob: Blob; alt: string; version: number }>()
export type CoverFetcher = (path: string, init?: RequestInit, accept?: string) => Promise<Response>

export class PhysicalLibraryClient {
  constructor(private request: <T>(path: string, init?: RequestInit) => Promise<T>, private useMocks: boolean, private canManage: () => boolean, private me: () => string = () => 'demo:brother', private fetcher?: CoverFetcher) {}

  /** Portada opcional del libro: PNG o JPG de hasta 1 MB con una descripción para quienes no pueden verla. */
  async uploadCover(bookId: string, file: File, alt: string): Promise<void> {
    const { validateImage, COVER_IMAGE_MAX_BYTES } = await import('./moduleBanners')
    const error = validateImage(file, alt, COVER_IMAGE_MAX_BYTES); if (error) throw new Error(error)
    if (this.useMocks) { if (!this.canManage()) throw new Error('No tiene permiso para realizar esta acción.'); demoCovers.set(bookId, { blob: file, alt: alt.trim(), version: (demoCovers.get(bookId)?.version ?? 0) + 1 }); return }
    if (!this.fetcher) throw new Error('No fue posible subir la portada.')
    await this.fetcher(`/api/biblioteca-fisica/libros/${encodeURIComponent(bookId)}/portada?alt=${encodeURIComponent(alt.trim())}`, { method: 'POST', headers: { 'Content-Type': file.type }, body: file })
  }
  async removeCover(bookId: string): Promise<void> {
    if (this.useMocks) { if (!this.canManage()) throw new Error('No tiene permiso para realizar esta acción.'); demoCovers.delete(bookId); return }
    if (!this.fetcher) throw new Error('No fue posible quitar la portada.')
    await this.fetcher(`/api/biblioteca-fisica/libros/${encodeURIComponent(bookId)}/portada`, { method: 'DELETE' })
  }
  /** Dirección temporal de la portada para mostrarla; quien la pide debe liberarla con URL.revokeObjectURL. */
  async coverUrl(bookId: string): Promise<string | null> {
    if (this.useMocks) { const cover = demoCovers.get(bookId); return cover ? URL.createObjectURL(cover.blob) : null }
    if (!this.fetcher) return null
    return URL.createObjectURL(await (await this.fetcher(`/api/biblioteca-fisica/libros/${encodeURIComponent(bookId)}/portada`, {}, 'image/*')).blob())
  }
  private async call<T>(path: string, init: RequestInit | undefined, demo: (d: import('./physicalLibraryDemo').PhysicalLibraryDemo) => T, own = false): Promise<T> {
    if (!this.useMocks) return this.request<T>(`/api/biblioteca-fisica${path}`, init)
    const store = (await import('./physicalLibraryDemo')).sharedPhysicalLibraryDemo
    if (init && !own && !this.canManage()) throw new Error('No tiene permiso para realizar esta acción.')
    return demo(store)
  }
  private send<T>(method: 'POST' | 'PUT', path: string, body: unknown, demo: (d: import('./physicalLibraryDemo').PhysicalLibraryDemo) => T) { return this.call(path, { method, body: JSON.stringify(body) }, demo) }

  list(f: CatalogFilter = {}): Promise<BookCatalog> {
    const q = new URLSearchParams()
    if (f.q?.trim()) q.set('q', f.q.trim()); if (f.placeId) q.set('ubicacion', f.placeId); if (f.degree) q.set('grado', String(f.degree)); if (f.deweyClass) q.set('clase', f.deweyClass); if (f.page) q.set('pagina', String(f.page))
    return this.call(q.size ? `?${q}` : '', undefined, d => d.list(f, this.canManage())).then(catalog => this.useMocks
      ? { ...catalog, items: catalog.items.map(b => { const cover = demoCovers.get(b.id); return cover ? { ...b, hasCover: true, coverVersion: cover.version, coverAlt: cover.alt } : b }) }
      : catalog)
  }
  createBook(p: NewBook): Promise<{ id: string; labels: string[] }> { return this.send('POST', '/libros', p, d => d.createBook(p)) }
  updateBook(id: string, p: BookFields): Promise<{ id: string }> { return this.send('PUT', `/libros/${encodeURIComponent(id)}`, p, d => d.updateBook(id, p)) }
  updateCopy(id: string, p: { placeId: string; shelf: string | null; condition: BookCondition }): Promise<{ id: string }> { return this.send('PUT', `/ejemplares/${encodeURIComponent(id)}`, p, d => d.updateCopy(id, p)) }
  withdrawCopy(id: string, p: { kind: WithdrawalKind; on: string; note: string }): Promise<{ id: string }> { return this.send('POST', `/ejemplares/${encodeURIComponent(id)}/baja`, p, d => d.withdrawCopy(id, p)) }
  createPlace(name: string): Promise<LibraryPlace> { return this.send('POST', '/ubicaciones', { name }, d => d.createPlace(name)) }
  updatePlace(id: string, p: { name: string; active: boolean }): Promise<LibraryPlace> { return this.send('PUT', `/ubicaciones/${encodeURIComponent(id)}`, p, d => d.updatePlace(id, p)) }
  importSheet(rows: SheetRow[], apply: boolean): Promise<ImportResult> { return this.send('POST', '/carga', { rows, apply }, d => d.importSheet(rows, apply)) }
  private manage<T>(path: string, demo: (d: import('./physicalLibraryDemo').PhysicalLibraryDemo) => T): Promise<T> { return this.call(path, undefined, d => { if (!this.canManage()) throw new Error('No tiene permiso para realizar esta acción.'); return demo(d) }) }
  private own<T>(path: string, body: unknown, demo: (d: import('./physicalLibraryDemo').PhysicalLibraryDemo) => T): Promise<T> { return this.call(path, { method: 'POST', body: JSON.stringify(body) }, demo, true) }

  mine(): Promise<{ settings: LoanSettings; items: MyBook[] }> { return this.call('/mis-libros', undefined, d => d.loans.mine(this.me())) }
  requestBook(bookId: string, placeId: string): Promise<{ id: string }> { return this.own('/pedidos', { bookId, placeId }, d => d.loans.request(this.me(), bookId, placeId)) }
  cancelMine(id: string): Promise<{ id: string }> { return this.own(`/mis-libros/${encodeURIComponent(id)}/anular`, {}, d => d.loans.cancel(id, this.me())) }
  renewMine(id: string): Promise<{ id: string; dueOn: string }> { return this.own(`/mis-libros/${encodeURIComponent(id)}/renovar`, {}, d => d.loans.renew(id, this.me())) }
  desk(): Promise<{ settings: LoanSettings; items: DeskItem[] }> { return this.manage('/mesa', d => d.loans.desk()) }
  async searchMembers(q: string): Promise<LoanMember[]> { return (await this.manage<{ items: LoanMember[] }>(`/hermanos?q=${encodeURIComponent(q)}`, d => ({ items: d.loans.searchMembers(q) }))).items }
  hold(id: string, label?: string): Promise<{ id: string; pickupBy: string }> { return this.send('POST', `/pedidos/${encodeURIComponent(id)}/apartar`, { label: label || null }, d => d.loans.hold(id, label)) }
  deliver(id: string): Promise<{ id: string; dueOn: string }> { return this.send('POST', `/pedidos/${encodeURIComponent(id)}/entregar`, {}, d => d.loans.deliver(id)) }
  cancelRequest(id: string): Promise<{ id: string }> { return this.send('POST', `/pedidos/${encodeURIComponent(id)}/anular`, {}, d => d.loans.cancel(id)) }
  lend(memberId: string, label: string): Promise<{ id: string; dueOn: string; title: string }> { return this.send('POST', '/prestamos', { memberId, label }, d => d.loans.lend(memberId, label)) }
  returnLoan(id: string, condition: BookCondition): Promise<{ id: string; waiting: number }> { return this.send('POST', `/prestamos/${encodeURIComponent(id)}/devolver`, { condition }, d => d.loans.giveBack(id, condition)) }
  renewLoan(id: string): Promise<{ id: string; dueOn: string }> { return this.send('POST', `/prestamos/${encodeURIComponent(id)}/renovar`, {}, d => d.loans.renew(id)) }
  updateSettings(p: LoanSettings): Promise<LoanSettings> { return this.send('PUT', '/parametros', p, d => d.loans.updateSettings(p)) }
  loanReport(type: LoanReport, f: { placeId?: string; from?: string; to?: string } = {}): Promise<LoanReportResult> {
    const q = new URLSearchParams()
    if (f.placeId) q.set('ubicacion', f.placeId); if (f.from) q.set('desde', f.from); if (f.to) q.set('hasta', f.to)
    return this.manage(`/reportes/${type}${q.size ? `?${q}` : ''}`, d => d.loanReport(type, f))
  }
  report(type: BookReport, f: { placeId?: string; from?: string; to?: string } = {}): Promise<ReportResult> {
    const q = new URLSearchParams()
    if (f.placeId) q.set('ubicacion', f.placeId); if (f.from) q.set('desde', f.from); if (f.to) q.set('hasta', f.to)
    return this.call(`/reportes/${type}${q.size ? `?${q}` : ''}`, undefined, d => { if (!this.canManage()) throw new Error('No tiene permiso para realizar esta acción.'); return d.report(type, f) })
  }
}

/** Número escrito o leído con el lector: «LIB-000014», «lib 14» o «14» (mismo criterio que el servidor). */
export function parseLabel(value?: string | null): string | null {
  const m = /^(?:LIB[-' ]*)?(\d{1,9})$/.exec((value ?? '').trim().toUpperCase())
  return m && Number(m[1]) > 0 ? `LIB-${String(Number(m[1])).padStart(6, '0')}` : null
}
