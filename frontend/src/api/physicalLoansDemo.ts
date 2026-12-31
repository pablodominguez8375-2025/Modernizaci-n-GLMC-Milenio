import { parseLabel, type Availability, type BookCondition, type DeskItem, type LoanMember, type LoanReport, type LoanRow, type LoanSettings, type LoanStatus, type MyBook } from './physicalLibrary'
import type { Copy, PhysicalLibraryDemo } from './physicalLibraryDemo'

/** Demo de pedidos y préstamos: mismas reglas y mensajes que PhysicalLoanEndpoints/PhysicalLoanRules, con Hermanos ficticios. */
interface Loan { id: string; memberId: string; bookId: string; placeId: string; copyId: string | null; status: LoanStatus | 'cancelled'; requestedOn: string; pickupBy: string | null; loanedOn: string | null; dueOn: string | null; returnedOn: string | null; renewals: number }
interface Member extends LoanMember { degree: number }

export const todayInChile = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date())
export const addDays = (iso: string, days: number) => { const d = new Date(`${iso}T00:00:00Z`); d.setUTCDate(d.getUTCDate() + days); return d.toISOString().slice(0, 10) }
const daysBetween = (from: string, to: string) => Math.round((Date.parse(to) - Date.parse(from)) / 86_400_000)
const OPEN = ['requested', 'ready', 'active']; const HOLDS = ['ready', 'active']
const fold = (v: string) => v.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim()
const label = (n: number) => `LIB-${String(n).padStart(6, '0')}`

const LIMITS: Array<[keyof LoanSettings, number, number, string]> = [
  ['loanDays', 1, 180, 'Los días de préstamo deben estar entre 1 y 180.'], ['renewalDays', 1, 90, 'Los días de cada renovación deben estar entre 1 y 90.'],
  ['maxRenewals', 0, 10, 'Las renovaciones deben estar entre 0 y 10.'], ['maxLoans', 1, 20, 'La cantidad de libros por Hermano debe estar entre 1 y 20.'],
  ['noticeDaysBefore', 1, 15, 'El aviso previo debe estar entre 1 y 15 días.'], ['holdDays', 1, 30, 'Los días para retirar un libro apartado deben estar entre 1 y 30.'],
]

export class PhysicalLoansDemo {
  private settings: LoanSettings = { loanDays: 30, renewalDays: 15, maxRenewals: 1, maxLoans: 2, noticeDaysBefore: 3, holdDays: 7, blockWhenOverdue: true, emailNotices: true }
  private rows: Loan[] = []
  private next = 1
  private members: Member[] = [
    { id: 'demo:brother', name: 'Hermano Demostración', workshop: 'Taller Demostración 1', degree: 3 }, { id: 'hermano-1', name: 'Hermano Ejemplo Uno', workshop: 'Taller Demostración 1', degree: 3 },
    { id: 'hermano-2', name: 'Hermana Ejemplo Dos', workshop: 'Taller Demostración 2', degree: 2 }, { id: 'hermano-3', name: 'Hermano Ejemplo Tres (Aprendiz)', workshop: 'Taller Demostración 2', degree: 1 },
    { id: 'hermano-4', name: 'Hermana Ejemplo Cuatro', workshop: 'Taller Demostración 1', degree: 3 },
  ]
  constructor(private library: PhysicalLibraryDemo) {}

  seed() {
    const now = todayInChile(); const copy = (n: number) => this.library.copies.find(c => c.number === n)!
    const add = (memberId: string, n: number, over: Partial<Loan>) => { const c = copy(n); this.rows.push({ id: `prestamo-demo-${this.next++}`, memberId, bookId: c.bookId, placeId: c.placeId, copyId: c.id, status: 'active', requestedOn: now, pickupBy: null, loanedOn: null, dueOn: null, returnedOn: null, renewals: 0, ...over }) }
    add('hermano-1', 5, { loanedOn: addDays(now, -38), dueOn: addDays(now, -8) })
    add('hermano-2', 3, { loanedOn: addDays(now, -27), dueOn: addDays(now, 3) })
    add('demo:brother', 7, { loanedOn: addDays(now, -9), dueOn: addDays(now, 21) })
    add('hermano-4', this.library.copies.at(-1)!.number, { loanedOn: addDays(now, -18), dueOn: addDays(now, 12) })
    add('hermano-3', 4, { status: 'requested', copyId: null, requestedOn: addDays(now, -2) })
    add('hermano-4', 4, { status: 'requested', copyId: null })
    add('hermano-3', 1, { status: 'returned', loanedOn: addDays(now, -50), dueOn: addDays(now, -20), returnedOn: addDays(now, -25) })
  }

  private member(id: string): Member { return this.members.find(m => m.id === id) ?? { id, name: 'Hermano Demostración', workshop: 'Taller Demostración 1', degree: 3 } }
  private find(id: string, memberId?: string): Loan { const l = this.rows.find(x => x.id === id && (!memberId || x.memberId === memberId)); if (!l) throw new Error('El pedido o préstamo no existe.'); return l }
  private copyOf(l: Loan): Copy | undefined { return this.library.copies.find(c => c.id === l.copyId) }
  private work(l: Loan) { return this.library.works.find(w => w.id === l.bookId)! }
  private overdue(l: Loan) { return l.status === 'active' && l.dueOn! < todayInChile() }
  private waits(bookId: string) { return this.rows.some(x => x.bookId === bookId && x.status === 'requested') }
  availability(copyId: string): { availability: Availability; dueOn: string | null } {
    const l = this.rows.find(x => x.copyId === copyId && HOLDS.includes(x.status))
    return { availability: !l ? 'available' : l.status === 'active' ? 'loaned' : 'held', dueOn: l?.status === 'active' ? l.dueOn : null }
  }
  private free(bookId: string, placeId: string) { return this.library.copies.filter(c => c.bookId === bookId && c.placeId === placeId && !c.withdrawnOn && this.availability(c.id).availability === 'available') }
  private checkEligible(memberId: string, countRequests: boolean, except?: string) {
    if (this.settings.blockWhenOverdue && this.rows.some(x => x.memberId === memberId && this.overdue(x))) throw new Error('Hay un libro atrasado: debe devolverse antes de pedir o llevar otro.')
    const count = this.rows.filter(x => x.memberId === memberId && x.id !== except && (countRequests ? OPEN : HOLDS).includes(x.status)).length
    if (count >= this.settings.maxLoans) throw new Error(`Se alcanzó el máximo de ${this.settings.maxLoans} ${this.settings.maxLoans === 1 ? 'libro' : 'libros'} por Hermano.`)
  }
  private renewalProblem(l: Loan, byMember: boolean): string | null {
    if (l.status !== 'active') return 'El préstamo ya no está vigente.'
    if (byMember && this.overdue(l)) return 'El libro está atrasado: debe devolverse en la biblioteca.'
    if (l.renewals >= this.settings.maxRenewals) return this.settings.maxRenewals === 0 ? 'Los préstamos no se renuevan.' : 'Ya se usaron las renovaciones permitidas.'
    return this.waits(l.bookId) ? 'Otro Hermano espera este libro, por lo que no se puede renovar.' : null
  }
  private activate(l: Loan) { const now = todayInChile(); l.status = 'active'; l.loanedOn = now; l.dueOn = addDays(now, this.settings.loanDays); l.pickupBy = null }

  mine(memberId: string): { settings: LoanSettings; items: MyBook[] } {
    return { settings: { ...this.settings }, items: this.rows.filter(x => x.memberId === memberId && x.status !== 'cancelled').reverse().map(l => {
      const w = this.work(l); const c = this.copyOf(l); const note = l.status === 'active' ? this.renewalProblem(l, true) : null
      return { id: l.id, status: l.status as LoanStatus, title: w.title, author: w.author, place: this.library.placeName(l.placeId), label: c ? label(c.number) : null, pickupBy: l.pickupBy, loanedOn: l.loanedOn, dueOn: l.dueOn, returnedOn: l.returnedOn, overdue: this.overdue(l), canRenew: l.status === 'active' && !note, renewalNote: note }
    }) }
  }
  request(memberId: string, bookId: string, placeId: string): { id: string } {
    if (!this.library.copies.some(c => c.bookId === bookId && c.placeId === placeId && !c.withdrawnOn)) throw new Error('El libro no está en esa biblioteca.')
    if (this.rows.some(x => x.memberId === memberId && x.bookId === bookId && OPEN.includes(x.status))) throw new Error('Ya tiene este libro pedido o en su poder.')
    this.checkEligible(memberId, true)
    const id = `prestamo-demo-${this.next++}`
    this.rows.push({ id, memberId, bookId, placeId, copyId: null, status: 'requested', requestedOn: todayInChile(), pickupBy: null, loanedOn: null, dueOn: null, returnedOn: null, renewals: 0 }); return { id }
  }
  cancel(id: string, memberId?: string): { id: string } {
    const l = this.find(id, memberId); if (l.status !== 'requested' && l.status !== 'ready') throw new Error('El pedido ya no se puede anular.')
    l.status = 'cancelled'; return { id }
  }
  renew(id: string, memberId?: string): { id: string; dueOn: string } {
    const l = this.find(id, memberId); const problem = this.renewalProblem(l, Boolean(memberId)); if (problem) throw new Error(problem)
    const now = todayInChile(); l.dueOn = addDays(l.dueOn! > now ? l.dueOn! : now, this.settings.renewalDays); l.renewals++; return { id, dueOn: l.dueOn }
  }
  desk(): { settings: LoanSettings; items: DeskItem[] } {
    const now = todayInChile()
    return { settings: { ...this.settings }, items: this.rows.filter(x => OPEN.includes(x.status)).sort((a, b) => (a.dueOn ?? '9').localeCompare(b.dueOn ?? '9')).map(l => {
      const w = this.work(l); const c = this.copyOf(l); const queue = l.status === 'requested' ? this.rows.filter(x => x.status === 'requested' && x.bookId === l.bookId && x.placeId === l.placeId) : null
      return { queuePosition: queue ? queue.indexOf(l) + 1 : null, queueSize: queue?.length ?? null, id: l.id, status: l.status as LoanStatus, title: w.title, minimumDegree: w.minimumDegree, placeId: l.placeId, place: this.library.placeName(l.placeId), label: c ? label(c.number) : null, member: this.member(l.memberId).name, memberActive: true, requestedOn: l.requestedOn, pickupBy: l.pickupBy, loanedOn: l.loanedOn, dueOn: l.dueOn, renewals: l.renewals, overdueDays: this.overdue(l) ? daysBetween(l.dueOn!, now) : 0, canRenew: !this.renewalProblem(l, false), copyAvailable: this.free(l.bookId, l.placeId).length > 0 }
    }) }
  }
  searchMembers(q: string): LoanMember[] { const text = fold(q); return text.length < 2 ? [] : this.members.filter(m => fold(m.name).includes(text)).map(({ id, name, workshop }) => ({ id, name, workshop })) }
  hold(id: string, wanted?: string): { id: string; pickupBy: string } {
    const l = this.find(id); if (l.status !== 'requested') throw new Error('El pedido ya fue atendido.')
    const code = wanted ? parseLabel(wanted) : null; if (wanted && !code) throw new Error('El número del libro no es válido. Ejemplo: LIB-000014.')
    const copy = this.free(l.bookId, l.placeId).find(c => !code || label(c.number) === code); if (!copy) throw new Error('No hay un ejemplar disponible de ese libro en esa biblioteca.')
    l.copyId = copy.id; l.status = 'ready'; l.pickupBy = addDays(todayInChile(), this.settings.holdDays); return { id, pickupBy: l.pickupBy }
  }
  deliver(id: string): { id: string; dueOn: string } {
    const l = this.find(id); if (l.status !== 'ready') throw new Error('El libro no está apartado para este Hermano.')
    this.checkEligible(l.memberId, false, id); this.activate(l); return { id, dueOn: l.dueOn! }
  }
  lend(memberId: string, wanted: string): { id: string; dueOn: string; title: string } {
    const code = parseLabel(wanted); if (!code) throw new Error('Escriba o lea el número del libro. Ejemplo: LIB-000014.')
    const m = this.members.find(x => x.id === memberId); if (!m) throw new Error('Elija al Hermano que lleva el libro.')
    const copy = this.library.copies.find(c => label(c.number) === code); if (!copy) throw new Error(`No existe el libro ${code}.`)
    if (copy.withdrawnOn) throw new Error('Ese libro fue dado de baja.')
    const holder = this.rows.find(x => x.copyId === copy.id && HOLDS.includes(x.status))
    if (holder && !(holder.status === 'ready' && holder.memberId === memberId)) throw new Error(holder.status === 'active' ? 'Ese libro ya está prestado.' : 'Ese libro está apartado para otro Hermano.')
    const w = this.library.works.find(x => x.id === copy.bookId)!; if (w.minimumDegree > m.degree) throw new Error('El grado de ese Hermano no le permite llevar este libro.')
    let l = this.rows.find(x => x.memberId === memberId && x.bookId === copy.bookId && OPEN.includes(x.status)); if (l?.status === 'active') throw new Error('Ese Hermano ya tiene un ejemplar de este libro.')
    this.checkEligible(memberId, false, l?.id)
    if (!l) { l = { id: `prestamo-demo-${this.next++}`, memberId, bookId: copy.bookId, placeId: copy.placeId, copyId: copy.id, status: 'active', requestedOn: todayInChile(), pickupBy: null, loanedOn: null, dueOn: null, returnedOn: null, renewals: 0 }; this.rows.push(l) }
    l.copyId = copy.id; l.placeId = copy.placeId; this.activate(l); return { id: l.id, dueOn: l.dueOn!, title: w.title }
  }
  giveBack(id: string, condition: BookCondition): { id: string; waiting: number } {
    if (!['good', 'regular', 'deteriorated'].includes(condition)) throw new Error('Elija el estado del libro: bueno, regular o deteriorado.')
    const l = this.find(id); if (l.status !== 'active') throw new Error('Ese préstamo ya fue devuelto.')
    const copy = this.copyOf(l)!; l.status = 'returned'; l.returnedOn = todayInChile(); copy.condition = condition
    return { id, waiting: this.rows.filter(x => x.bookId === l.bookId && x.placeId === copy.placeId && x.status === 'requested').length }
  }
  updateSettings(p: LoanSettings): LoanSettings {
    for (const [key, min, max, message] of LIMITS) { const v = p[key] as number; if (!Number.isInteger(v) || v < min || v > max) throw new Error(message) }
    this.settings = { ...p }; return { ...p }
  }
  report(type: LoanReport, f: { placeId?: string; from?: string; to?: string }): LoanRow[] {
    const now = todayInChile()
    return this.rows.filter(l => (!f.placeId || l.placeId === f.placeId) && (type === 'prestamos' ? l.status === 'active' : (l.status === 'active' || l.status === 'returned') && (!f.from || l.loanedOn! >= f.from) && (!f.to || l.loanedOn! <= f.to)))
      .sort((a, b) => type === 'prestamos' ? a.dueOn!.localeCompare(b.dueOn!) : b.loanedOn!.localeCompare(a.loanedOn!))
      .map(l => { const w = this.work(l); return { id: l.id, label: label(this.copyOf(l)!.number), title: w.title, author: w.author, minimumDegree: w.minimumDegree, place: this.library.placeName(l.placeId), member: this.member(l.memberId).name, loanedOn: l.loanedOn!, dueOn: l.dueOn!, returnedOn: l.returnedOn, renewals: l.renewals, overdueDays: this.overdue(l) ? daysBetween(l.dueOn!, now) : 0 } })
  }
}
