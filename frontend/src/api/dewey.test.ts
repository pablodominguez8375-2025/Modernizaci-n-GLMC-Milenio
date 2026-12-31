import { describe, expect, it } from 'vitest'
import { DEWEY_CLASSES, DEWEY_INVALID, deweyClassOf, deweyLabel, validateDewey } from './dewey'
import { PhysicalLibraryDemo } from './physicalLibraryDemo'

describe('Clasificación Dewey', () => {
  it('tiene las diez clases de 000 a 900', () => {
    expect(DEWEY_CLASSES.map(c => c.code)).toEqual(['000', '100', '200', '300', '400', '500', '600', '700', '800', '900'])
  })
  it('valida igual que el servidor y es opcional', () => {
    for (const ok of ['297', '297.4', ' 297,4 ', '005.133', '', null, undefined]) expect(validateDewey(ok)).toBeNull()
    for (const bad of ['29', '2974', '297.', 'abc', '297.4.1']) expect(validateDewey(bad)).toBe(DEWEY_INVALID)
  })
  it('deduce la clase del primer dígito y arma el texto del listado', () => {
    expect(deweyClassOf('297.4')).toBe('200')
    expect(deweyClassOf('005.133')).toBe('000')
    expect(deweyClassOf('xx')).toBeNull()
    expect(deweyLabel('366.1')).toBe('Dewey 366.1 · Ciencias sociales')
    expect(deweyLabel(null)).toBe('')
  })
})

describe('Biblioteca física con Dewey (demo)', () => {
  it('filtra el catálogo por clase y rechaza un número inválido', () => {
    const demo = new PhysicalLibraryDemo()
    const all = demo.list({}, true).total
    const social = demo.list({ deweyClass: '300' }, true)
    expect(social.total).toBeGreaterThan(0)
    expect(social.total).toBeLessThan(all)
    expect(social.items.every(b => (b.deweyNumber ?? '').startsWith('3'))).toBe(true)
    expect(() => demo.createBook({ title: 'Libro nuevo', author: 'Autor', minimumDegree: 1, deweyNumber: 'xyz', placeId: 'lugar-valparaiso', condition: 'good', origin: 'purchase', quantity: 1 })).toThrow('Dewey')
  })
})

describe('Biblioteca Virtual con Dewey (demo)', () => {
  it('filtra los libros por clase y no mezcla otras categorías', async () => {
    const { DocumentApiClient } = await import('./documentApi')
    const api = new DocumentApiClient({ baseUrl: '', useMocks: true })
    const all = await api.searchLibrary({})
    const social = await api.searchLibrary({ deweyClass: '300' })
    expect(social.total).toBeGreaterThan(0)
    expect(social.total).toBeLessThan(all.total)
    expect(social.items.every(i => (i.deweyNumber ?? '').startsWith('3'))).toBe(true)
    expect((await api.searchLibrary({ deweyClass: '100' })).items.every(i => (i.deweyNumber ?? '').startsWith('1'))).toBe(true)
  })
})
