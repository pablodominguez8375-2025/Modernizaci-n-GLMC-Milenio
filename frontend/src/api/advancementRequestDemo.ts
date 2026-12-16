import type { AdvancementRequestItem, CreateAdvancementRequestPayload } from './pmgmApi'

/** Demo de las solicitudes de Aumento de Salario y Exaltación; sigue las mismas reglas que el servidor real. */
export class AdvancementRequestDemo {
  private items: AdvancementRequestItem[] = []
  list() { const items = this.items.map(item => ({ ...item })); return { total: items.length, items } }
  create(payload: CreateAdvancementRequestPayload & { memberName?: string }) {
    const reference = payload.lodgeAgreementReference.trim()
    if (reference.length < 3) throw new Error('Indica la referencia del acta o acuerdo de Taller (mínimo 3 caracteres).')
    if (!payload.chamberApprovalDate) throw new Error('Indica la fecha de aprobación en Cámara del Medio.')
    const dispensed = Boolean(payload.dispensationRequirement?.trim() || payload.dispensationReduction?.trim())
    if (dispensed && !(payload.dispensationRequirement?.trim() && payload.dispensationReduction?.trim())) throw new Error('La dispensa del artículo 3.4 requiere indicar el requisito y la reducción autorizada.')
    const expected = payload.ceremonyType === 'wage_increase' ? 1 : 2
    if ((payload.currentDegree ?? expected) !== expected) throw new Error(expected === 1 ? 'El Aumento de Salario corresponde a un Aprendiz (grado 1).' : 'La Exaltación corresponde a un Compañero (grado 2): primero debe tener el Aumento de Salario.')
    if (this.items.some(item => item.memberId === payload.memberId && item.ceremonyType === payload.ceremonyType && item.status !== 'rejected' && item.status !== 'completed')) throw new Error('Ya existe una solicitud activa de este tipo para el Hermano.')
    const id = `adv-demo-${this.items.length + 1}`
    this.items.unshift({ id, ceremonyType: payload.ceremonyType, memberId: payload.memberId, memberName: payload.memberName ?? 'Hermano', proposedDate: payload.proposedDate, status: 'draft', notes: payload.notes, createdAtUtc: new Date().toISOString(), agreementReference: reference, venerableConfirmed: false, chamberApprovalDate: payload.chamberApprovalDate, dispensation: dispensed ? `Dispensa art. 3.4 · requisito: ${payload.dispensationRequirement!.trim()} · reducción: ${payload.dispensationReduction!.trim()}` : null })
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
  submit(id: string) {
    const item = this.draft(id)
    if (!item.venerableConfirmed) throw new Error('Falta la confirmación del Venerable Maestro del acuerdo del Taller.')
    item.status = 'under_review'
    return { status: 'under_review' }
  }
}
export const sharedAdvancementDemo = new AdvancementRequestDemo()
