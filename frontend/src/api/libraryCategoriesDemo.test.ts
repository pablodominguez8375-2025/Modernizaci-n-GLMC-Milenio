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
