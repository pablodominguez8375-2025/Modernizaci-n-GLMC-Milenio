/** Categorías de la Biblioteca Virtual con subcategorías de un solo nivel (Categoría → Subcategoría). */
export interface TreeCategory { value: string; label: string; parent?: string | null; active: boolean; future?: boolean }

/** Categorías de primer nivel, en el orden recibido. */
export function topLevel<T extends TreeCategory>(categories: T[]): T[] {
  return categories.filter(c => !c.parent)
}

/** Subcategorías de una categoría, en el orden recibido. */
export function childrenOf<T extends TreeCategory>(categories: T[], code: string): T[] {
  return categories.filter(c => c.parent === code)
}

/** Código de la categoría de primer nivel a la que pertenece `code` (o él mismo si ya es de primer nivel). */
export function topLevelOf<T extends TreeCategory>(categories: T[], code: string): string {
  return categories.find(c => c.value === code)?.parent ?? code
}

/** Cada categoría seguida de sus subcategorías; una subcategoría cuyo padre no existe se muestra al final. */
export function flattenTree<T extends TreeCategory>(categories: T[]): T[] {
  const tops = topLevel(categories)
  const known = new Set(tops.map(c => c.value))
  const orphans = categories.filter(c => c.parent && !known.has(c.parent))
  return [...tops.flatMap(c => [c, ...childrenOf(categories, c.value)]), ...orphans]
}

/** Etiqueta con la ruta: «Manuales de la plataforma › Hermano». */
export function categoryPath<T extends TreeCategory>(categories: T[], code: string): string {
  const category = categories.find(c => c.value === code)
  if (!category) return code
  const parent = category.parent ? categories.find(c => c.value === category.parent) : undefined
  return parent ? `${parent.label} › ${category.label}` : category.label
}

/** Publicaciones de una categoría más las de sus subcategorías. */
export function countWithChildren<T extends TreeCategory>(categories: T[], counts: Record<string, number>, code: string): number {
  return (counts[code] ?? 0) + childrenOf(categories, code).reduce((sum, c) => sum + (counts[c.value] ?? 0), 0)
}

/** Nuevo orden de los códigos al mover una categoría dentro de sus hermanas (mismo padre). Devuelve null si no se puede mover. */
export function moveWithinSiblings<T extends TreeCategory>(categories: T[], code: string, direction: -1 | 1): string[] | null {
  const flat = flattenTree(categories)
  const current = flat.find(c => c.value === code)
  if (!current) return null
  const siblings = flat.filter(c => (c.parent ?? null) === (current.parent ?? null))
  const index = siblings.findIndex(c => c.value === code)
  const target = index + direction
  if (target < 0 || target >= siblings.length) return null
  const reordered = [...siblings]
  ;[reordered[index], reordered[target]] = [reordered[target], reordered[index]]
  const topOrder = (current.parent ? topLevel(flat) : reordered)
  const childOrder = (parent: string) => (current.parent === parent ? reordered : childrenOf(flat, parent))
  return topOrder.flatMap(c => [c.value, ...childOrder(c.value).map(x => x.value)])
}
