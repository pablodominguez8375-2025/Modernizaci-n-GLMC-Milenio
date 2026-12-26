import { evaluateChamberVote } from '../chamberVote'
import type { AdvancementAnnexSubmission, AdvancementDispensationDeclarationPayload, AdvancementDispensationView, AdvancementRequestAnnex, AdvancementRequestItem, CreateAdvancementRequestPayload } from './pmgmApi'

/** Simulación de la demo: el servidor real evalúa asistencias, instrucciones y planchas; aquí se usa la antigüedad de membresía. */
const DEMO_MIN_MEMBERSHIP_MONTHS = 12

const DEMO_ANNEXES: Omit<AdvancementRequestAnnex, 'present' | 'reference'>[] = [
  { code: 'taller_ultimo_pago_cuota', label: 'Cuadro del Taller del último pago y comprobante de la cuota mensual', required: true, condition: null },
  { code: 'derecho_ceremonia_beneficiario', label: 'Comprobante del derecho de la ceremonia con nombre del beneficiario', required: true, condition: null },
  { code: 'fondo_defuncion_reposiciones', label: 'Reposiciones del Fondo de Defunción', required: true, condition: null },
  { code: 'cuota_hospitalidad', label: 'Cuota de Hospitalidad', required: false, condition: 'Sólo logias de Santiago' },
  { code: 'antecedentes_cedula', label: 'Certificado de antecedentes y cédula de identidad', required: true, condition: null },
  { code: 'decreto_1719_extranjero', label: 'Decreto n.º 1719', required: false, condition: 'Sólo si la persona es extranjera' }
]

/** Demo de las solicitudes de Aumento de Salario y Exaltación; sigue las mismas reglas que el servidor real. */
function demoRequirementsPending(startDate?: string | null) {
  if (!startDate) return false
  const start = new Date(`${startDate}T00:00:00`)
  if (Number.isNaN(start.getTime())) return false
  const months = (Date.now() - start.getTime()) / (1000 * 60 * 60 * 24 * 30.44)
  return months < DEMO_MIN_MEMBERSHIP_MONTHS
}

export class AdvancementRequestDemo {
  private items: AdvancementRequestItem[] = []
  list() { const items = this.items.map(item => ({ ...item })); return { total: items.length, items } }
  create(payload: CreateAdvancementRequestPayload & { memberName?: string }) {
    const reference = payload.lodgeAgreementReference.trim()
    if (reference.length < 3) throw new Error('Indica la referencia del acta o acuerdo de Taller (mínimo 3 caracteres).')
    if (!payload.chamberApprovalDate) throw new Error('Indica la fecha de aprobación en Cámara del Medio.')
    const vote = evaluateChamberVote(payload.presentMasters, payload.votesInFavor, payload.votesAgainst)
    if (!vote.valid || !vote.approved) throw new Error(vote.reason)
    const expected = payload.ceremonyType === 'wage_increase' ? 1 : 2
    if ((payload.currentDegree ?? expected) !== expected) throw new Error(expected === 1 ? 'El Aumento de Salario corresponde a un Aprendiz (grado 1).' : 'La Exaltación corresponde a un Compañero (grado 2): primero debe tener el Aumento de Salario.')
    if (this.items.some(item => item.memberId === payload.memberId && item.ceremonyType === payload.ceremonyType && item.status !== 'rejected' && item.status !== 'completed')) throw new Error('Ya existe una solicitud activa de este tipo para el Hermano.')
    // Reglamento 3.5: hasta tres graduantes por ceremonia (mismo Taller, tipo y fecha propuesta).
    if (payload.proposedDate && this.items.filter(item => item.ceremonyType === payload.ceremonyType && item.proposedDate === payload.proposedDate && item.status !== 'rejected' && item.status !== 'completed').length >= 3)
      throw new Error('Esa ceremonia ya tiene 3 graduantes para la misma fecha (Reglamento 3.5). Proponga otra fecha.')
    const id = `adv-demo-${this.items.length + 1}`
    this.items.unshift({ id, ceremonyType: payload.ceremonyType, memberId: payload.memberId, memberName: payload.memberName ?? 'Hermano', proposedDate: payload.proposedDate, status: 'draft', notes: payload.notes, chamberVote: { presentMasters: payload.presentMasters, votesInFavor: payload.votesInFavor, votesAgainst: payload.votesAgainst }, annexesStatus: 'not_registered', annexes: DEMO_ANNEXES.map(a => ({ ...a, present: false, reference: null })), reviewNote: null, reviewAction: null, requirementsPending: demoRequirementsPending(payload.memberStartDate), createdAtUtc: new Date().toISOString(), agreementReference: reference, venerableConfirmed: false, chamberApprovalDate: payload.chamberApprovalDate, dispensationStatus: 'not_requested' })
    return { id }
  }
  private draft(id: string) {
    const item = this.items.find(x => x.id === id)
    if (!item || item.status !== 'draft') throw new Error('La solicitud no está en borrador.')
    return item
  }
  confirm(id: string) {
    const item = this.draft(id)
    if (item.venerableConfirmed) throw new Error('El Venerable Maestro ya confirmó este acuerdo.')
    item.venerableConfirmed = true
    return { confirmed: true }
  }
  registerAnnexes(id: string, annexes: AdvancementAnnexSubmission[]) {
    const item = this.items.find(x => x.id === id)
    if (!item) throw new Error('La solicitud no existe.')
    if (['authorized', 'completed', 'rejected'].includes(item.status)) throw new Error('Los anexos no se pueden modificar después de autorizar, realizar o rechazar la solicitud.')
    const known = new Set(DEMO_ANNEXES.map(a => a.code))
    if (new Set(annexes.map(a => a.code)).size !== annexes.length || annexes.some(a => !known.has(a.code))) throw new Error('La lista de anexos contiene códigos repetidos, desconocidos o referencias inválidas.')
    item.annexes = DEMO_ANNEXES.map(a => { const given = annexes.find(x => x.code === a.code); return { ...a, present: given?.present ?? false, reference: given?.reference?.trim() || null } })
    item.annexesStatus = 'pending'
    return { annexes: item.annexes }
  }
  private dispensations = new Map<string, AdvancementDispensationView>()
  private editable(id: string) {
    const item = this.items.find(x => x.id === id)
    if (!item) throw new Error('La solicitud no existe.')
    if (!['draft', 'observed'].includes(item.status)) throw new Error('La dispensa solo se declara o corrige mientras la solicitud está en borrador u observada.')
    return item
  }
  getDispensation(id: string): AdvancementDispensationView {
    return { ...(this.dispensations.get(id) ?? { requestId: id, status: 'not_requested' }) }
  }
  declareDispensation(id: string, p: AdvancementDispensationDeclarationPayload) {
    const item = this.editable(id)
    const existing = this.dispensations.get(id)
    if (existing?.status === 'approved') throw new Error('La dispensa ya fue aprobada por Régimen Interior y no puede cambiarse.')
    if (p.instance.trim().length < 3) throw new Error('Indique la instancia que otorgó la dispensa (por ejemplo, Cámara del Medio).')
    if (!p.actaNumber.trim()) throw new Error('Indique el número del acta.')
    if (!p.approvalDate) throw new Error('Indique la fecha de la dispensa.')
    if (p.types.length === 0) throw new Error('Indique qué tipo de requisito se dispensa.')
    if (p.requirementAndReduction.trim().length < 5) throw new Error('Indique el requisito dispensado y la reducción autorizada.')
    this.dispensations.set(id, { requestId: id, status: 'council_approved', plainText: true, instance: p.instance.trim(), actaNumber: p.actaNumber.trim(), approvalDate: p.approvalDate, types: p.types, text: p.requirementAndReduction.trim() })
    item.dispensationStatus = 'council_approved'
    return { status: 'council_approved' }
  }
  withdrawDispensation(id: string) {
    const item = this.editable(id)
    const existing = this.dispensations.get(id)
    if (!existing) throw new Error('La solicitud no tiene una dispensa declarada.')
    if (existing.status === 'approved') throw new Error('Esta dispensa no puede retirarse.')
    this.dispensations.delete(id); item.dispensationStatus = 'not_requested'
    return { removed: true }
  }
  resolveDispensation(id: string, p: { approved: boolean; resolutionReference: string; resolutionNotes?: string | null }) {
    const item = this.items.find(x => x.id === id)
    const existing = this.dispensations.get(id)
    if (!item || !existing || existing.status !== 'council_approved') throw new Error('La resolución es inmutable o no hay dispensa pendiente.')
    if (!p.resolutionReference.trim()) throw new Error('La resolución requiere una referencia formal.')
    const status = p.approved ? 'approved' : 'rejected'
    this.dispensations.set(id, { ...existing, status, resolutionReference: p.resolutionReference.trim(), resolutionNotes: p.resolutionNotes ?? null })
    item.dispensationStatus = status
    return { status }
  }
  recordReview(id: string, decision: string, notes: string) {
    const item = this.items.find(x => x.id === id)
    if (!item) return
    item.status = decision === 'reject' ? 'rejected' : 'observed'
    item.reviewNote = notes; item.reviewAction = decision
  }
  submit(id: string) {
    const found = this.items.find(x => x.id === id)
    const item = found?.status === 'observed' ? found : this.draft(id)
    if (!item.venerableConfirmed) throw new Error('Falta la confirmación del Venerable Maestro del acuerdo del Taller.')
    if (item.requirementsPending && (item.dispensationStatus ?? 'not_requested') === 'not_requested' || (item.requirementsPending && item.dispensationStatus === 'rejected'))
      throw new Error('Faltan requisitos del Taller (asistencias, instrucciones o planchas). La solicitud queda en borrador, salvo que exista una dispensa del artículo 3.4 tramitada. (Simulación de la demo)')
    item.status = 'under_review'; item.reviewNote = null; item.reviewAction = null
    return { status: 'under_review' }
  }
}
export const sharedAdvancementDemo = new AdvancementRequestDemo()
