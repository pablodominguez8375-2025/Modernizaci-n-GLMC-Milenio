import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import LibraryManagement, { type LibraryCategory } from './LibraryManagement'
import LibraryPage from './LibraryPage'
import { DocumentApiClient } from './api/documentApi'
import { getDemoProfile } from './demoProfiles'

const categories: LibraryCategory[] = [
  { value: 'work_paper', label: 'Planchas de Trabajo', base: true, active: true },
  { value: 'magazine', label: 'Revistas', base: true, active: true },
  { value: 'bulletin', label: 'Boletines', base: true, active: true },
]
const props = { categories, categoryActions: { create: async () => {}, patch: async () => {}, reorder: async () => {} }, counts: {}, submissions: [], onSubmission: () => {}, onPublish: () => {}, collectionId: 'c', notify: () => {} }

describe('perfiles institucionales Bibliotecario y Comunicaciones (#635)', () => {
  it('declara ambos perfiles en la demo con capacidades separadas y sin Gestión Documental', () => {
    const librarian = getDemoProfile('librarian')
    expect(librarian.displayName).toBe('Bibliotecario · Demostración')
    expect(librarian.accessScope).toBe('order')
    expect(librarian.capabilities.canManageLibrary).toBe(true)
    expect(librarian.capabilities.canManageCommunications).toBe(false)
    expect(librarian.capabilities.canManageDocuments).toBe(false)
    expect(librarian.capabilities.canManageGrandArchive).toBe(false)

    const communications = getDemoProfile('communications')
    expect(communications.displayName).toBe('Comunicaciones · Demostración')
    expect(communications.accessScope).toBe('order')
    expect(communications.capabilities.canManageCommunications).toBe(true)
    expect(communications.capabilities.canManageLibrary).toBe(false)
    expect(communications.capabilities.canManageDocuments).toBe(false)
    expect(communications.capabilities.canConfigureSystem).not.toBe(true)

    expect(getDemoProfile('brother').capabilities.canManageLibrary).not.toBe(true)
    expect(getDemoProfile('grandArchivist').capabilities.canManageCommunications).not.toBe(true)
  })

  it('Comunicaciones sólo sube revista o boletín, sin categorías ni planchas por revisar', () => {
    const html = renderToStaticMarkup(<LibraryManagement {...props} mode="communications" />)
    expect(html).toContain('Subir revista o boletín')
    expect(html).toContain('Mis borradores')
    expect(html).not.toContain('Administrar categorías')
    expect(html).not.toContain('Por revisar y borradores')
  })

  it('el Bibliotecario conserva la administración completa de la Biblioteca', () => {
    const html = renderToStaticMarkup(<LibraryManagement {...props} mode="librarian" />)
    expect(html).toContain('Subir a la biblioteca')
    expect(html).toContain('Por revisar y borradores')
    expect(html).toContain('Administrar categorías')
  })

  it('la revista y los boletines salen de la Biblioteca Virtual y van al menú Comunicaciones con sus herramientas', () => {
    const documentApi = new DocumentApiClient({ useMocks: true })
    const reader = renderToStaticMarkup(<LibraryPage documentApi={documentApi} />)
    expect(reader).toContain('Planchas de Trabajo')
    expect(reader).not.toContain('Boletines')
    expect(reader).not.toContain('Horizonte Masónico')
    expect(reader).not.toContain('Subir a la biblioteca')
    const librarian = renderToStaticMarkup(<LibraryPage documentApi={documentApi} editorRole="librarian" />)
    expect(librarian).toContain('Colaboradores de Biblioteca')
    expect(librarian).not.toContain('Colaboradores de Comunicaciones')
    expect(librarian).toContain('Subir a la Biblioteca')
    expect(librarian).toContain('Subir un libro o documento')
    expect(librarian).not.toContain('Subir revista')
    const communicationsInLibrary = renderToStaticMarkup(<LibraryPage documentApi={documentApi} editorRole="communications" />)
    expect(communicationsInLibrary).not.toMatch(/Subir|Colaboradores/)

    const magazineReader = renderToStaticMarkup(<LibraryPage documentApi={documentApi} editorial="magazine" />)
    expect(magazineReader).toContain('Revista Corporativa')
    expect(magazineReader).toContain('3 publicaciones')
    expect(magazineReader).toContain('Horizonte Masónico · N° 3')
    expect(magazineReader).not.toContain('Boletín de la Orden')
    expect(magazineReader).not.toMatch(/Planchas de Trabajo|Subir revista/)
    const bulletins = renderToStaticMarkup(<LibraryPage documentApi={documentApi} editorRole="communications" editorial="bulletin" />)
    expect(bulletins).toContain('2 publicaciones')
    expect(bulletins).toContain('Boletín de la Orden · Septiembre 2026')
    expect(bulletins).toContain('Subir boletín')
    // El Bibliotecario no gestiona Comunicaciones: ve los boletines como un lector más.
    const librarianInBulletins = renderToStaticMarkup(<LibraryPage documentApi={documentApi} editorRole="librarian" editorial="bulletin" />)
    expect(librarianInBulletins).toContain('2 publicaciones')
    expect(librarianInBulletins).not.toMatch(/Subir|Elegir portada|Mis borradores|Reemplazar/)
    expect(bulletins).not.toContain('Horizonte Masónico · N° 3')
  })

  it('revista y boletín no ofrecen grado mínimo: son para todos los grados', () => {
    const editorial = readFileSync(new URL('./LibraryMagazineEditorial.tsx', import.meta.url), 'utf-8')
    expect(editorial).not.toContain('Grado mínimo')
    expect(editorial).toContain('minimumDegreeRequired: null')
    const management = readFileSync(new URL('./LibraryManagement.tsx', import.meta.url), 'utf-8')
    expect(management).toContain("editorialCategories.includes(type) ? null : g('degree')")
  })
})
