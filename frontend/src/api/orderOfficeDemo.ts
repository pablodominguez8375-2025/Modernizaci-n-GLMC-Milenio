import type { OrderOffice, OrderOfficeCatalog } from './pmgmApi'

/**
 * Demo de «Cargos de la Orden»: mismas reglas y mensajes que la API real (OrderOfficeEndpoints), con datos sintéticos.
 * Mantiene el registro en memoria para que registrar, editar y cerrar se vean igual que en QA.
 */
const options: OrderOfficeCatalog['officeOptions'] = [
  ['gran_maestro', 'Gran Maestro'], ['inmediato_ex_gran_maestro', 'Inmediato Ex Gran Maestro'],
  ['gran_primer_vigilante', 'Gran Primer Vigilante'], ['gran_segundo_vigilante', 'Gran Segundo Vigilante'],
  ['gran_orador', 'Gran Orador/a'], ['gran_secretario', 'Gran Secretario/a'], ['gran_tesorero', 'Gran Tesorero/a'],
  ['gran_hospitalario', 'Gran Hospitalario/a'], ['gran_archivero', 'Gran Archivero/a'],
  ['bibliotecario', 'Bibliotecario/a'], ['comunicaciones', 'Comunicaciones'], ['administracion_museo', 'Administración de Museo'],
  ['regimen_interior', 'Régimen Interior'], ['jefatura_departamento_docencia', 'Jefe/a del Departamento de Docencia Masónica'],
  ['jefatura_departamento_accion', 'Jefe/a del Departamento de Acción Masónica'],
  ['jefatura_departamento_publicaciones', 'Jefe/a del Departamento de Publicaciones'],
  ['gran_canciller', 'Gran Canciller (Relaciones Exteriores)'], ['delegado_regional', 'Delegado/a Regional o Especial del Gran Maestro'],
].map(([code, name]) => ({ code, name, category: 'administrative', isAdjunct: false, multiHolder: code === 'delegado_regional' }))

export const orderOfficeDemoMembers = [
  { id: 'demo-hermano-1', name: 'Hermano Demo Uno', institutionalNumber: 'D-001', degree: 'Maestro' },
  { id: 'demo-hermano-2', name: 'Hermano Demo Dos', institutionalNumber: 'D-002', degree: 'Maestro' },
  { id: 'demo-hermano-3', name: 'Hermana Demo Tres', institutionalNumber: 'D-003', degree: 'Maestro' },
]
const todayIso = () => new Date().toISOString().slice(0, 10)
export const demoSelfMemberId = 'demo-hermano-1'
const supportTypes = ['decreto', 'resolucion', 'acta', 'autorizacion']
export type OrderOfficePayload = Record<string, unknown>

export class OrderOfficeDemo {
  private offices: OrderOffice[] = []

  /** Cargos de la Orden de un Hermano para su historia (sin respaldo). */
  forMember(memberId: string) { return this.offices.filter(o => o.memberId === memberId).map(o => ({ id: o.id, officeType: o.officeType, period: o.period, startDate: o.startDate, endDate: o.endDate })) }

  /** Titulares con cargo vigente (sin fecha de término pasada) de un cargo de la Orden. */
  currentOfficeHolders(officeCode: string): OrderOffice[] {
    const today = todayIso()
    return this.offices.filter(o => o.officeType === officeCode && (!o.endDate || o.endDate >= today)).map(o => ({ ...o }))
  }
  catalog(): OrderOfficeCatalog { return { offices: this.offices.map(o => ({ ...o })), officeOptions: options } }

  searchMembers(q: string) {
    const term = q.trim().toLowerCase()
    return term.length < 2 ? [] : orderOfficeDemoMembers.filter(m => m.name.toLowerCase().includes(term))
  }

  private validate(p: OrderOfficePayload, id: string | null) {
    const code = String(p.officeCode ?? ''); const option = options.find(o => o.code === code)
    if (!option) throw new Error('Elija un cargo vigente del catálogo de la Orden.')
    const reason = String(p.reason ?? '').trim()
    if (reason.length < 10 || reason.length > 500) throw new Error('El motivo debe tener entre 10 y 500 caracteres.')
    if (!supportTypes.includes(String(p.supportType ?? '')) || !String(p.supportReference ?? '').trim() || !p.supportDate || !String(p.supportAuthority ?? '').trim())
      throw new Error('El respaldo es obligatorio: tipo, referencia, fecha y autoridad, además del motivo.')
    const start = p.startDate ? String(p.startDate) : null; const end = p.endDate ? String(p.endDate) : null
    if (!start || (end && end < start)) throw new Error('Indique una fecha de inicio válida; el término no puede ser anterior al inicio.')
    const memberId = String(p.memberId ?? '')
    if (!orderOfficeDemoMembers.some(m => m.id === memberId)) throw new Error('El hermano indicado no existe.')
    const overlaps = (o: OrderOffice) => o.id !== id && o.officeType === code && (!o.startDate || o.startDate <= (end ?? '9999-12-31')) && (!o.endDate || o.endDate >= start)
    if (!(option as { multiHolder?: boolean }).multiHolder && this.offices.some(overlaps))
      throw new Error('Ya existe un titular de ese cargo en ese período. Ciérrelo antes de registrar otro.')
    if ((option as { multiHolder?: boolean }).multiHolder && this.offices.some(o => overlaps(o) && o.memberId === memberId))
      throw new Error('Ese Hermano ya tiene este cargo en ese período.')
    if (memberId === demoSelfMemberId) throw new Error('No puede asignarse un cargo a sí mismo.')
    return { code, memberId, start, end, reason }
  }

  private apply(target: OrderOffice, p: OrderOfficePayload, v: ReturnType<OrderOfficeDemo['validate']>) {
    const m = orderOfficeDemoMembers.find(x => x.id === v.memberId)
    Object.assign(target, { memberId: v.memberId, member: m?.name, officeType: v.code, period: String(p.period ?? 'Orden'), startDate: v.start, endDate: v.end, reason: v.reason,
      supportType: String(p.supportType), supportReference: String(p.supportReference).trim(), supportDate: String(p.supportDate), supportAuthority: String(p.supportAuthority).trim() })
    return { ...target }
  }

  register(p: OrderOfficePayload): OrderOffice {
    const v = this.validate(p, null)
    const created = this.apply({ id: crypto.randomUUID(), memberId: '', officeType: '', period: 'Orden', startDate: null, endDate: null }, p, v)
    this.offices = [created, ...this.offices]
    return created
  }

  update(id: string, p: OrderOfficePayload): OrderOffice {
    const target = this.offices.find(o => o.id === id)
    if (!target) throw new Error('El cargo de la Orden no existe.')
    return this.apply(target, p, this.validate(p, id))
  }

  close(id: string, p: { endDate?: string | null; reason?: string | null }): OrderOffice {
    const target = this.offices.find(o => o.id === id)
    if (!target) throw new Error('El cargo de la Orden no existe.')
    const today = new Date().toISOString().slice(0, 10)
    if (target.endDate && target.endDate <= today) throw new Error('El cargo ya está cerrado.')
    const end = p.endDate || today
    if (target.startDate && end < target.startDate) throw new Error('La fecha de término no puede ser anterior al inicio del cargo.')
    if ((p.reason ?? '').trim().length > 500) throw new Error('El motivo del cierre admite hasta 500 caracteres.')
    target.endDate = end
    return { ...target }
  }
}

/** Instancia única: la pantalla «Cargos de la Orden» y la historia del Hermano muestran lo mismo en la demo. */
export const sharedOrderOfficeDemo = new OrderOfficeDemo()
