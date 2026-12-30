import { describe, expect, it } from 'vitest'
import { categoryPath, childrenOf, countWithChildren, flattenTree, moveWithinSiblings, topLevel, topLevelOf, type TreeCategory } from './libraryCategoryTree'

const c = (value: string, label: string, parent: string | null = null): TreeCategory => ({ value, label, parent, active: true })
const list = [c('book', 'Libros'), c('manuales', 'Manuales de la plataforma'), c('m_hermano', 'Hermano', 'manuales'), c('m_venerable', 'Venerable', 'manuales'), c('bulletin', 'Boletines')]

describe('árbol de categorías de la Biblioteca', () => {
  it('separa primer nivel y subcategorías', () => {
    expect(topLevel(list).map(x => x.value)).toEqual(['book', 'manuales', 'bulletin'])
    expect(childrenOf(list, 'manuales').map(x => x.value)).toEqual(['m_hermano', 'm_venerable'])
    expect(topLevelOf(list, 'm_venerable')).toBe('manuales')
    expect(topLevelOf(list, 'book')).toBe('book')
  })
  it('ordena cada categoría seguida de sus subcategorías', () => {
    expect(flattenTree([list[2], ...list.filter((_, i) => i !== 2)]).map(x => x.value)).toEqual(['book', 'manuales', 'm_hermano', 'm_venerable', 'bulletin'])
  })
  it('muestra la ruta y suma las subcategorías', () => {
    expect(categoryPath(list, 'm_hermano')).toBe('Manuales de la plataforma › Hermano')
    expect(categoryPath(list, 'book')).toBe('Libros')
    expect(countWithChildren(list, { manuales: 1, m_hermano: 2, m_venerable: 3 }, 'manuales')).toBe(6)
  })
  it('mueve solo entre hermanas', () => {
    expect(moveWithinSiblings(list, 'm_venerable', -1)).toEqual(['book', 'manuales', 'm_venerable', 'm_hermano', 'bulletin'])
    expect(moveWithinSiblings(list, 'm_hermano', -1)).toBeNull()
    expect(moveWithinSiblings(list, 'manuales', 1)).toEqual(['book', 'bulletin', 'manuales', 'm_hermano', 'm_venerable'])
    expect(moveWithinSiblings(list, 'bulletin', 1)).toBeNull()
  })
})
