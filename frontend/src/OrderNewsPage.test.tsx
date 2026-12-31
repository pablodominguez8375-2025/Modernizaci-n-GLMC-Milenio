import { describe, expect, it, vi } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { OrderNewsClient, demoNewsRights } from './api/orderNews'
import { AreaCollaboratorsDemo, collaboratorCategories } from './api/areaCollaborators'
import { sharedMuseumDemo } from './api/museumDemo'
import { PmgmApiClient } from './api/pmgmApi'
import MuseumAdmin from './MuseumAdmin'
import OrderNewsPage from './OrderNewsPage'
import CommunicationsPage from './CommunicationsPage'
import { DocumentApiClient } from './api/documentApi'
import { CalendarApiClient } from './api/calendarApi'
import { NotificationApiClient } from './api/notificationApi'
import { NewsMeeting, meetingInput, meetingLabel, meetingProblem, noMeeting } from './newsMeeting'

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
    expect(client.rights).toEqual({ manage: false, actions: [] })
    expect(fetcher.mock.calls.map(c => c[0])).toEqual(['/api/comunicaciones/novedades', '/api/comunicaciones/novedades', '/api/comunicaciones/novedades/abc/archivos'])
  })

  it('un lector no ve la administración', () => {
    expect(renderToStaticMarkup(<OrderNewsPage api={new PmgmApiClient({ useMocks: true })} />)).not.toContain('Administrar')
  })

  it('Comunicaciones es un solo menú con sus categorías adentro y encabezado propio', () => {
    const html = renderToStaticMarkup(<CommunicationsPage api={new PmgmApiClient({ useMocks: true })} documentApi={new DocumentApiClient({ useMocks: true })} canManage={false} />)
    expect(html).toContain('<h1>Comunicaciones</h1>')
    expect(html).toContain('aria-label="Categorías de Comunicaciones"')
    expect([...html.matchAll(/aria-pressed="(true|false)">([^<]+)</g)].map(m => `${m[2]}:${m[1]}`)).toEqual(['Novedades:true', 'Revista Corporativa:false', 'Boletines:false'])
  })

  it('la fecha del evento es opcional; con fecha pide las horas', () => {
    expect(meetingProblem(noMeeting)).toBeNull()
    expect(meetingProblem({ ...noMeeting, on: true, place: 'Templo' })).toBeNull()
    expect(meetingProblem({ ...noMeeting, on: true })).toMatch(/lugar o la fecha/)
    expect(meetingProblem({ ...noMeeting, on: true, date: '2027-01-16' })).toMatch(/hora de inicio/)
    expect(meetingProblem({ on: true, date: '2027-01-16', start: '21:00', end: '19:30', place: '' })).toMatch(/posterior/)
    const input = meetingInput({ on: true, date: '2027-01-16', start: '19:30', end: '21:00', place: 'Templo Principal' })
    expect(input).toEqual({ meetingStartsAtUtc: '2027-01-16T22:30:00.000Z', meetingEndsAtUtc: '2027-01-17T00:00:00.000Z', meetingPlace: 'Templo Principal' })
    expect(meetingLabel(input)).toMatch(/enero de 2027, 19:30 a 21:00 h/)
    expect(meetingLabel({ meetingPlace: 'Templo' })).toBe('Fecha por confirmar')
    const entry = { id: 'x', title: 'Evento', minimumDegree: 1 }
    expect(renderToStaticMarkup(<NewsMeeting entry={{ ...entry, meetingStartsAtUtc: '2020-01-01T12:00:00Z', meetingEndsAtUtc: '2020-01-01T13:00:00Z' }} />)).not.toContain('Agregar a mi calendario')
  })

  it('demo: al publicar con fecha llega el aviso y el evento entra en la Agenda; al despublicar sale', async () => {
    const client = new OrderNewsClient(() => Promise.reject(new Error('sin red')), true)
    const agenda = new CalendarApiClient({ useMocks: true }); const inbox = new NotificationApiClient({ useMocks: true })
    const titles = async () => (await agenda.getCalendar({ fromUtc: '2027-06-01T00:00:00Z', toUtc: '2027-07-01T00:00:00Z' })).events.map(e => e.title)
    const { id } = await client.createMuseumEntry({ title: 'Encuentro de invierno', meetingStartsAtUtc: '2027-06-12T23:00:00.000Z', meetingEndsAtUtc: '2027-06-13T01:00:00.000Z', meetingPlace: 'Templo Principal' })
    expect(await titles()).not.toContain('Encuentro de invierno')
    await client.publishMuseumEntry(id, true); await client.publishMuseumEntry(id, true)
    expect(await titles()).toContain('Encuentro de invierno')
    const notices = (await inbox.getMine()).filter(n => n.relatedResourceId === id)
    expect(notices).toHaveLength(1)
    expect(notices[0]).toMatchObject({ actionUrl: `/novedades/${id}` })
    await client.unpublishMuseumEntry(id)
    expect(await titles()).not.toContain('Encuentro de invierno')
  })

  it('solo Comunicaciones ve la categoría Colaboradores', () => {
    const page = (canManage: boolean) => renderToStaticMarkup(<CommunicationsPage api={new PmgmApiClient({ useMocks: true })} documentApi={new DocumentApiClient({ useMocks: true })} canManage={canManage} />)
    expect(page(true)).toContain('Colaboradores')
    expect(page(false)).not.toContain('Colaboradores')
  })

  it('un colaborador prepara borradores según lo delegado, sin publicar', async () => {
    const demo = new AreaCollaboratorsDemo()
    const from = '2026-01-01'
    expect(demoNewsRights('demo:brother', false).actions).toEqual([])
    const { version } = demo.list('communications')
    const added = demo.add('communications', { subject: 'demo:brother', category: 'order_news', actions: ['view', 'create', 'edit'], effectiveFrom: from, effectiveTo: null, expectedVersion: version })
    const rights = demoNewsRights('demo:brother', false)
    expect(rights).toEqual({ manage: false, actions: ['view', 'create', 'edit'] })
    const client = new OrderNewsClient(() => Promise.reject(new Error('sin red')), true)
    const html = renderToStaticMarkup(<MuseumAdmin api={client} files={client.files} onChanged={async () => {}} orderNews rights={rights} />)
    expect(html).toContain('Guardar borrador')
    expect(html).not.toMatch(/Publicar ahora|Subir foto o documento/)
    demo.revoke('communications', added.items[0].assignmentId, added.version)
    expect(demoNewsRights('demo:brother', false).actions).toEqual([])
    // La Biblioteca no delega lo que es de Comunicaciones.
    expect(collaboratorCategories.library.map(c => c.value)).not.toEqual(expect.arrayContaining(['magazine']))
    expect(() => demo.add('library', { subject: 'demo:brother', category: 'bulletin', actions: ['view'], effectiveFrom: from, effectiveTo: null, expectedVersion: demo.list('library').version })).toThrow()
  })
})
