export type CollaboratorArea = 'library' | 'communications' | 'documentmanager'
export type CollaboratorAction = 'view' | 'create' | 'write' | 'edit' | 'delete'
export interface AreaCollaborator { assignmentId: string; subject: string; area: CollaboratorArea; category: string; actions: CollaboratorAction[]; effectiveFrom: string; effectiveTo: string | null; isActive: boolean }
export interface AreaCollaborators { version: number; items: AreaCollaborator[] }
export interface AreaCollaboratorCandidates { available: boolean; items: Array<{ subject: string; name: string }> }
export interface AddAreaCollaborator { subject: string; category: string; actions: CollaboratorAction[]; effectiveFrom: string; effectiveTo: string | null; expectedVersion: number }

export const collaboratorCategories: Record<CollaboratorArea, Array<{ value: string; label: string }>> = {
  library: [
    { value: 'book', label: 'Libros' },
    { value: 'work_paper', label: 'Planchas de Trabajo' }, { value: 'official_document', label: 'Documentos oficiales' }, { value: 'video', label: 'Videos' },
  ],
  // Lo que publica Comunicaciones lo delega solo Comunicaciones.
  communications: [
    { value: 'order_news', label: 'Novedades' }, { value: 'magazine', label: 'Revista Corporativa' }, { value: 'bulletin', label: 'Boletines' },
  ],
  documentmanager: [
    { value: 'official_document', label: 'Documentos oficiales' }, { value: 'book', label: 'Libros' }, { value: 'work_paper', label: 'Planchas de Trabajo' },
    { value: 'magazine', label: 'Revistas' }, { value: 'bulletin', label: 'Boletines' }, { value: 'video', label: 'Videos' },
  ],
}
export const collaboratorActionLabels: Record<CollaboratorAction, string> = { view: 'Ver', create: 'Crear borradores', write: 'Subir archivos y fotos', edit: 'Editar', delete: 'Retirar' }
/** Subir archivos solo se delega en las categorías de Comunicaciones (regla del servidor). Publicar no se delega. */
export const canDelegateUpload = (area: CollaboratorArea, _category: string) => area === 'communications'

/** Demostración: colaboradores vigentes, para que las Novedades reconozcan a quien Comunicaciones nombró. */
export const demoCollaborations: { items: AreaCollaborator[] } = { items: [] }

/** Demostración con datos ficticios: imita las reglas del servidor sin tocar ninguna cuenta real. */
export class AreaCollaboratorsDemo {
  private version = 7
  private items: AreaCollaborator[] = []
  candidates(): AreaCollaboratorCandidates {
    return { available: true, items: [
      { subject: 'demo:brother', name: 'Hermano ficticio · Demostración' },
      { subject: 'demo:lodgeSecretary', name: 'Secretario de Taller · Demostración' },
    ] }
  }
  list(area: CollaboratorArea): AreaCollaborators { return { version: this.version, items: structuredClone(this.items.filter(i => i.area === area && i.isActive)) } }
  private validate(area: CollaboratorArea, request: AddAreaCollaborator, exceptId?: string): string {
    const subject = request.subject.trim()
    if (!subject || !request.actions.includes('view') || (request.effectiveTo && request.effectiveTo < request.effectiveFrom) ||
        !collaboratorCategories[area].some(c => c.value === request.category)) throw new Error('Revise el usuario, las acciones y las fechas.')
    if (request.actions.includes('write') && !canDelegateUpload(area, request.category)) throw new Error('Subir archivos solo se delega en las categorías de Comunicaciones.')
    if (request.expectedVersion !== this.version) throw new Error('La lista cambió mientras la editaba. Se recargó; revise y repita.')
    const end = request.effectiveTo ?? '9999-12-31'
    if (this.items.some(i => i.isActive && i.assignmentId !== exceptId && i.area === area &&
        i.subject === subject && i.category === request.category && i.effectiveFrom <= end &&
        (i.effectiveTo ?? '9999-12-31') >= request.effectiveFrom)) throw new Error('Ese usuario ya tiene acceso vigente a esta categoría en ese período.')
    return subject
  }
  add(area: CollaboratorArea, request: AddAreaCollaborator): AreaCollaborators {
    const subject = this.validate(area, request)
    this.items.push({ assignmentId: `demo-collab-${Date.now()}`, subject, area, category: request.category, actions: request.actions, effectiveFrom: request.effectiveFrom, effectiveTo: request.effectiveTo, isActive: true })
    this.version += 1; demoCollaborations.items = this.items
    return this.list(area)
  }
  update(area: CollaboratorArea, assignmentId: string, request: AddAreaCollaborator): AreaCollaborators {
    const found = this.items.find(i => i.assignmentId === assignmentId && i.area === area && i.isActive)
    if (!found) throw new Error('El acceso indicado no existe en esta área.')
    const subject = this.validate(area, request, assignmentId)
    Object.assign(found, { subject, category: request.category, actions: [...request.actions], effectiveFrom: request.effectiveFrom, effectiveTo: request.effectiveTo })
    this.version += 1; demoCollaborations.items = this.items
    return this.list(area)
  }
  revoke(area: CollaboratorArea, assignmentId: string, expectedVersion: number): AreaCollaborators {
    if (expectedVersion !== this.version) throw new Error('La lista cambió mientras la editaba. Se recargó; revise y repita.')
    const found = this.items.find(i => i.assignmentId === assignmentId && i.area === area && i.isActive)
    if (!found) throw new Error('El acceso indicado no existe en esta área.')
    found.isActive = false; this.version += 1; demoCollaborations.items = this.items
    return this.list(area)
  }
}
