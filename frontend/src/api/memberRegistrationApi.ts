import type { CreateMemberRegistrationRequest, MemberRegistration, MemberRegistrationStatus, MemberRegistrationsResponse } from './lodgeApi'

interface Ctx { mock: boolean; store: MemberRegistration[]; get: <T>(path: string) => Promise<T>; post: <T>(path: string, body: unknown) => Promise<T> }

/** Alta de hermanos: llamadas reales y lógica de la demo (datos ficticios). Se carga bajo demanda para no engordar el arranque. */
export function registrationOps(ctx: Ctx) {
  const base = '/api/gestion-logial/altas-hermanos'
  return {
    list: async (organizationId?: string, status?: MemberRegistrationStatus): Promise<MemberRegistrationsResponse> => {
      if (ctx.mock) return listRegistrations(ctx.store, organizationId, status)
      const query = new URLSearchParams(Object.entries({ organizationId, status }).filter(([, v]) => v) as string[][]).toString()
      return ctx.get<MemberRegistrationsResponse>(`${base}?${query}`)
    },
    create: async (payload: CreateMemberRegistrationRequest): Promise<MemberRegistration> => ctx.mock ? createRegistration(ctx.store, payload) : ctx.post<MemberRegistration>(`${base}/`, payload),
    decide: async (id: string, decision: 'approved' | 'rejected', resolution: string): Promise<MemberRegistration> =>
      ctx.mock ? decideRegistration(ctx.store, id, decision, resolution) : ctx.post<MemberRegistration>(`${base}/${encodeURIComponent(id)}/decision`, { decision, resolution }),
  }
}

export function listRegistrations(store: MemberRegistration[], organizationId?: string, status?: MemberRegistrationStatus): MemberRegistrationsResponse {
  const items = store.filter(item => (!organizationId || item.organizationId === organizationId) && (!status || item.status === status)).map(item => ({ ...item }))
  return { total: items.length, items }
}

export function createRegistration(store: MemberRegistration[], payload: CreateMemberRegistrationRequest): MemberRegistration {
  const rut = normalizeDemoRut(payload.rut)
  if (!rut) throw new Error('El RUT no es válido.')
  if (!payload.firstNames.trim() || !payload.lastNames.trim()) throw new Error('Los nombres y apellidos son obligatorios.')
  if (payload.evidenceReference.trim().length < 3) throw new Error('Debe indicar la referencia documental del antecedente.')
  if (store.some(item => item.organizationId === payload.organizationId && item.rut === rut && item.status !== 'rejected')) throw new Error('Ya existe una solicitud de alta pendiente o aprobada para ese RUT en este Taller.')
  const item: MemberRegistration = { id: crypto.randomUUID(), organizationId: payload.organizationId, firstNames: payload.firstNames.trim(), lastNames: payload.lastNames.trim(), rut, email: payload.email?.trim() || null, grade: payload.grade, membershipType: payload.membershipType, startDate: payload.startDate, evidenceReference: payload.evidenceReference.trim(), status: 'pending', resolution: null, createdMemberId: null, createdAtUtc: new Date().toISOString(), decidedAtUtc: null }
  store.unshift(item)
  return { ...item }
}

export function decideRegistration(store: MemberRegistration[], requestId: string, decision: 'approved' | 'rejected', resolution: string): MemberRegistration {
  const item = store.find(x => x.id === requestId)
  if (!item) throw new Error('Solicitud no encontrada.')
  if (item.status !== 'pending') throw new Error('Esta solicitud ya fue resuelta.')
  if (resolution.trim().length < 10) throw new Error('La resolución debe contener entre 10 y 2000 caracteres.')
  item.status = decision; item.resolution = resolution.trim(); item.decidedAtUtc = new Date().toISOString()
  if (decision === 'approved') item.createdMemberId = crypto.randomUUID()
  return { ...item }
}

function normalizeDemoRut(value: string): string | null {
  const match = /^(\d{1,2}\.?\d{3}\.?\d{3})-?([\dkK])$/.exec(value.trim())
  if (!match) return null
  const body = match[1].replace(/\./g, '').replace(/^0+/, '')
  let sum = 0
  for (let i = 0; i < body.length; i++) sum += Number(body[body.length - 1 - i]) * (2 + (i % 6))
  const v = 11 - (sum % 11)
  const expected = v === 11 ? '0' : v === 10 ? 'K' : String(v)
  return match[2].toUpperCase() === expected ? `${body}-${expected}` : null
}
