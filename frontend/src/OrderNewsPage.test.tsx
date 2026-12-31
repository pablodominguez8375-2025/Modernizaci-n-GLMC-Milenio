import { describe, expect, it, vi } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { OrderNewsClient } from './api/orderNews'
import { sharedMuseumDemo } from './api/museumDemo'
import { PmgmApiClient } from './api/pmgmApi'
import MuseumAdmin from './MuseumAdmin'
import OrderNewsPage from './OrderNewsPage'

describe('Novedades de Comunicaciones', () => {
  it('usa el editor del Museo con foto y vista previa, sin pedir el tipo de contenido', () => {
    const client = new OrderNewsClient(() => Promise.reject(new Error('sin red')), true)
    const html = renderToStaticMarkup(<MuseumAdmin api={client} files={client.files} onChanged={async () => {}} orderNews />)
    expect(html).toContain('Nueva novedad')
    expect(html).toContain('Subir foto o documento')
    expect(html).toContain('Ubicación de la foto principal')
    expect(html).toContain('Así lo verá un Hermano')
    expect(html).not.toMatch(/Museo|Persona destacada|<span>Tipo<\/span>/)
  })

  it('demo: crea, corrige, publica y despublica sin mezclarse con el Museo', async () => {
    const client = new OrderNewsClient(() => Promise.reject(new Error('sin red')), true)
    const created = await client.createMuseumEntry({ kind: 'person', title: 'Novedad de prueba' })
    expect(created).toMatchObject({ kind: 'order_news', status: 'draft' })
    expect((await client.getMuseumEntries()).map(x => x.id)).not.toContain(created.id)
    await client.updateMuseumEntry(created.id, { title: 'Novedad corregida', imagePlacement: 'left' })
    await client.publishMuseumEntry(created.id, true)
    expect((await client.getMuseumEntry(created.id)).title).toBe('Novedad corregida')
    expect(sharedMuseumDemo.all().some(x => x.kind === 'order_news')).toBe(false)
    await expect(client.deleteMuseumEntry(created.id)).rejects.toThrow('Despublique')
    await client.unpublishMuseumEntry(created.id)
    await client.deleteMuseumEntry(created.id)
    expect((await client.getMuseumManagement()).items.map(x => x.id)).not.toContain(created.id)
  })

  it('sistema: usa las rutas propias de Comunicaciones, también para las fotos', async () => {
    const fetcher = vi.fn(async (_path: string, _init?: RequestInit) => new Response(JSON.stringify({ items: [], id: 'x' })))
    const client = new OrderNewsClient(fetcher, false)
    await client.getMuseumEntries()
    await client.createMuseumEntry({ title: 'Novedad' })
    await client.files.list('abc')
    expect(fetcher.mock.calls.map(c => c[0])).toEqual(['/api/comunicaciones/novedades', '/api/comunicaciones/novedades', '/api/comunicaciones/novedades/abc/archivos'])
  })

  it('un lector no ve la administración', () => {
    expect(renderToStaticMarkup(<OrderNewsPage api={new PmgmApiClient({ useMocks: true })} canManage={false} />)).not.toContain('Administrar')
  })
})
