import { demoHistoryApplyToProfile, demoHistoryList, demoHistoryPropose, demoHistoryRegisterOffice, demoHistorySeed, demoHistoryUpdateOffice } from './memberHistory'
import type { HistoryProposal, MemberHistoryRequest, MemberHistorySnapshot, OfficeInput } from './memberHistory'
export interface OwnOffice { id:string; cargo:string; periodo:string; tallerId:string; taller:string; desde:string|null; hasta:string|null }
export interface OwnAttendance { id:string; fecha:string; tipo:'tenida'|'ceremonia'|'instruccion'; tema:string|null; tallerId:string; taller:string; estado:'presente'|'justificado'|'ausente' }
export interface OwnAttendanceResponse { desde:string; hasta:string; items:OwnAttendance[]; resumen:{total:number;presente:number;justificado:number;ausente:number} }
export interface OwnHospitalaria { id:string; caseId:string; tallerId:string; taller:string; fecha:string; hermanoFallecido:string; moneda:'CLP'; monto:number; pagado:number; saldo:number; estado:string; fechaPago:string|null; comprobantes:Array<{id:string;receiptNumber:string;paymentDate:string;amount:number;reference:string}>; decreto:{numero:string|null;fecha:string|null;vigencia:string;respaldo:string}|null }

export interface OwnReceiptLine { description: string; amount: number; periodYear: number | null; periodMonth: number | null }
export interface OwnReceiptCorrection { kind: string; date: string; cashAmount: number }
export interface OwnReceiptDocument {
  kind: 'tesoreria' | 'hospitalaria' | 'ceremonia'
  receiptNumber: string
  organization: string
  currency: 'CLP' | 'USD'
  paymentDate: string
  receivedAmount: number
  paymentMethod: string
  unallocatedAmount: number
  lines: OwnReceiptLine[]
  corrections: OwnReceiptCorrection[]
}

export interface OwnCeremonyReceipt {
  id: string; ceremonyRequestId: string; receiptNumber: string; organization: string
  ceremonyType: string; currency: 'CLP' | 'USD'; paymentDate: string; amount: number; paymentMethod: string
}

export type MembershipStatus = 'active' | 'transferred' | 'closed'

export interface MemberDirectoryItem {
  memberId: string
  /** El Hermano hizo visible su foto para los demás (#609). */
  hasPhoto?: boolean
  displayName: string
  institutionalNumber: string | null
  membershipStatus: MembershipStatus | string
  membershipType: string
  startDate: string
  endDate: string | null
  currentDegree: string | null
  institutionalStatus: string | null
}

export interface MemberDirectoryResponse {
  organization: { id: string; name: string; number: string | null; type: string }
  total: number
  returned: number
  items: MemberDirectoryItem[]
}

export interface MemberProfile {
  member: { id: string; personId: string; institutionalNumber: string | null; firstNames: string; lastNames: string; createdAtUtc: string; rutMasked?: string | null; hasPhoto?: boolean }
  contactVisible: boolean
  /** Gran Secretaría ve solo el correo; el teléfono y la dirección no se entregan. */
  contactEmailOnly?: boolean
  contact: { email: string | null; phone: string | null; address: string | null } | null
  scope: 'order' | 'authorized_organizations'
  current: {
    membership: MemberMembership | null
    degree: MemberDegreeEvent | null
    institutionalStatus: MemberStatusEvent | null
    offices: MemberOffice[]
  }
  memberships: MemberMembership[]
  degreeEvents: MemberDegreeEvent[]
  offices: MemberOffice[]
  statusEvents: MemberStatusEvent[]
  transfers: MemberTransfer[]
  regularity: { financial: Regularity | null; hospitalaria: Regularity | null } | null
}

export interface MemberMembership { id: string; organizationId: string; organization: string; organizationNumber: string | null; organizationType: string; membershipType: string; startDate: string; endDate: string | null; status: string; endReason: string | null; evidenceReference: string | null }
export interface MemberDegreeEvent { id: string; degree: string; eventType: string; effectiveDate: string; organizationId: string; organization: string; evidenceReference: string | null }
export interface MemberOffice { id: string; officeType: string; period: string; organizationId: string; organization: string; startDate: string; endDate: string | null; evidenceReference: string | null }
export interface MemberStatusEvent { id: string; eventType: string; effectiveDate: string; recordedAtUtc: string; reason: string | null; organizationId: string | null; organization: string | null; evidenceReference: string | null; notes: string | null }
export interface MemberTransfer { id: string; sourceOrganizationId: string; sourceOrganization: string; targetOrganizationId: string; targetOrganization: string; requestedDate: string; proposedEffectiveDate: string; approvedEffectiveDate: string | null; status: string; reason: string | null; resolution: string | null; evidenceReference: string | null; executedAtUtc: string | null }
export interface Regularity { status: string; asOfDate: string; scope?: string; sourceReference: string | null }

export interface MemberSelfProfile {
  member: { id: string; institutionalNumber: string | null; firstNames: string; lastNames: string; rut: string | null }
  contact: { email: string | null; phone: string | null; address: string | null; birthDate?: string | null; profession?: string | null }
  current: {
    membership: { organizationId: string; organization: string; organizationNumber: string | null; organizationType: string; membershipType: string; startDate: string; status: string } | null
    degree: { degree: string; eventType: string; effectiveDate: string; organizationId: string; organization: string } | null
    effectiveDegree: number
    institutionalStatus: { eventType: string; effectiveDate: string } | null
  }
  milestones: { initiation: string | null; wageIncrease: string | null; exaltation: string | null }
  regularity: {
    financial: { status: string; asOfDate: string; scope: string } | null
    hospitalaria: { status: string; asOfDate: string } | null
  }
  treasuryAccount: MemberTreasuryAccount
}

export interface MemberTreasuryPayment { id: string; receiptNumber: string; amount: number; currency?:'CLP'|'USD'; paymentMethod: string; paymentDate: string; reference: string | null }
export interface MemberTreasuryCharge { chargeId: string; organizationId: string; organization: string; currency?:'CLP'|'USD'; periodYear: number; periodMonth: number; chargedAmount: number; paidAmount: number; balance: number; periodStatus: 'overdue'|'due'|'partial'|'paid'|'future_due'|'advance_partial'|'advance_paid'; status: string; payments: MemberTreasuryPayment[] }
export interface MemberTreasuryCurrencyBalance { currency:'CLP'|'USD'; totalCharged:number; totalPaid:number; balance:number; overdueBalance:number; currentPeriodBalance:number; futurePeriodBalance:number; futurePaidAmount:number }
export interface MemberTreasuryCredit { id: string; currency: 'CLP' | 'USD'; receiptNumber: string; paymentDate: string; amount: number; reference: string | null }
export interface MemberTreasuryAccount { currency?:'CLP'|'USD'|null; currencies?:MemberTreasuryCurrencyBalance[]; totalCharged?: number|null; totalPaid?: number|null; balance?: number|null; overdueBalance?: number|null; currentPeriodBalance?: number|null; futurePeriodBalance?: number|null; futurePaidAmount?: number|null; unappliedCredits?: MemberTreasuryCredit[]; items: MemberTreasuryCharge[] }

export interface UpdateMemberSelfContactRequest { email?: string | null; phone?: string | null; address?: string | null; birthDate?: string | null; profession?: string | null }
export interface UpdateMemberSelfContactResponse { status: 'updated' | 'unchanged'; changedFields: string[] }

export type MembershipAccessTokenProvider = () => Promise<string | null>
interface MembershipApiClientOptions { baseUrl?: string; getAccessToken?: MembershipAccessTokenProvider; useMocks?: boolean; onUnauthorized?: () => Promise<void> }

const org1 = '11111111-1111-1111-1111-111111111111'
const org23 = '23232323-2323-2323-2323-232323232323'
const demoWorkshopNumbers = [1, ...Array.from({ length: 18 }, (_, index) => index + 2), 23]
const demoMembers: MemberDirectoryItem[] = demoWorkshopNumbers.flatMap(workshopNumber => {
  const memberPrefix = workshopNumber === 1 ? '11111111' : workshopNumber === 23 ? '23232323' : String(workshopNumber).padStart(8, '0')
  const roles = [...Array.from({ length: 12 }, () => 'master'), ...Array.from({ length: 5 }, () => 'fellowcraft'), ...Array.from({ length: 5 }, () => 'apprentice'), ...Array.from({ length: 2 }, () => 'past_active')]
  return roles.map((role, index) => {
    const transferred = workshopNumber === 23 && index === 0
    const memberId = transferred ? 'aaaaaaaa-6666-6666-6666-666666666666' : `${memberPrefix}-${String(index + 1).padStart(4, '0')}-0000-0000-${String(workshopNumber).padStart(12, '0')}`
    const roleLabel = role === 'master' ? 'Maestro operativo' : role === 'fellowcraft' ? 'Compañero' : role === 'apprentice' ? 'Aprendiz operativo' : 'PAS activo'
    return { memberId, displayName: `${roleLabel} ${String(index + 1).padStart(2, '0')} · Taller ${workshopNumber}`, institutionalNumber: `DEMO-${String(workshopNumber).padStart(2, '0')}-${String(index + 1).padStart(2, '0')}`, membershipStatus: transferred ? 'transferred' : 'active', membershipType: 'regular', startDate: `202${Math.min(6, 1 + (index % 5))}-03-12`, endDate: transferred ? '2026-06-30' : null, currentDegree: role === 'past_active' ? 'master' : role, institutionalStatus: transferred ? 'workshop_transfer' : role === 'past_active' ? 'past_active' : 'active' }
  })
})

const seedMember = demoMembers.find(x => x.memberId.endsWith('000000000001'))
if (seedMember) demoHistorySeed({ memberId: seedMember.memberId, memberName: seedMember.displayName, organizationId: org1, organizationName: 'Taller Demostrativo Nº 1', institutionalNumber: seedMember.institutionalNumber, targetOfficeId: null, targetOfficeBefore: null })

const accountEmails:Record<string,string>={
 '23232323-0002-0000-0000-000000000023':'hermano.demo23@example.invalid',
 '11111111-0001-0000-0000-000000000001':'hermano.demo1@example.invalid'
}
export function demoAccountCandidates(){return demoMembers.filter(m=>m.membershipStatus==='active'&&m.institutionalStatus==='active'&&accountEmails[m.memberId]).map(m=>{
 const number=Number(m.memberId.slice(-12));return{memberId:m.memberId,organizationId:number===23?'23232323-2323-2323-2323-232323232323':'11111111-1111-1111-1111-111111111111',name:m.displayName,email:accountEmails[m.memberId],workshop:`Taller Demostrativo Nº ${number}`}
})}
const demoSelfProfile: MemberSelfProfile = {
  member: { id: 'demo-self-member', institutionalNumber: 'DEMO-0001', firstNames: 'Hermano', lastNames: 'Demostrativo', rut: '12.345.678-5' },
  contact: { email: 'hermano.demo@ejemplo.cl', phone: '+56 9 0000 0000', address: 'Dirección ficticia para demostración', birthDate: '1978-03-14', profession: 'Profesional · dato ficticio' },
  current: {
    membership: { organizationId: org23, organization: 'Taller Demostrativo Nº 23', organizationNumber: '23', organizationType: 'workshop', membershipType: 'regular', startDate: '2013-10-12', status: 'active' },
    degree: { degree: '3', eventType: 'exaltation', effectiveDate: '2017-05-21', organizationId: org23, organization: 'Taller Demostrativo Nº 23' },
    effectiveDegree: 3,
    institutionalStatus: { eventType: 'active', effectiveDate: '2013-10-12' },
  },
  milestones: { initiation: '2013-10-12', wageIncrease: '2015-06-18', exaltation: '2017-05-21' },
  regularity: {
    financial: { status: 'up_to_date', asOfDate: '2026-09-08', scope: 'member' },
    hospitalaria: { status: 'up_to_date', asOfDate: '2026-09-08' },
  },
  treasuryAccount: {
    totalCharged: 75000,
    totalPaid: 50000,
    balance: 25000,
    overdueBalance: 25000,
    currentPeriodBalance: 0,
    futurePeriodBalance: 0,
    futurePaidAmount: 25000,
    unappliedCredits: [
      { id: 'credit-demo-clp', currency: 'CLP', receiptNumber: 'REC-DEMO-CREDITO-CLP', paymentDate: '2026-09-28', amount: 5000, reference: null },
      { id: 'credit-demo-usd', currency: 'USD', receiptNumber: 'REC-DEMO-CREDITO-USD', paymentDate: '2026-09-29', amount: 3.5, reference: null },
    ],
    items: [
      { chargeId: 'charge-demo-2025-12', organizationId: org23, organization: 'Taller Demostrativo Nº 23', periodYear: 2025, periodMonth: 12, chargedAmount: 25000, paidAmount: 0, balance: 25000, periodStatus: 'overdue', status: 'pending', payments: [] },
      { chargeId: 'charge-demo-2026-09', organizationId: org23, organization: 'Taller Demostrativo Nº 23', periodYear: 2026, periodMonth: 9, chargedAmount: 25000, paidAmount: 25000, balance: 0, periodStatus: 'paid', status: 'paid', payments: [{ id: 'payment-demo-2026-09', receiptNumber: 'REC-DEMO-003', amount: 25000, paymentMethod: 'transfer', paymentDate: '2026-09-10', reference: 'TRX-DEMO-003' }] },
      { chargeId: 'charge-demo-2026-10', organizationId: org23, organization: 'Taller Demostrativo Nº 23', periodYear: 2026, periodMonth: 10, chargedAmount: 25000, paidAmount: 25000, balance: 0, periodStatus: 'advance_paid', status: 'paid', payments: [{ id: 'payment-demo-2026-10', receiptNumber: 'REC-DEMO-004', amount: 25000, paymentMethod: 'transfer', paymentDate: '2026-09-27', reference: 'TRX-DEMO-004' }] },
    ],
  },
}

export interface RutAccessEntry { occurredAtUtc: string; actor: string; reason: string | null }

export class MembershipApiClient {
  private readonly baseUrl: string
  private readonly getAccessToken?: MembershipAccessTokenProvider
  readonly useMocks: boolean
  private readonly onUnauthorized?: () => Promise<void>
  private readonly mockSelfContact = { ...demoSelfProfile.contact }

  constructor(options: MembershipApiClientOptions = {}) {
    this.baseUrl = (options.baseUrl ?? '').replace(/\/$/, '')
    this.getAccessToken = options.getAccessToken
    this.useMocks = options.useMocks ?? false
    this.onUnauthorized = options.onUnauthorized
  }

  async getMembers(organizationId: string, filters: { query?: string; status?: string; limit?: number } = {}): Promise<MemberDirectoryResponse> {
    if (this.useMocks) {
      const workshopNumber = organizationId === org23 ? '23' : organizationId === org1 ? '1' : String(parseInt(organizationId.slice(-12), 10))
      let items = demoMembers.filter(x => x.memberId.endsWith(String(workshopNumber).padStart(12, '0')))
      if (organizationId === org23) items = demoMembers.filter(x => x.memberId.endsWith('000000000023') || x.memberId === 'aaaaaaaa-6666-6666-6666-666666666666')
      if (filters.status) items = items.filter(x => x.membershipStatus === filters.status)
      if (filters.query?.trim()) { const q = normalize(filters.query); items = items.filter(x => normalize(`${x.displayName} ${x.institutionalNumber ?? ''}`).includes(q)) }
      const max = Math.max(1, Math.min(filters.limit ?? 100, 250))
      return { organization: { id: organizationId, name: `Taller Demostrativo Nº ${workshopNumber}`, number: workshopNumber, type: 'workshop' }, total: items.length, returned: Math.min(items.length, max), items: items.slice(0, max).map(x => ({ ...x, hasPhoto: demoHasPhoto(x.memberId) })) }
    }
    const query = new URLSearchParams({ organizationId })
    if (filters.query?.trim()) query.set('query', filters.query.trim())
    if (filters.status) query.set('status', filters.status)
    if (filters.limit) query.set('limit', String(filters.limit))
    return this.request<MemberDirectoryResponse>(`/api/members?${query}`)
  }

  async getProfile(memberId: string): Promise<MemberProfile> {
    if (this.useMocks) {
      const item = demoMembers.find(x => x.memberId === memberId)
      if (!item) throw new Error('La ficha solicitada no existe en el QA.')
      const profile = mockProfile(item)
      return demoHistoryApplyToProfile(profile, (profile.memberships[0]?.organization ?? "Taller"))
    }
    return this.request<MemberProfile>(`/api/members/${encodeURIComponent(memberId)}/profile`)
  }

  /** Historia del hermano: propuestas de la Secretaría del Taller (cargos y fechas de iniciación, aumento de salario y exaltación). */
  async getMemberHistory(organizationId: string, memberId: string): Promise<MemberHistorySnapshot> {
    if (this.useMocks) return { ...demoHistoryList(organizationId, memberId), orderOffices: (await import('./orderOfficeDemo')).sharedOrderOfficeDemo.forMember(memberId) }
    return this.request<MemberHistorySnapshot>(`/api/secretaria/talleres/${encodeURIComponent(organizationId)}/hermanos/${encodeURIComponent(memberId)}/historia`)
  }

  /** Registro directo de un cargo del Taller (Secretaría). */
  async registerMemberOffice(organizationId: string, memberId: string, input: OfficeInput, existing: { officeType: string; period: string }[] = []): Promise<void> {
    if (this.useMocks) { demoHistoryRegisterOffice(organizationId, memberId, input, existing); return }
    await this.request(`/api/secretaria/talleres/${encodeURIComponent(organizationId)}/hermanos/${encodeURIComponent(memberId)}/historia/cargos`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(input) })
  }

  /** Edición directa de un cargo del Taller (Secretaría o Venerable). */
  async updateMemberOffice(organizationId: string, memberId: string, officeId: string, input: OfficeInput): Promise<void> {
    if (this.useMocks) { demoHistoryUpdateOffice(officeId, input); return }
    await this.request(`/api/secretaria/talleres/${encodeURIComponent(organizationId)}/hermanos/${encodeURIComponent(memberId)}/historia/cargos/${encodeURIComponent(officeId)}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(input) })
  }

  async proposeMemberHistory(organizationId: string, memberId: string, body: MemberHistoryRequest): Promise<HistoryProposal> {
    if (this.useMocks) {
      const item = demoMembers.find(x => x.memberId === memberId)
      return demoHistoryPropose(organizationId, item ? (mockProfile(item).memberships[0]?.organization ?? "Taller") : 'Taller', memberId, item?.displayName ?? 'Hermano', item?.institutionalNumber ?? null, body)
    }
    return this.request<HistoryProposal>(`/api/secretaria/talleres/${encodeURIComponent(organizationId)}/hermanos/${encodeURIComponent(memberId)}/historia`, { method: 'POST', body: JSON.stringify(body) })
  }

  /** «Ver completo» del RUT de un tercero (#609): motivo de catálogo; el servidor audita antes de responder. */
  async revealMemberRut(memberId: string, reason: string): Promise<{ rut: string; expiresInSeconds: number }> {
    if (this.useMocks) {
      if (!reason) throw new Error('Seleccione un motivo válido para ver el RUT completo.')
      return { rut: '12.345.678-5', expiresInSeconds: 10 }
    }
    return this.request(`/api/members/${encodeURIComponent(memberId)}/rut/reveal`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ reason }),
    })
  }

  /** Quién abrió mi RUT completo, cuándo y con qué motivo (transparencia para el propio Hermano). */
  async getMyRutAccess(): Promise<RutAccessEntry[]> {
    if (this.useMocks) return [
      { occurredAtUtc: '2026-12-22T15:20:00Z', actor: 'Secretaría del Taller · Demostración', reason: 'identity_verification' },
      { occurredAtUtc: '2026-12-10T13:05:00Z', actor: 'Venerable Maestro · Demostración', reason: 'authorized_procedure' },
    ]
    return (await this.request<{ items: RutAccessEntry[] }>('/api/member-self/rut/accesos')).items
  }

  async downloadMyData() { return (await import('./memberDataExport')).downloadMemberData({ useMocks: this.useMocks, baseUrl: this.baseUrl, token: await this.getAccessToken?.(), onUnauthorized: this.onUnauthorized }) }

  private mockPhoto: { url: string; visible: boolean } | null = null
  private readonly photoUrlCache = new Map<string, string>()

  async getOwnPhotoStatus(): Promise<{ hasPhoto: boolean; visibleToMembers: boolean }> {
    if (this.useMocks) return { hasPhoto: this.mockPhoto !== null, visibleToMembers: this.mockPhoto?.visible ?? false }
    return this.request('/api/member-self/photo')
  }

  /** Foto propia (siempre visible para su titular) como URL de objeto; null si no tiene. */
  async getOwnPhotoUrl(): Promise<string | null> {
    if (this.useMocks) return this.mockPhoto?.url ?? null
    return this.fetchPhoto('/api/member-self/photo/content')
  }

  async uploadOwnPhoto(photo: Blob): Promise<{ hasPhoto: boolean; visibleToMembers: boolean }> {
    if (this.useMocks) {
      this.mockPhoto = { url: URL.createObjectURL(photo), visible: this.mockPhoto?.visible ?? false }
      return { hasPhoto: true, visibleToMembers: this.mockPhoto.visible }
    }
    return this.request('/api/member-self/photo', { method: 'PUT', headers: { 'Content-Type': photo.type || 'image/jpeg' }, body: photo })
  }

  async removeOwnPhoto(): Promise<void> {
    if (this.useMocks) { this.mockPhoto = null; return }
    await this.requestNoContent('/api/member-self/photo', { method: 'DELETE' })
  }

  async setOwnPhotoVisibility(visible: boolean): Promise<{ hasPhoto: boolean; visibleToMembers: boolean }> {
    if (this.useMocks) {
      if (!this.mockPhoto) throw new Error('Primero suba una foto.')
      this.mockPhoto.visible = visible
      return { hasPhoto: true, visibleToMembers: visible }
    }
    return this.request('/api/member-self/photo/visibility', { method: 'PUT', body: JSON.stringify({ visible }) })
  }

  /** Foto de otro Hermano; solo existe si él la hizo visible. */
  async getMemberPhotoUrl(memberId: string): Promise<string | null> {
    if (this.useMocks) return demoPhotoFor(memberId)
    const cached = this.photoUrlCache.get(memberId)
    if (cached) return cached
    const url = await this.fetchPhoto(`/api/member-photos/${encodeURIComponent(memberId)}`)
    if (url) this.photoUrlCache.set(memberId, url)
    return url
  }

  private async fetchPhoto(path: string): Promise<string | null> {
    const token = await this.getAccessToken?.()
    if (!token) return null
    const response = await fetch(`${this.baseUrl}${path}`, { credentials: 'omit', redirect: 'error', cache: 'no-cache', headers: { Authorization: `Bearer ${token}` } })
    if (response.status === 401) await this.onUnauthorized?.()
    if (!response.ok) return null
    return URL.createObjectURL(await response.blob())
  }

  private async requestNoContent(path: string, init: RequestInit): Promise<void> {
    const token = await this.getAccessToken?.()
    if (!token) throw new Error('Debe ingresar para modificar su ficha.')
    const response = await fetch(`${this.baseUrl}${path}`, { ...init, credentials: 'omit', redirect: 'error', cache: 'no-store', headers: { Authorization: `Bearer ${token}` } })
    if (response.status === 401) await this.onUnauthorized?.()
    if (!response.ok && response.status !== 204) {
      const problem = await response.json().catch(() => null) as { message?: string } | null
      throw new Error(problem?.message ?? `La API respondió ${response.status}.`)
    }
  }

  async getOwnOffices(): Promise<{total:number;items:OwnOffice[]}> {
    if(this.useMocks) return {total:1,items:[{id:'own-office-demo',cargo:'secretary',periodo:'2025',tallerId:org23,taller:'Taller Demostrativo Nº 23',desde:'2025-01-01',hasta:'2025-12-31'}]}
    return this.request('/api/membership/me/cargos')
  }
  async getOwnAttendance(filters:{tipo?:OwnAttendance['tipo'];desde?:string;hasta?:string}={}):Promise<OwnAttendanceResponse> {
    if(this.useMocks) {
      const today=new Intl.DateTimeFormat('en-CA',{timeZone:'America/Santiago',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date())
      const desde=filters.desde??`${Number(today.slice(0,4))-1}${today.slice(4)}`,hasta=filters.hasta??today
      if(desde>hasta)throw new Error('El rango de fechas no es válido.')
      const rows:OwnAttendance[]=[{id:'own-meeting-demo',fecha:'2026-09-12',tipo:'tenida',tema:'Tenida demostrativa',tallerId:org23,taller:'Taller Demostrativo Nº 23',estado:'presente'},{id:'own-ceremony-demo',fecha:'2026-09-19',tipo:'ceremonia',tema:'Ceremonia demostrativa',tallerId:org23,taller:'Taller Demostrativo Nº 23',estado:'justificado'},{id:'own-instruction-demo',fecha:'2026-09-26',tipo:'instruccion',tema:'Instrucción demostrativa',tallerId:org23,taller:'Taller Demostrativo Nº 23',estado:'ausente'}]
      const items=rows.filter(x=>(!filters.tipo||x.tipo===filters.tipo)&&x.fecha>=desde&&x.fecha<=hasta).sort((a,b)=>b.fecha.localeCompare(a.fecha))
      return {desde,hasta,items,resumen:{total:items.length,presente:items.filter(x=>x.estado==='presente').length,justificado:items.filter(x=>x.estado==='justificado').length,ausente:items.filter(x=>x.estado==='ausente').length}}
    }
    const q=new URLSearchParams(filters);return this.request(`/api/membership/me/asistencias${q.size?'?'+q:''}`)
  }
  async getOwnHospitalaria():Promise<{total:number;items:OwnHospitalaria[]}> {
    if(this.useMocks)return {total:2,items:[{id:'own-replenishment-demo-pending',caseId:'death-demo-2',tallerId:org23,taller:'Taller Demostrativo Nº 23',fecha:'2026-10-01',hermanoFallecido:'Segundo hermano fallecido demostrativo',moneda:'CLP',monto:1500,pagado:0,saldo:1500,estado:'pending',fechaPago:null,comprobantes:[],decreto:{numero:'DEMO-1500',fecha:'2026-01-01',vigencia:'2026-01-01',respaldo:'Referencia ficticia de decreto'}},{id:'own-replenishment-demo',caseId:'death-demo-1',tallerId:org23,taller:'Taller Demostrativo Nº 23',fecha:'2026-09-10',hermanoFallecido:'Hermano fallecido demostrativo',moneda:'CLP',monto:1500,pagado:1500,saldo:0,estado:'paid',fechaPago:'2026-09-12',comprobantes:[{id:'hospitalaria-payment-demo',receiptNumber:'HOSP-DEMO-001',paymentDate:'2026-09-12',amount:1500,reference:'TRX-HOSP-DEMO-001'}],decreto:{numero:'DEMO-1500',fecha:'2026-01-01',vigencia:'2026-01-01',respaldo:'Referencia ficticia de decreto'}}]}
    return this.request('/api/membership/me/hospitalaria')
  }

  /** Recibos de derechos de ceremonia del propio hermano (identidad por token). */
  async getOwnCeremonyReceipts(): Promise<{ total: number; items: OwnCeremonyReceipt[] }> {
    if (this.useMocks) return { total: 1, items: [{ id: 'ceremony-payment-demo', ceremonyRequestId: 'ceremony-demo-1', receiptNumber: 'CER-2026-DEMO01', organization: 'Taller Demostrativo Nº 23', ceremonyType: 'wage_increase', currency: 'CLP', paymentDate: '2026-08-20', amount: 35000, paymentMethod: 'transferencia' }] }
    return this.request('/api/membership/me/comprobantes/ceremonia')
  }

  /** El identificador selecciona un movimiento propio, jamás un hermano arbitrario. */
  async getOwnReceipt(kind: 'tesoreria' | 'hospitalaria' | 'ceremonia', id: string): Promise<OwnReceiptDocument> {
    if (this.useMocks) {
      if (kind === 'ceremonia') {
        const own = await this.getOwnCeremonyReceipts()
        const payment = own.items.find(value => value.id === id)
        if (payment) return { kind, receiptNumber: payment.receiptNumber, organization: payment.organization,
          currency: payment.currency, paymentDate: payment.paymentDate, receivedAmount: payment.amount,
          paymentMethod: payment.paymentMethod, unallocatedAmount: 0, corrections: [],
          lines: [{ description: 'Derecho de ceremonia: Aumento de salario', amount: payment.amount, periodYear: null, periodMonth: null }] }
      } else if (kind === 'hospitalaria') {
        const own = await this.getOwnHospitalaria()
        for (const item of own.items) {
          const payment = item.comprobantes.find(value => value.id === id)
          if (payment) return { kind, receiptNumber: payment.receiptNumber, organization: item.taller,
            currency: 'CLP', paymentDate: payment.paymentDate, receivedAmount: payment.amount,
            paymentMethod: 'transferencia', unallocatedAmount: 0, corrections: [],
            lines: [{ description: `Reposición por fallecimiento: ${item.hermanoFallecido}`, amount: payment.amount, periodYear: null, periodMonth: null }] }
        }
      } else {
        for (const charge of demoSelfProfile.treasuryAccount.items) {
          const payment = charge.payments.find(value => value.id === id)
          if (payment) return { kind, receiptNumber: payment.receiptNumber, organization: charge.organization,
            currency: (payment.currency ?? charge.currency ?? 'CLP'), paymentDate: payment.paymentDate,
            receivedAmount: payment.amount, paymentMethod: payment.paymentMethod, unallocatedAmount: 0, corrections: [],
            lines: [{ description: 'Cuota registrada', amount: payment.amount, periodYear: charge.periodYear, periodMonth: charge.periodMonth }] }
        }
        const credit = demoSelfProfile.treasuryAccount.unappliedCredits?.find(value => value.id === id)
        if (credit) return { kind, receiptNumber: credit.receiptNumber, organization: 'Taller Demostrativo Nº 23',
          currency: credit.currency, paymentDate: credit.paymentDate, receivedAmount: credit.amount,
          paymentMethod: 'transferencia', unallocatedAmount: credit.amount, corrections: [], lines: [] }
      }
      throw new Error('El comprobante solicitado no existe en la demostración.')
    }
    return this.request<OwnReceiptDocument>(`/api/membership/me/comprobantes/${kind}/${encodeURIComponent(id)}`)
  }

  async getSelfProfile(): Promise<MemberSelfProfile> {
    if (this.useMocks) return { ...demoSelfProfile, contact: { ...this.mockSelfContact } }
    return this.request<MemberSelfProfile>('/api/member-self/profile')
  }

  async updateSelfContact(request: UpdateMemberSelfContactRequest): Promise<UpdateMemberSelfContactResponse> {
    if (this.useMocks) {
      const changedFields: string[] = []
      for (const key of ['email', 'phone', 'address', 'birthDate', 'profession'] as const) {
        if ((key === 'birthDate' || key === 'profession') && request[key] === undefined) continue
        const next = request[key] ?? null
        if (this.mockSelfContact[key] !== next) {
          this.mockSelfContact[key] = next
          changedFields.push(key)
        }
      }
      return { status: changedFields.length ? 'updated' : 'unchanged', changedFields }
    }
    return this.request<UpdateMemberSelfContactResponse>('/api/member-self/contact', {
      method: 'PUT',
      body: JSON.stringify(request),
    })
  }

  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const headers = new Headers(init.headers)
    headers.set('Accept', 'application/json')
    if (init.body !== undefined && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
    const token = await this.getAccessToken?.()
    if (!token) throw new Error('Debe ingresar para consultar fichas institucionales.')
    headers.set('Authorization', `Bearer ${token}`)
    const response = await fetch(`${this.baseUrl}${path}`, { ...init, credentials: 'omit', redirect: 'error', cache: 'no-store', headers })
    if (!response.ok) {
      if (response.status === 401) await this.onUnauthorized?.()
      if (response.status === 403) { const denied = await response.json().catch(() => null) as { message?: string } | null; throw new Error(denied?.message ?? 'Su cuenta no tiene permiso para consultar o modificar esta ficha institucional.') }
      if (response.status === 404) throw new Error('Su identidad autenticada todavía no está vinculada a una ficha de Hermano.')
      const problem = await response.json().catch(() => null) as { message?: string } | null
      throw new Error(problem?.message ?? `La API respondió ${response.status} ${response.statusText}.`)
    }
    return response.json() as Promise<T>
  }
}

/** Fotos ficticias (siluetas de colores) para la demo: solo algunos Hermanos hicieron visible la suya. */
const demoPhotoColors = ['#1e3a8a', '#0f766e', '#9a3412', '#6b21a8']
function demoPhotoIndex(memberId: string) { let h = 0; for (const c of memberId) h = (h * 31 + c.charCodeAt(0)) >>> 0; return h % 5 }
export function demoHasPhoto(memberId: string) { return demoPhotoIndex(memberId) < 4 }
function demoPhotoFor(memberId: string): string | null {
  if (!demoHasPhoto(memberId)) return null
  const color = demoPhotoColors[demoPhotoIndex(memberId)]
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"><rect width="100" height="100" fill="${color}"/><circle cx="50" cy="38" r="18" fill="#f3d9b1"/><path d="M14 100c2-26 20-38 36-38s34 12 36 38z" fill="#f3d9b1" opacity=".9"/></svg>`
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`
}

function mockProfile(item: MemberDirectoryItem): MemberProfile {
  const transferred = item.membershipStatus === 'transferred'
  const activeOrg = transferred ? org23 : org1
  const orgName = transferred ? 'Taller Demostrativo Nº 23' : 'Taller Demostrativo Nº 1'
  const currentMembership: MemberMembership = { id: `m-${item.memberId}`, organizationId: activeOrg, organization: orgName, organizationNumber: transferred ? '23' : '1', organizationType: 'workshop', membershipType: 'regular', startDate: transferred ? '2026-07-01' : item.startDate, endDate: null, status: 'active', endReason: null, evidenceReference: null }
  const degree: MemberDegreeEvent = { id: `d-${item.memberId}`, degree: item.currentDegree ?? 'apprentice', eventType: item.currentDegree === 'master' ? 'exaltation' : item.currentDegree === 'fellowcraft' ? 'wage_increase' : 'initiation', effectiveDate: item.currentDegree === 'master' ? '2020-08-12' : item.startDate, organizationId: activeOrg, organization: orgName, evidenceReference: null }
  const statusEvent: MemberStatusEvent = { id: `s-${item.memberId}`, eventType: 'active', effectiveDate: currentMembership.startDate, recordedAtUtc: '2026-09-08T12:00:00Z', reason: null, organizationId: activeOrg, organization: orgName, evidenceReference: null, notes: null }
  const office: MemberOffice[] = item.currentDegree === 'master' ? [{ id: `o-${item.memberId}`, officeType: 'maestro_de_ceremonias', period: '2026', organizationId: activeOrg, organization: orgName, startDate: '2026-01-01', endDate: null, evidenceReference: 'ACTA-DEMO-2026-01' }] : []
  if (transferred && item.currentDegree === 'master') office.unshift({ id: `o-old-${item.memberId}`, officeType: 'secretary', period: '2023–2024', organizationId: org1, organization: 'Taller Demostrativo Nº 1', startDate: '2023-03-01', endDate: '2025-02-28', evidenceReference: 'ACTA-DEMO-2023-04' })
  const oldMembership: MemberMembership = { ...currentMembership, id: `old-${item.memberId}`, organizationId: org1, organization: 'Taller Demostrativo Nº 1', organizationNumber: '1', startDate: item.startDate, endDate: '2026-06-30', status: 'transferred', endReason: 'Cambio de Taller aprobado', evidenceReference: 'TR-DEMO-001' }
  const transfer: MemberTransfer = { id: `t-${item.memberId}`, sourceOrganizationId: org1, sourceOrganization: 'Taller Demostrativo Nº 1', targetOrganizationId: org23, targetOrganization: 'Taller Demostrativo Nº 23', requestedDate: '2026-06-10', proposedEffectiveDate: '2026-07-01', approvedEffectiveDate: '2026-07-01', status: 'executed', reason: 'Continuidad de trabajo logial.', resolution: 'Traslado aprobado con historial preservado.', evidenceReference: 'TR-DEMO-001', executedAtUtc: '2026-07-01T15:00:00Z' }
  const parts = item.displayName.split(' ')
  return { member: { id: item.memberId, personId: `p-${item.memberId}`, institutionalNumber: item.institutionalNumber, firstNames: parts.slice(0, -2).join(' ') || parts[0], lastNames: parts.slice(-2).join(' '), createdAtUtc: '2026-09-08T12:00:00Z', rutMasked: '12.345.***-5', hasPhoto: demoHasPhoto(item.memberId) }, contactVisible: true, contact: { email: accountEmails[item.memberId]??null, phone: null, address: null }, scope: 'order', current: { membership: currentMembership, degree, institutionalStatus: statusEvent, offices: office }, memberships: transferred ? [currentMembership, oldMembership] : [currentMembership], degreeEvents: [degree], offices: office, statusEvents: [statusEvent], transfers: transferred ? [transfer] : [], regularity: { financial: { status: item.displayName.includes('Marcelo') ? 'delinquent' : 'up_to_date', asOfDate: '2026-09-08', scope: 'member', sourceReference: 'TES-DEMO' }, hospitalaria: { status: 'up_to_date', asOfDate: '2026-09-08', sourceReference: 'HOSP-DEMO' } } }
}

export function createDefaultMembershipApiClient(getAccessToken?: MembershipAccessTokenProvider, onUnauthorized?: () => Promise<void>): MembershipApiClient {
  const baseUrl = import.meta.env.VITE_API_BASE_URL ?? ''
  const useMocks = import.meta.env.VITE_USE_MOCKS === 'true'
  const url = new URL(baseUrl || '/', window.location.origin)
  if (url.origin !== window.location.origin || url.username || url.password || url.search || url.hash) throw new Error('Fichas institucionales deben usar el mismo origen mediante el proxy institucional.')
  return new MembershipApiClient({ baseUrl, useMocks, getAccessToken, onUnauthorized })
}

function normalize(value: string) { return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim() }
