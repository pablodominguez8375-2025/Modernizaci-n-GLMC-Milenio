import type { TreeCategory } from './libraryCategoryTree'

/** Audiencia por cargo de las categorías de la Biblioteca (p. ej. los manuales de la plataforma, uno por cargo). Igual que el servidor. */
export interface AudienceRole { value: string; label: string; level: 'lodge' | 'order' }
export const AUDIENCE_ROLES: AudienceRole[] = [
  { value: 'lodge_venerable', label: 'Venerable Maestro del Taller', level: 'lodge' },
  { value: 'lodge_secretariat', label: 'Secretaría del Taller', level: 'lodge' },
  { value: 'lodge_treasury', label: 'Tesorería del Taller', level: 'lodge' },
  { value: 'lodge_hospitalaria', label: 'Hospitalaria del Taller', level: 'lodge' },
  { value: 'lodge_orator', label: 'Orador del Taller', level: 'lodge' },
  { value: 'lodge_master_of_ceremonies', label: 'Maestro de Ceremonias del Taller', level: 'lodge' },
  { value: 'lodge_first_warden', label: 'Primer Vigilante del Taller', level: 'lodge' },
  { value: 'lodge_second_warden', label: 'Segundo Vigilante del Taller', level: 'lodge' },
  { value: 'lodge_past_master', label: 'Inmediato Ex-Venerable Maestro', level: 'lodge' },
  { value: 'grand_master', label: 'Gran Maestría', level: 'order' },
  { value: 'grand_secretariat', label: 'Gran Secretaría', level: 'order' },
  { value: 'internal_affairs', label: 'Régimen Interior', level: 'order' },
  { value: 'grand_treasury', label: 'Gran Tesorería', level: 'order' },
  { value: 'grand_hospitalaria', label: 'Gran Hospitalaria', level: 'order' },
  { value: 'grand_orator', label: 'Gran Orador', level: 'order' },
  { value: 'grand_first_warden', label: 'Gran Primer Vigilante', level: 'order' },
  { value: 'grand_second_warden', label: 'Gran Segundo Vigilante', level: 'order' },
  { value: 'immediate_past_grand_master', label: 'Inmediato Ex Gran Maestro', level: 'order' },
  { value: 'instruction_department_head', label: 'Jefatura de Docencia', level: 'order' },
  { value: 'grand_archivist', label: 'Gran Archivero', level: 'order' },
  { value: 'librarian', label: 'Bibliotecario', level: 'order' },
  { value: 'communications', label: 'Comunicaciones', level: 'order' },
  { value: 'museum_admin', label: 'Administración de Museo', level: 'order' },
]
export const audienceRoleLabel = (value: string) => AUDIENCE_ROLES.find(r => r.value === value)?.label ?? value
const lodgeRoles = new Set(AUDIENCE_ROLES.filter(r => r.level === 'lodge').map(r => r.value))

export interface AudienceCategory extends TreeCategory { audience?: string[] | null }

/** Audiencia efectiva: la propia o, si no tiene, la de su categoría padre. */
export function effectiveAudience(category: AudienceCategory, all: AudienceCategory[]): string[] {
  const own = category.audience ?? []
  if (own.length > 0 || !category.parent) return own
  return all.find(c => c.value === category.parent)?.audience ?? []
}

/** Misma regla del servidor: sin cargos la ven todos; con cargos, quien los tiene, el Bibliotecario y el Venerable (cargos del Taller). */
export function canSeeAudience(audience: string[], roles: string[], isLibrarian: boolean): boolean {
  if (audience.length === 0 || isLibrarian) return true
  if (audience.some(r => roles.includes(r))) return true
  return roles.includes('lodge_venerable') && audience.some(r => lodgeRoles.has(r))
}

/** Resumen para la administración: «Todos los Hermanos» o «Solo: Tesorería del Taller, …». */
export function audienceSummary(audience: string[] | null | undefined): string {
  return audience && audience.length > 0 ? `Solo: ${audience.map(audienceRoleLabel).join(', ')}` : 'Todos los Hermanos con acceso'
}

/** Cargos que representa cada perfil de la demostración (para aplicar la misma regla que el servidor). */
export const DEMO_PROFILE_ROLES: Record<string, string[]> = {
  brother: [], lodge: ['lodge_venerable'], lodgeTreasurer: ['lodge_treasury'], lodgeSecretary: ['lodge_secretariat'],
  lodgeHospitalaria: ['lodge_hospitalaria'], lodgeOrator: ['lodge_orator'], lodgeMasterOfCeremonies: ['lodge_master_of_ceremonies'],
  lodgeFirstWarden: ['lodge_first_warden'], lodgeSecondWarden: ['lodge_second_warden'], lodgePastMaster: ['lodge_past_master'],
  grandFirstWarden: ['grand_first_warden'], grandOrator: ['grand_orator'], grandSecondWarden: ['grand_second_warden'],
  immediatePastGrandMaster: ['immediate_past_grand_master'], instructionDepartmentHead: ['instruction_department_head'],
  regimen: ['internal_affairs'], treasury: ['grand_treasury'], hospitalaria: ['grand_hospitalaria'], secretariat: ['grand_secretariat'],
  grandMaster: ['grand_master'], systemAdmin: [], supportUser: [], grandArchivist: ['grand_archivist'], librarian: ['librarian'],
  communications: ['communications'], museum: ['museum_admin'], regionalDelegate: [], grandLodge: [],
}
