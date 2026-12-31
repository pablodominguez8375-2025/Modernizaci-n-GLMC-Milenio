/** Categorías base definidas por el Sponsor (30-12-2026). Mismos nombres, orden y criterio que LodgeInstructionCategories en el servidor. */
export const BASE_INSTRUCTION_CATEGORIES: Record<string, string> = {
  'Simbolismo y Esoterismo': 'Interpretación de las alegorías, herramientas de construcción, números, geometría sagrada y elementos arquitectónicos del templo.',
  'Ritualística y Liturgia': 'Aprendizaje de las ceremonias de apertura y clausura, signos, toques, palabras, marchas y el protocolo de cada tenida.',
  'Filosofía y Moral': 'Reflexión ética, libre pensamiento, búsqueda de la verdad, virtudes cardinales y aplicación de los principios masónicos en la vida diaria.',
  'Historia Masónica': 'Orígenes operativos de los gremios de constructores medievales, evolución hacia la masonería especulativa, hitos institucionales y biografías de figuras relevantes.',
  'Legislación y Administración (Jurisprudencia)': 'Estudio de los Antiguos Límites (Landmarks), la Constitución, los reglamentos generales, la justicia masónica y los deberes de cada cargo u oficialidad dentro de la logia.',
}

const key = (value: string) => value.toLowerCase().normalize('NFC').replace(/[^ñ]/g, c => c.normalize('NFD').replace(/[\u0300-\u036f]/g, ''))
export const isBaseInstructionCategory = (value: string) => Object.keys(BASE_INSTRUCTION_CATEGORIES).some(x => key(x) === key(value))
/** Las cinco base y después, en orden alfabético, las creadas por el Taller; sin repetir por tildes o mayúsculas. */
export function instructionCategories(used: Array<string | null>): string[] {
  const byKey = new Map<string, string>()
  const created = used.filter((x): x is string => Boolean(x)).sort((a, b) => a.localeCompare(b, 'es'))
  for (const name of [...Object.keys(BASE_INSTRUCTION_CATEGORIES), ...created]) if (!byKey.has(key(name))) byKey.set(key(name), name)
  return [...byKey.values()]
}
/** Nombre limpio, o el ya existente si solo difiere en mayúsculas, tildes o espacios. */
export function resolveInstructionCategory(value: string, existing: string[]): string | null {
  const name = value.trim().replace(/\s+/g, ' ')
  if (name.length > 80 || !/\p{L}/u.test(name)) return null
  return existing.find(x => key(x) === key(name)) ?? name[0].toUpperCase() + name.slice(1)
}
/** Demo de «Corregir una categoría»: mismas reglas y mensajes que el servidor. */
export function renameInstructionCategory(rows: Array<{ category: string | null }>, name: string, newName: string): { category: string; updated: number } {
  if (isBaseInstructionCategory(name)) throw new Error('Las categorías base de nuestra Orden no se modifican.')
  const affected = rows.filter(x => x.category === name)
  if (affected.length === 0) throw new Error('La categoría indicada no existe en el Taller.')
  const category = resolveInstructionCategory(newName, instructionCategories(rows.map(x => x.category).filter(x => x !== name)))
  if (!category) throw new Error('El nombre nuevo es obligatorio y no puede exceder 80 caracteres.')
  if (category === name) throw new Error('El nombre nuevo es igual al actual.')
  for (const row of affected) row.category = category
  return { category, updated: affected.length }
}
