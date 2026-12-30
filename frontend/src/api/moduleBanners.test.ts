import { beforeEach, describe, expect, it } from 'vitest'
import { BANNER_IMAGE_MAX_BYTES, BANNER_PARAGRAPH_MAX, COVER_IMAGE_MAX_BYTES, ModuleBannersClient, resetDemoBanners, validateImage, validateParagraph, type BannerModule } from './moduleBanners'

const png = (size = 1000) => new File([new Uint8Array(size)], 'fondo.png', { type: 'image/png' })
const noNetwork = () => { throw new Error('La demo no debe llamar a la red.') }
const demo = (editors: BannerModule[]) => new ModuleBannersClient(noNetwork as never, true, module => editors.includes(module))

describe('reglas de imagen', () => {
  it('acepta PNG y JPG con descripción', () => {
    expect(validateImage({ type: 'image/png', size: 10 }, 'Fachada del templo', BANNER_IMAGE_MAX_BYTES)).toBeNull()
    expect(validateImage({ type: 'image/jpeg', size: 10 }, 'Fachada del templo', BANNER_IMAGE_MAX_BYTES)).toBeNull()
  })
  it('rechaza otros tipos, archivos vacíos y excesos de tamaño', () => {
    expect(validateImage({ type: 'image/svg+xml', size: 10 }, 'Fachada del templo', BANNER_IMAGE_MAX_BYTES)).toMatch(/PNG o JPG/)
    expect(validateImage({ type: 'image/gif', size: 10 }, 'Fachada del templo', BANNER_IMAGE_MAX_BYTES)).toMatch(/PNG o JPG/)
    expect(validateImage({ type: 'image/png', size: 0 }, 'Fachada del templo', BANNER_IMAGE_MAX_BYTES)).toMatch(/vacío/)
    expect(validateImage({ type: 'image/png', size: BANNER_IMAGE_MAX_BYTES + 1 }, 'Fachada del templo', BANNER_IMAGE_MAX_BYTES)).toMatch(/excede 5 MB/)
  })
  it('la portada de libro admite 1 MB y exige descripción', () => {
    expect(validateImage({ type: 'image/png', size: COVER_IMAGE_MAX_BYTES + 1 }, 'Tapa azul', COVER_IMAGE_MAX_BYTES)).toMatch(/excede 1 MB/)
    expect(validateImage({ type: 'image/png', size: 10 }, '', COVER_IMAGE_MAX_BYTES)).toMatch(/Describa la imagen/)
  })
  it('el párrafo admite hasta su máximo', () => {
    expect(validateParagraph('a'.repeat(BANNER_PARAGRAPH_MAX))).toBeNull()
    expect(validateParagraph('a'.repeat(BANNER_PARAGRAPH_MAX + 1))).toMatch(/hasta 400/)
  })
})

describe('encabezados en la demo', () => {
  beforeEach(() => resetDemoBanners())

  it('sin personalizar muestra el texto original y no deja editar a quien no administra', async () => {
    const client = demo([])
    expect(await client.get('museo')).toMatchObject({ paragraph: null, hasImage: false, canEdit: false })
    await expect(client.saveParagraph('museo', 'Texto nuevo')).rejects.toThrow('No tiene permiso')
    await expect(client.uploadImage('museo', png(), 'Sala del Museo')).rejects.toThrow('No tiene permiso')
  })

  it('cada administrador edita solo su módulo', async () => {
    const librarian = demo(['biblioteca-virtual', 'biblioteca-fisica'])
    expect((await librarian.get('biblioteca-virtual')).canEdit).toBe(true)
    expect((await librarian.get('museo')).canEdit).toBe(false)
    await expect(librarian.saveParagraph('documentos-oficiales', 'Otro texto')).rejects.toThrow('No tiene permiso')
  })

  it('guarda el párrafo, cambia la imagen y la quita; vaciar el párrafo vuelve al original', async () => {
    const client = demo(['biblioteca-fisica'])
    expect((await client.saveParagraph('biblioteca-fisica', '  Libros de nuestra Orden  ')).paragraph).toBe('Libros de nuestra Orden')
    const first = await client.uploadImage('biblioteca-fisica', png(), 'Estantes de la biblioteca')
    expect(first).toMatchObject({ hasImage: true, imageAlt: 'Estantes de la biblioteca', imageVersion: 1 })
    expect((await client.uploadImage('biblioteca-fisica', png(), 'Otra vista de los estantes')).imageVersion).toBe(2)
    expect((await client.removeImage('biblioteca-fisica')).hasImage).toBe(false)
    expect((await client.saveParagraph('biblioteca-fisica', '')).paragraph).toBeNull()
  })

  it('rechaza imágenes inválidas antes de guardar', async () => {
    const client = demo(['museo'])
    await expect(client.uploadImage('museo', new File(['x'], 'a.gif', { type: 'image/gif' }), 'Sala del Museo')).rejects.toThrow('PNG o JPG')
    await expect(client.uploadImage('museo', png(), 'x')).rejects.toThrow('Describa la imagen')
    expect((await client.get('museo')).hasImage).toBe(false)
  })
})
