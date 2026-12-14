export type InventoryCategory = 'regalia' | 'ritual_objects' | 'furniture' | 'books' | 'equipment' | 'other'
export type InventoryCondition = 'good' | 'regular' | 'deteriorated'
export type InventoryAcquisition = 'purchase' | 'donation' | 'initial'
export type InventoryDisposal = 'deterioration' | 'donation' | 'loss'

export interface InventoryItem {
  id: string
  organizationId: string
  name: string
  description: string | null
  category: InventoryCategory
  quantity: number
  condition: InventoryCondition
  acquisitionKind: InventoryAcquisition
  /** null cuando el bien viene de antes del sistema («existente»): no se inventa una fecha. */
  acquiredOn: string | null
  evidenceReference: string | null
  status: 'active' | 'disposed'
  disposedOn: string | null
  disposalKind: InventoryDisposal | null
  disposalNote: string | null
  createdAtUtc: string
  updatedAtUtc: string | null
}
export interface InventoryList {
  canManage: boolean
  activeItems: number
  activeUnits: number
  disposedItems: number
  items: InventoryItem[]
}
export interface InventoryItemInput {
  name: string
  description?: string | null
  category: InventoryCategory
  quantity: number
  condition: InventoryCondition
  acquisitionKind: InventoryAcquisition
  acquiredOn?: string | null
  evidenceReference?: string | null
}
export interface InventoryDisposalInput { disposalKind: InventoryDisposal; disposedOn: string; disposalNote?: string | null }
export type InventoryFilter = 'active' | 'disposed' | 'all'

export const inventoryCategoryLabels: Record<InventoryCategory, string> = {
  regalia: 'Regalía y vestimenta', ritual_objects: 'Objetos rituales', furniture: 'Mobiliario', books: 'Libros y archivo', equipment: 'Equipamiento', other: 'Otros',
}
export const inventoryConditionLabels: Record<InventoryCondition, string> = { good: 'Bueno', regular: 'Regular', deteriorated: 'Deteriorado' }
export const inventoryAcquisitionLabels: Record<InventoryAcquisition, string> = { purchase: 'Compra', donation: 'Donación recibida', initial: 'Existente (anterior al sistema)' }
export const inventoryDisposalLabels: Record<InventoryDisposal, string> = { deterioration: 'Deterioro', donation: 'Donación a otro Taller', loss: 'Extravío' }

export type AccessTokenProvider = () => Promise<string | null>
export interface LodgeInventoryApiClientOptions {
  baseUrl?: string
  getAccessToken?: AccessTokenProvider
  useMocks?: boolean
  onUnauthorized?: () => Promise<void>
}

class LodgeInventoryHttpError extends Error {
  constructor(readonly status: number, message: string) {
    super(message)
    this.name = 'LodgeInventoryHttpError'
  }
}

const demoOrganizations = ['23232323-2323-2323-2323-232323232323', '11111111-1111-1111-1111-111111111111']
function seed(organizationId: string, n: number): InventoryItem {
  const base = { organizationId, description: null, evidenceReference: null, status: 'active' as const, disposedOn: null, disposalKind: null, disposalNote: null, updatedAtUtc: null, createdAtUtc: '2026-12-01T12:00:00Z' }
  return [
    { ...base, id: `1a000001-0000-0000-0000-00000000000${n}`, name: 'Mandiles de Aprendiz', category: 'regalia' as const, quantity: 12, condition: 'good' as const, acquisitionKind: 'initial' as const, acquiredOn: null },
    { ...base, id: `1a000002-0000-0000-0000-00000000000${n}`, name: 'Biblia y Escuadra del Altar', category: 'ritual_objects' as const, quantity: 1, condition: 'regular' as const, acquisitionKind: 'donation' as const, acquiredOn: '2019-05-18', description: 'Donación de un Hermano fundador.' },
    { ...base, id: `1a000003-0000-0000-0000-00000000000${n}`, name: 'Sillas de Columna', category: 'furniture' as const, quantity: 20, condition: 'good' as const, acquisitionKind: 'purchase' as const, acquiredOn: '2022-03-10', evidenceReference: 'Factura de compra N.º 4471' },
  ][n - 1]!
}

export class LodgeInventoryApiClient {
  private readonly baseUrl: string
  private readonly getAccessToken?: AccessTokenProvider
  private readonly onUnauthorized?: () => Promise<void>
  readonly useMocks: boolean
  private readonly store = new Map<string, InventoryItem[]>()

  constructor(options: LodgeInventoryApiClientOptions = {}) {
    this.baseUrl = options.baseUrl ?? ''
    this.getAccessToken = options.getAccessToken
    this.useMocks = options.useMocks ?? false
    this.onUnauthorized = options.onUnauthorized
  }

  private mock(organizationId: string) {
    let items = this.store.get(organizationId)
    if (!items) {
      items = demoOrganizations.includes(organizationId) ? [1, 2, 3].map(n => seed(organizationId, n)) : []
      this.store.set(organizationId, items)
    }
    return items
  }

  async list(organizationId: string, filter: InventoryFilter = 'active'): Promise<InventoryList> {
    if (this.useMocks) {
      const all = this.mock(organizationId)
      const items = all.filter(x => filter === 'all' || (filter === 'active' ? x.status === 'active' : x.status === 'disposed'))
      const active = all.filter(x => x.status === 'active')
      return { canManage: true, activeItems: active.length, activeUnits: active.reduce((s, x) => s + x.quantity, 0), disposedItems: all.length - active.length, items: structuredClone(items) }
    }
    const estado = filter === 'all' ? 'todos' : filter === 'disposed' ? 'baja' : 'activos'
    return this.request(`/api/inventario/talleres/${organizationId}/bienes?estado=${estado}`)
  }

  async create(organizationId: string, input: InventoryItemInput): Promise<InventoryItem> {
    if (this.useMocks) {
      validateMock(input, true)
      const item: InventoryItem = {
        id: crypto.randomUUID(), organizationId, name: input.name.trim(), description: input.description?.trim() || null, category: input.category,
        quantity: input.quantity, condition: input.condition, acquisitionKind: input.acquisitionKind,
        acquiredOn: input.acquisitionKind === 'initial' ? null : input.acquiredOn ?? null, evidenceReference: input.evidenceReference?.trim() || null,
        status: 'active', disposedOn: null, disposalKind: null, disposalNote: null, createdAtUtc: new Date().toISOString(), updatedAtUtc: null,
      }
      this.mock(organizationId).push(item)
      return structuredClone(item)
    }
    return this.request(`/api/inventario/talleres/${organizationId}/bienes`, jsonInit('POST', input))
  }

  async update(organizationId: string, itemId: string, input: InventoryItemInput): Promise<InventoryItem> {
    if (this.useMocks) {
      validateMock(input, false)
      const item = this.mock(organizationId).find(x => x.id === itemId)
      if (!item) throw new Error('El bien no existe en este Taller.')
      if (item.status !== 'active') throw new Error('Un bien dado de baja no se puede modificar.')
      Object.assign(item, { name: input.name.trim(), description: input.description?.trim() || null, category: input.category, quantity: input.quantity, condition: input.condition, evidenceReference: input.evidenceReference?.trim() || null, updatedAtUtc: new Date().toISOString() })
      return structuredClone(item)
    }
    return this.request(`/api/inventario/talleres/${organizationId}/bienes/${itemId}`, jsonInit('PUT', input))
  }

  async dispose(organizationId: string, itemId: string, input: InventoryDisposalInput): Promise<InventoryItem> {
    if (this.useMocks) {
      const item = this.mock(organizationId).find(x => x.id === itemId)
      if (!item) throw new Error('El bien no existe en este Taller.')
      if (item.status !== 'active') throw new Error('El bien ya fue dado de baja.')
      if (!input.disposedOn || input.disposedOn > new Date().toISOString().slice(0, 10)) throw new Error('Indique una fecha de baja válida (no futura).')
      if (item.acquiredOn && input.disposedOn < item.acquiredOn) throw new Error('La baja no puede ser anterior a la adquisición.')
      if (input.disposalKind === 'donation' && !input.disposalNote?.trim()) throw new Error('Indique a qué Taller se donó el bien.')
      Object.assign(item, { status: 'disposed', disposedOn: input.disposedOn, disposalKind: input.disposalKind, disposalNote: input.disposalNote?.trim() || null, updatedAtUtc: new Date().toISOString() })
      return structuredClone(item)
    }
    return this.request(`/api/inventario/talleres/${organizationId}/bienes/${itemId}/baja`, jsonInit('POST', input))
  }

  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const headers = new Headers(init.headers)
    headers.set('Accept', 'application/json')
    const token = await this.getAccessToken?.()
    if (!token) throw new Error('Debe ingresar para consultar el inventario del Taller.')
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
      throw new LodgeInventoryHttpError(response.status, message || `La API respondió ${response.status} ${response.statusText}.`)
    }
    return response.json() as Promise<T>
  }
}

function jsonInit(method: string, body: unknown): RequestInit {
  return { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
}

function validateMock(input: InventoryItemInput, creating: boolean) {
  if (input.name.trim().length < 2) throw new Error('El nombre del bien es obligatorio (hasta 200 caracteres).')
  if (!Number.isInteger(input.quantity) || input.quantity < 1) throw new Error('La cantidad debe ser un número entero mayor que cero.')
  if (creating && input.acquisitionKind !== 'initial' && (!input.acquiredOn || input.acquiredOn > new Date().toISOString().slice(0, 10))) throw new Error('Indique una fecha de adquisición válida (no futura).')
}

export function createDefaultLodgeInventoryApiClient(getAccessToken?: AccessTokenProvider, onUnauthorized?: () => Promise<void>): LodgeInventoryApiClient {
  const baseUrl = import.meta.env.VITE_API_BASE_URL ?? ''
  const useMocks = import.meta.env.VITE_USE_MOCKS === 'true'
  const url = new URL(baseUrl || '/', window.location.origin)
  if (url.origin !== window.location.origin || url.username || url.password || url.search || url.hash) {
    throw new Error('La API debe usar el mismo origen mediante el proxy institucional.')
  }
  return new LodgeInventoryApiClient({ baseUrl, useMocks, getAccessToken, onUnauthorized })
}
