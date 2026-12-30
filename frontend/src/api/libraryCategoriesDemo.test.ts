import { describe, expect, it } from 'vitest'
import { DocumentApiClient } from './documentApi'

describe('subcategorías de la Biblioteca (demo = sistema)', () => {
  it('crea una subcategoría de un nivel y aplica las reglas del servidor', async () => {
    const api = new DocumentApiClient({ useMocks: true })
    const parent = await api.createLibraryCategory('Manuales de la plataforma')
    const child = await api.createLibraryCategory('Hermano', parent.value)
    expect(child.parent).toBe(parent.value)
    await expect(api.createLibraryCategory('Hermano', parent.value)).rejects.toThrow('subcategoría con ese nombre')
    await expect(api.createLibraryCategory('Otra', child.value)).rejects.toThrow('solo se permite un nivel')
    await expect(api.createLibraryCategory('Otra', 'no_existe')).rejects.toThrow('no existe')
    await expect(api.updateLibraryCategory(parent.value, { active: false })).rejects.toThrow('subcategorías activas')
    await api.updateLibraryCategory(child.value, { active: false })
    await api.updateLibraryCategory(parent.value, { active: false })
    await expect(api.updateLibraryCategory(child.value, { active: true })).rejects.toThrow('Active primero')
    const list = await api.listLibraryCategories()
    expect(list.items.find(c => c.value === child.value)?.parent).toBe(parent.value)
  })
})

describe('audiencia por cargo en la demostración', () => {
  it('oculta la categoría a quien no tiene el cargo y la muestra al Bibliotecario y al Venerable', async () => {
    const api = new DocumentApiClient({ useMocks: true })
    const parent = await api.createLibraryCategory('Manuales de la plataforma')
    const treasury = await api.createLibraryCategory('Tesorería del Taller', parent.value, ['lodge_treasury'])
    const grand = await api.createLibraryCategory('Gran Tesorería', parent.value, ['grand_treasury'])
    await expect(api.createLibraryCategory('Mal cargo', parent.value, ['no_existe'])).rejects.toThrow('no es válido')
    const codes = async () => (await api.listLibraryCategories()).items.map(c => c.value)

    api.setMockLibraryViewer([], false)
    expect(await codes()).toContain(parent.value)
    expect(await codes()).not.toContain(treasury.value)
    api.setMockLibraryViewer(['lodge_treasury'], false)
    expect(await codes()).toContain(treasury.value)
    expect(await codes()).not.toContain(grand.value)
    api.setMockLibraryViewer(['lodge_venerable'], false)
    expect(await codes()).toContain(treasury.value)
    expect(await codes()).not.toContain(grand.value)
    api.setMockLibraryViewer(['librarian'], true)
    expect(await codes()).toEqual(expect.arrayContaining([treasury.value, grand.value]))
    expect((await api.listLibraryCategories()).items.find(c => c.value === treasury.value)?.audience).toEqual(['lodge_treasury'])

    await api.updateLibraryCategory(treasury.value, { audience: [] })
    api.setMockLibraryViewer([], false)
    expect(await codes()).toContain(treasury.value)
  })
})
