import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import MuseumPage, { Timeline, audienceName, lifeSpan, timelineLabel, timelineYear } from './MuseumPage'
import { MuseumDemo, validateMuseumEntry } from './api/museumDemo'
import { MuseumArticle } from './museumShared'
import type { PmgmApiClient } from './api/pmgmApi'
import type { DocumentApiClient } from './api/documentApi'
import { MuseumFilesClient, validateMuseumUpload } from './api/museumFiles'

describe('Museo', () => {
  it('muestra las secciones de lectura y solo agrega «Administrar» a quien administra el Museo', () => {
    const api = { useMocks: true } as unknown as PmgmApiClient
    const documentApi = { museumFiles: () => new Promise(() => undefined) } as unknown as DocumentApiClient
    const reader = renderToStaticMarkup(<MuseumPage api={api} documentApi={documentApi} canManage={false} />)
    expect(reader).toContain('Museo de la Orden')
    expect(reader).toContain('Línea de tiempo')
    expect(reader).not.toContain('Historia de la Logia')
    expect(reader).toContain('Historia del Museo')
    expect(reader).not.toContain('Personajes históricos')
    expect(reader).not.toContain('Administrar')
    expect(renderToStaticMarkup(<MuseumPage api={api} documentApi={documentApi} canManage />)).toContain('Administrar')
  })

  it('mezcla hitos y personas en la línea de tiempo según el año', () => {
    const demo = new MuseumDemo()
    const items = demo.list().filter(e => e.kind === 'milestone' || e.kind === 'person')
    const html = renderToStaticMarkup(<Timeline items={items} onOpen={() => undefined} />)
    const order = ['Persona destacada Demo Uno', 'Fundación de la Orden', 'Persona destacada Demo Dos', 'Primer templo propio'].map(t => html.indexOf(t))
    expect(order.every(i => i >= 0)).toBe(true)
    expect([...order]).toEqual([...order].sort((a, b) => a - b))
    expect(html).toContain('Ver biografía')
    expect(html).toContain('Ver detalle')
    expect(html).not.toContain('Personas destacadas')
    expect(timelineYear({ eventYear: null, birthYear: 1850, deathYear: 1920 } as never)).toBeNull()
    expect(timelineYear({ kind: 'person', eventYear: 1980, eventYearEnd: 1982, birthYear: 1930, deathYear: null } as never)).toBe(1980)
    expect(timelineLabel({ eventYear: 1980, eventYearEnd: 1982 } as never)).toBe('1980 – 1982')
    expect(timelineLabel({ eventYear: 1975, eventYearEnd: null } as never)).toBe('1975')
    expect(timelineYear({ eventYear: 1926, birthYear: null, deathYear: null } as never)).toBe(1926)
    expect(timelineYear({ eventYear: null, birthYear: null, deathYear: null } as never)).toBeNull()
  })

  it('formatea años de vida y audiencias', () => {
    expect(lifeSpan({ birthYear: 1850, deathYear: 1920 })).toBe('1850 – 1920')
    expect(lifeSpan({ birthYear: 1900, deathYear: null })).toBe('Desde 1900')
    expect(lifeSpan({ birthYear: null, deathYear: null })).toBe('')
    expect(audienceName(3)).toBe('Solo Maestros')
  })

  it('valida igual que el servidor', () => {
    expect(validateMuseumEntry({ kind: 'news', title: 'ab' })).toMatch(/título/)
    expect(validateMuseumEntry({ kind: 'person', title: 'Personaje', category: 'x' })).toMatch(/categoría/)
    expect(validateMuseumEntry({ kind: 'person', title: 'Personaje', category: 'founder', birthYear: 1900, deathYear: 1890 })).toMatch(/fallecimiento/)
    expect(validateMuseumEntry({ kind: 'milestone', title: 'Hito' })).toMatch(/año del hito/)
    expect(validateMuseumEntry({ kind: 'news', title: 'Noticia', minimumDegree: 4 })).toMatch(/grado mínimo/)
    expect(validateMuseumEntry({ kind: 'news', title: 'Noticia válida' })).toBeNull()
  })

  it('la demo no muestra borradores, exige despublicar antes de eliminar y no cambia el tipo', () => {
    const demo = new MuseumDemo()
    expect(demo.list().every(x => x.status === 'published')).toBe(true)
    const created = demo.create({ kind: 'news', title: 'Noticia nueva' })
    expect(created.status).toBe('draft')
    expect(() => demo.get(created.id)).toThrow('no existe')
    expect(() => demo.update(created.id, { kind: 'person', title: 'Noticia nueva' })).toThrow('tipo')
    demo.publish(created.id, true)
    expect(demo.get(created.id).notifiedAtUtc).not.toBeNull()
    expect(() => demo.remove(created.id)).toThrow('Despublique')
    demo.unpublish(created.id)
    demo.remove(created.id)
    expect(demo.all().some(x => x.id === created.id)).toBe(false)
  })
})

describe('Historia del Museo', () => {
  it('es una sola página: la demo ya trae una y rechaza crear otra', () => {
    const demo = new MuseumDemo()
    expect(demo.list('museum_history')).toHaveLength(1)
    expect(() => demo.create({ kind: 'museum_history', title: 'Otra historia del Museo' })).toThrow('ya existe')
  })
  it('se puede crear si todavía no existe y se valida como cualquier contenido', () => {
    const demo = new MuseumDemo()
    const existing = demo.all().find(x => x.kind === 'museum_history')!
    demo.unpublish(existing.id); demo.remove(existing.id)
    expect(demo.create({ kind: 'museum_history', title: 'Historia del Museo nueva' }).kind).toBe('museum_history')
    expect(validateMuseumEntry({ kind: 'museum_history', title: 'ab' })).toMatch(/título/)
  })
  it('los mensajes usan «persona destacada» y no «personaje»', () => {
    expect(validateMuseumEntry({ kind: 'otro', title: 'Algo' })).toContain('persona destacada')
    expect(validateMuseumEntry({ kind: 'person', title: 'Alguien', category: 'x' })).toContain('persona destacada')
  })
})

describe('Administración del Museo', () => {
  it('filtra por tipo, estado y texto, y pagina como el servidor', () => {
    const demo = new MuseumDemo()
    expect(demo.manage({}).total).toBe(demo.all().length)
    expect(demo.manage({ kind: 'person' }).items.every(x => x.kind === 'person')).toBe(true)
    expect(demo.manage({ status: 'draft' }).items.map(x => x.title)).toEqual(['Borrador de noticia'])
    expect(demo.manage({ q: 'PERSONA DESTACADA' }).total).toBe(2)
    expect(demo.manage({ degree: 3 }).total).toBe(1)
    const page = demo.manage({ page: 99, pageSize: 3 })
    expect(page.page).toBe(Math.ceil(demo.all().length / 3)); expect(page.items.length).toBeGreaterThan(0)
  })
  it('guarda la ubicación de la foto y rechaza una inválida', () => {
    const demo = new MuseumDemo()
    expect(demo.create({ kind: 'news', title: 'Noticia con foto', imagePlacement: 'left' }).imagePlacement).toBe('left')
    expect(demo.create({ kind: 'news', title: 'Noticia sin ubicación' }).imagePlacement).toBe('top')
    expect(() => demo.create({ kind: 'news', title: 'Noticia mala', imagePlacement: 'centro' })).toThrow('izquierda')
  })
  it('la ficha ubica la foto principal según lo elegido', () => {
    const entry = { kind: 'news', title: 'Ficha', summary: null, body: 'Texto', sources: null, eventYear: null, birthYear: null, deathYear: null }
    const right = renderToStaticMarkup(<MuseumArticle entry={{ ...entry, imagePlacement: 'right' }} lead={<img alt="f" />} />)
    expect(right).toContain('placement-right')
    expect(renderToStaticMarkup(<MuseumArticle entry={entry} lead={<img alt="f" />} />)).toContain('placement-top')
    expect(renderToStaticMarkup(<MuseumArticle entry={{ ...entry, imagePlacement: 'left' }} lead={null} />)).not.toContain('placement-')
  })
})

describe('Archivos del Museo', () => {
  it('valida tipo, tamaño y título como el servidor', () => {
    const png = { type: 'image/png', size: 1000 }
    expect(validateMuseumUpload(png, { title: 'Foto' })).toBeNull()
    expect(validateMuseumUpload(png, { title: 'ab' })).toMatch(/título/)
    expect(validateMuseumUpload({ type: 'image/png', size: 6 * 1024 * 1024 }, { title: 'Foto' })).toMatch(/5 MB/)
    expect(validateMuseumUpload({ type: 'application/pdf', size: 26 * 1024 * 1024 }, { title: 'Acta' })).toMatch(/25 MB/)
    expect(validateMuseumUpload({ type: 'image/gif', size: 10 }, { title: 'Foto' })).toMatch(/PNG o JPG/)
  })

  it('la demo sube, lista y quita archivos de una galería', async () => {
    const client = new MuseumFilesClient(() => Promise.reject(new Error('sin red')), true)
    expect((await client.list('museo-demo-g1')).length).toBeGreaterThanOrEqual(2)
    const added = await client.upload('museo-demo-g1', new File(['x'], 'a.pdf', { type: 'application/pdf' }), { title: 'Acta histórica', story: 'Historia' })
    expect(added.kind).toBe('document')
    await client.remove(added)
    expect((await client.list('museo-demo-g1')).some(x => x.id === added.id)).toBe(false)
    await expect(client.upload('museo-demo-g1', new File(['x'], 'a.gif', { type: 'image/gif' }), { title: 'Foto' })).rejects.toThrow('PNG o JPG')
  })
})
