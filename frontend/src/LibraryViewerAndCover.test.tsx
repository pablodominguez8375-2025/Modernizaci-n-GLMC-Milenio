import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { DocumentApiClient, libraryCoverMaxBytes } from './api/documentApi'
import { LibraryCardCover, PdfViewerDialog } from './LibraryCardParts'
import { helpGuides } from './help/helpGuides'

const api = () => new DocumentApiClient({ baseUrl: '', useMocks: true })

describe('Biblioteca: visor de PDF y portada personalizada', () => {
  it('en la demo «Ver» entrega un PDF real de ejemplo', async () => {
    const blob = await api().viewLibraryDocument('demo-work-1')
    expect(blob.type).toBe('application/pdf')
    expect(await blob.text()).toMatch(/^%PDF-1\.4/)
  })

  it('la demo parte con portadas de ejemplo y permite cambiarlas y quitarlas', async () => {
    const client = api()
    expect(await client.downloadLibraryCover('demo-work-1')).toBeNull()
    expect((await client.downloadLibraryCover('demo-magazine-3'))?.type).toBe('image/svg+xml')
    await client.setLibraryCover('demo-work-1', new File([new Uint8Array([1, 2, 3])], 'p.png', { type: 'image/png' }))
    expect((await client.downloadLibraryCover('demo-work-1'))?.type).toBe('image/png')
    await client.removeLibraryCover('demo-work-1')
    expect(await client.downloadLibraryCover('demo-work-1')).toBeNull()
  })

  it('rechaza portadas que no son PNG/JPG o que superan 2 MB', async () => {
    const client = api()
    await expect(client.setLibraryCover('demo-work-1', new File(['x'], 'p.gif', { type: 'image/gif' }))).rejects.toThrow('PNG o JPG')
    await expect(client.setLibraryCover('demo-work-1', new File([new Uint8Array(libraryCoverMaxBytes + 1)], 'p.png', { type: 'image/png' }))).rejects.toThrow('2 MB')
  })

  it('sin portada la tarjeta conserva el ícono de la categoría', () => {
    const html = renderToStaticMarkup(<LibraryCardCover api={api()} documentId="demo-work-1" hasCover={false} revision={0}><small>Plancha</small></LibraryCardCover>)
    expect(html).toContain('library-card-cover')
    expect(html).not.toContain('has-image')
    expect(html).toContain('Plancha')
  })

  it('el visor ofrece cerrar, descargar y abrir en otra pestaña', () => {
    const html = renderToStaticMarkup(<PdfViewerDialog title="La piedra bruta" url="blob:demo" onClose={() => {}} onDownload={() => {}} />)
    expect(html).toContain('role="dialog"')
    expect(html).toContain('Cerrar')
    expect(html).toContain('Descargar')
    expect(html).toContain('Abrir en otra pestaña')
    expect(html).toContain('<iframe')
  })

  it('el Centro de ayuda explica «Ver» y la portada como función nueva', () => {
    const guide = helpGuides.find(item => item.id === 'biblioteca')
    expect(guide?.novelty).toBe('2026-12-22')
    expect(guide?.steps.join(' ')).toContain('Elegir portada')
    expect(guide?.steps.join(' ')).toContain('«Ver»')
  })
})
