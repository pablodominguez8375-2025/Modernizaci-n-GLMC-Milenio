import { sharedOrderOfficeDemo } from './orderOfficeDemo'

/** Delegaciones: grupos con nombre de ciudades, asignados a los Delegados Regionales (mismas reglas que el servidor). */
export interface Delegation { id: string; name: string; cities: string[] }
export interface DelegateRow { officeAssignmentId: string; memberId: string; member: string; delegationIds: string[] }
export interface WorkshopCity { city: string; workshops: number; delegation?: string | null }
export interface DelegationInput { name: string; cities: string[] }

export const MAX_CITIES = 60
export const NAME_INVALID = 'Escriba el nombre de la Delegación (entre 3 y 80 caracteres).'
export const NAME_TAKEN = 'Ya existe una Delegación con ese nombre.'
export const TOO_MANY = 'Una Delegación puede tener hasta 60 ciudades.'
export const CITY_TAKEN = 'Una ciudad solo puede estar en una Delegación; ya pertenece a otra: '
export const UNKNOWN_DELEGATION = 'Una de las Delegaciones indicadas no existe o fue dada de baja.'
export const INITIAL_DELEGATIONS = ['Valparaíso', 'Ñuble y Bío Bío', 'Norte', 'Maule', 'Araucanía', 'Perú']

/** Nombre normalizado: sin tildes, en minúsculas y con espacios simples. */
export const normalizeKey = (v?: string | null): string =>
  (v ?? '').normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().split(' ').filter(Boolean).join(' ')
const squash = (v?: string | null) => (v ?? '').split(' ').filter(Boolean).join(' ')

/** Limpia las ciudades: sin vacías ni repetidas (por nombre normalizado). */
export function cleanCities(list: string[]): { cities: string[]; error: string | null } {
  const seen = new Set<string>(); const cities: string[] = []
  for (const raw of list) {
    const name = squash(raw); if (!name) continue
    if (name.length > 80) return { cities, error: 'El nombre de una ciudad no puede superar los 80 caracteres.' }
    if (!seen.has(normalizeKey(name))) { seen.add(normalizeKey(name)); cities.push(name) }
  }
  return { cities, error: cities.length > MAX_CITIES ? TOO_MANY : null }
}

const DEMO_WORKSHOP_CITIES: WorkshopCity[] = ['Valparaíso', 'Viña del Mar', 'Concepción', 'Chillán', 'Los Ángeles', 'Talca', 'Curicó', 'Temuco', 'Antofagasta', 'Arica', 'Lima']
  .map((city, i) => ({ city, workshops: 1 + (i % 3) }))

export class DelegationsDemo {
  private delegations: Delegation[] = INITIAL_DELEGATIONS.map((name, i) => ({ id: `delegacion-demo-${i + 1}`, name, cities: [] }))
  private links = new Map<string, string[]>()
  private next = 7

  list(): Delegation[] { return this.delegations.map(d => ({ ...d, cities: [...d.cities] })).sort((a, b) => a.name.localeCompare(b.name, 'es')) }
  cities(): WorkshopCity[] {
    return DEMO_WORKSHOP_CITIES.map(c => ({ ...c, delegation: this.delegations.find(d => d.cities.some(x => normalizeKey(x) === normalizeKey(c.city)))?.name ?? null }))
  }
  delegates(): DelegateRow[] {
    return sharedOrderOfficeDemo.currentOfficeHolders('delegado_regional').map(o => ({ officeAssignmentId: o.id, memberId: o.memberId, member: o.member ?? o.memberId, delegationIds: this.links.get(o.id) ?? [] }))
  }
  private check(input: DelegationInput, id?: string): { name: string; cities: string[] } {
    const name = squash(input.name)
    if (name.length < 3 || name.length > 80) throw new Error(NAME_INVALID)
    const { cities, error } = cleanCities(input.cities); if (error) throw new Error(error)
    if (this.delegations.some(d => d.id !== id && normalizeKey(d.name) === normalizeKey(name))) throw new Error(NAME_TAKEN)
    const taken = cities.filter(c => this.delegations.some(d => d.id !== id && d.cities.some(x => normalizeKey(x) === normalizeKey(c))))
    if (taken.length) throw new Error(CITY_TAKEN + taken.join(', ') + '.')
    return { name, cities }
  }
  create(input: DelegationInput): Delegation {
    const v = this.check(input); const d = { id: `delegacion-demo-${this.next++}`, ...v }
    this.delegations.push(d); return { ...d }
  }
  update(id: string, input: DelegationInput): Delegation {
    const d = this.delegations.find(x => x.id === id); if (!d) throw new Error('La Delegación no existe.')
    Object.assign(d, this.check(input, id)); return { ...d }
  }
  retire(id: string) {
    if (!this.delegations.some(x => x.id === id)) throw new Error('La Delegación no existe.')
    this.delegations = this.delegations.filter(x => x.id !== id)
    for (const [k, v] of this.links) this.links.set(k, v.filter(x => x !== id))
  }
  setDelegations(officeAssignmentId: string, ids: string[]): string[] {
    const wanted = [...new Set(ids)]
    if (wanted.some(i => !this.delegations.some(d => d.id === i))) throw new Error(UNKNOWN_DELEGATION)
    this.links.set(officeAssignmentId, wanted); return wanted
  }
}
export const sharedDelegationsDemo = new DelegationsDemo()

type Send = <T>(path: string, init?: RequestInit) => Promise<T>
/** Cliente de Delegaciones: en la demo usa memoria; en QA llama a /api/delegaciones y /api/delegados-regionales. */
export class DelegationsClient {
  constructor(private readonly send: Send, private readonly useMocks: boolean) {}
  private json(method: string, body?: unknown): RequestInit { return { method, headers: { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) } }
  async list(): Promise<Delegation[]> { return this.useMocks ? sharedDelegationsDemo.list() : (await this.send<{ items: Delegation[] }>('/api/delegaciones')).items }
  async cities(): Promise<WorkshopCity[]> { return this.useMocks ? sharedDelegationsDemo.cities() : (await this.send<{ items: WorkshopCity[] }>('/api/delegaciones/ciudades')).items }
  async delegates(): Promise<DelegateRow[]> { return this.useMocks ? sharedDelegationsDemo.delegates() : (await this.send<{ items: DelegateRow[] }>('/api/delegados-regionales')).items }
  async create(p: DelegationInput): Promise<void> { if (this.useMocks) { sharedDelegationsDemo.create(p); return } await this.send('/api/delegaciones', this.json('POST', p)) }
  async update(id: string, p: DelegationInput): Promise<void> { if (this.useMocks) { sharedDelegationsDemo.update(id, p); return } await this.send(`/api/delegaciones/${encodeURIComponent(id)}`, this.json('PUT', p)) }
  async retire(id: string): Promise<void> { if (this.useMocks) { sharedDelegationsDemo.retire(id); return } await this.send(`/api/delegaciones/${encodeURIComponent(id)}/baja`, this.json('POST')) }
  async assign(officeAssignmentId: string, delegationIds: string[]): Promise<void> {
    if (this.useMocks) { sharedDelegationsDemo.setDelegations(officeAssignmentId, delegationIds); return }
    await this.send(`/api/delegados-regionales/${encodeURIComponent(officeAssignmentId)}/delegaciones`, this.json('PUT', { delegationIds }))
  }
}
