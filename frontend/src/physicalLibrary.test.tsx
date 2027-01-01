// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { PmgmApiClient } from './api/pmgmApi'
import { PhysicalLibraryClient, decodeSheet, parseLabel, parseSheet, type NewBook } from './api/physicalLibrary'
import { PhysicalLibraryDemo } from './api/physicalLibraryDemo'
import { code128Widths } from './code128'
import PhysicalLibraryPage from './PhysicalLibraryPage'
import PhysicalLibraryReports, { periodRange } from './PhysicalLibraryReports'

const book = (over: Partial<NewBook> = {}): NewBook => ({ title: 'Libro de prueba', author: 'Sin autor', minimumDegree: 1, placeId: 'lugar-valparaiso', shelf: 'Z-1', condition: 'good', origin: 'donation', acquiredOn: '2026-01-05', quantity: 1, ...over })
const row = (over = {}) => ({ title: 'De planilla', author: 'Sin autor', degree: 'Compañero', place: 'valparaíso', shelf: '', quantity: '2', origin: '', acquiredOn: '', ...over })

describe('Biblioteca física · reglas de la demo (iguales al servidor)', () => {
  it('da un número fijo distinto a cada ejemplar y no duplica la obra', () => {
    const demo = new PhysicalLibraryDemo()
    const a = demo.createBook(book({ quantity: 2 })); const b = demo.createBook(book({ title: ' LIBRO  de prueba ' }))
    expect(new Set([...a.labels, ...b.labels]).size).toBe(3)
    expect(a.labels[0]).toMatch(/^LIB-\d{6}$/)
    expect(b.id).toBe(a.id)
    expect(() => demo.createBook(book({ minimumDegree: 3 }))).toThrow('otro grado')
  })
  it('la baja saca el ejemplar del catálogo, lo deja en el reporte y no se repite', () => {
    const demo = new PhysicalLibraryDemo(); demo.createBook(book())
    const copy = demo.list({ q: 'Libro de prueba' }, true).items[0].copies[0]
    expect(() => demo.withdrawCopy(copy.id, { kind: 'damage', on: '2026-01-01', note: 'Antes del ingreso' })).toThrow('anterior')
    demo.withdrawCopy(copy.id, { kind: 'damage', on: '2026-02-01', note: 'Dañado' })
    expect(demo.list({ q: 'Libro de prueba' }, true).total).toBe(0)
    expect(demo.report('bajas', {}).items.some(x => x.label === copy.label)).toBe(true)
    expect(() => demo.withdrawCopy(copy.id, { kind: 'loss', on: '2026-02-02', note: 'Otra vez' })).toThrow('ya fue dado de baja')
  })
  it('la carga es todo o nada', () => {
    const demo = new PhysicalLibraryDemo(); const before = demo.report('inventario', {}).counts.inventario
    const bad = demo.importSheet([row(), row({ title: 'Otra', place: 'No existe' })], true)
    expect(bad.applied).toBe(false); expect(bad.errors).toEqual([expect.objectContaining({ row: 2 })])
    expect(demo.report('inventario', {}).counts.inventario).toBe(before)
    expect(demo.importSheet([row()], false).applied).toBe(false)
    expect(demo.importSheet([row(), row({ place: 'Santiago' })], true)).toMatchObject({ applied: true, newBooks: 1, copies: 4 })
    expect(demo.report('inventario', {}).counts.inventario).toBe(before + 4)
    expect(demo.importSheet([row({ origin: 'Donación', acquiredOn: '31-02-2026' })], false).errors[0].message).toContain('fecha')
  })
  it('no desactiva una ubicación con libros', () => {
    expect(() => new PhysicalLibraryDemo().updatePlace('lugar-valparaiso', { name: 'Valparaíso', active: false })).toThrow('Tiene libros')
  })
})

describe('Biblioteca física · planilla y etiquetas', () => {
  it('lee lo pegado desde Excel y el CSV con comillas, y salta los títulos', () => {
    expect(parseSheet('Título\tAutor\tGrado\tUbicación\nUno\tAna\tMaestro\tValparaíso\n\n')).toEqual([expect.objectContaining({ title: 'Uno', author: 'Ana', degree: 'Maestro', place: 'Valparaíso', shelf: '' })])
    expect(parseSheet('"Uno; dos";"El ""autor""";1;Santiago;A;2;Compra;01-02-2026')).toEqual([{ title: 'Uno; dos', author: 'El "autor"', degree: '1', place: 'Santiago', shelf: 'A', quantity: '2', origin: 'Compra', acquiredOn: '01-02-2026' }])
  })
  it('conserva las tildes de un CSV de Excel en Windows', () => {
    expect(decodeSheet(new Uint8Array([0x56, 0x61, 0x6c, 0x70, 0x61, 0x72, 0x61, 0xed, 0x73, 0x6f]).buffer)).toBe('Valparaíso')
  })
  it('genera Code 128 B con inicio, control y término', () => {
    const widths = code128Widths('LIB-000014')
    expect(widths.slice(0, 6)).toEqual([2, 1, 1, 2, 1, 4]); expect(widths.slice(-7)).toEqual([2, 3, 3, 1, 1, 1, 2])
    expect(widths.reduce((a, b) => a + b, 0)).toBe(11 * 12 + 13)
    expect(() => code128Widths('ñ')).toThrow()
  })
  it('calcula los períodos de los reportes', () => {
    expect(periodRange('year', '2026-12-30')).toEqual({ from: '2026-01-01', to: '2026-12-31' })
    expect(periodRange('month', '2026-12-30')).toEqual({ from: '2026-12-01', to: '2026-12-30' })
    expect(periodRange('last', '2026-12-30')).toEqual({ from: '2025-01-01', to: '2025-12-31' })
    expect(periodRange('all', '2026-12-30')).toEqual({})
  })
  it('llama al servidor con el contrato acordado', async () => {
    const request = vi.fn().mockResolvedValue({})
    const client = new PhysicalLibraryClient(request as never, false, () => false)
    await client.list({ q: ' uno ', placeId: 'x', degree: 2, page: 3 }); await client.report('nuevos', { from: '2026-01-01' })
    expect(request.mock.calls.map(c => c[0])).toEqual(['/api/biblioteca-fisica?q=uno&ubicacion=x&grado=2&pagina=3', '/api/biblioteca-fisica/reportes/nuevos?desde=2026-01-01'])
  })
})

describe('Biblioteca física · pantallas', () => {
  let host: HTMLDivElement; let root: Root
  beforeEach(() => { (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true; window.scrollTo = vi.fn() as never; host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host) })
  afterEach(() => { act(() => root.unmount()); host.remove() })
  const api = (profile: string) => { const client = new PmgmApiClient({ useMocks: true }); client.demoAccessSubject = `demo:${profile}`; return client }
  const show = async (node: React.ReactNode, text: string) => { act(() => root.render(node)); await vi.waitFor(async () => { await act(async () => { await Promise.resolve() }); expect(host.textContent).toContain(text) }) }
  const button = (text: string) => [...host.querySelectorAll('button')].find(b => b.textContent?.includes(text))

  it('el Hermano ve dónde está cada libro, sin acciones de administración', async () => {
    await show(<PhysicalLibraryPage api={api('brother')} />, 'Símbolos y valores')
    expect(host.textContent).toContain('Está en: Valparaíso y Santiago')
    expect(host.textContent).toMatch(/0 disponiblesDebía volver el \d+ de/)
    expect(host.textContent).toMatch(/0 disponiblesVuelve el \d+ de/)
    expect(host.textContent).toMatch(/2 de 3 disponibles|3 de 3 disponibles/)
    expect(host.textContent).toMatch(/0 de 2 disponiblesEl más próximo vuelve el \d+ de/)
    expect(button('Nuevo libro')).toBeUndefined()
    act(() => button('Símbolos y valores')!.click())
    expect(host.textContent).toContain('¿Dónde está?'); expect(host.textContent).toContain('LIB-000001'); expect(button('Dar de baja')).toBeUndefined()
  })
  it('el Bibliotecario registra, cambia la ubicación e imprime etiquetas', async () => {
    await show(<PhysicalLibraryPage api={api('librarian')} />, 'Nuevo libro')
    for (const label of ['Cargar planilla', 'Ubicaciones']) expect(button(label)).toBeDefined()
    act(() => button('Símbolos y valores')!.click())
    for (const label of ['Editar libro', 'Agregar ejemplar', 'Cambiar ubicación', 'Imprimir etiqueta', 'Dar de baja']) expect(button(label)).toBeDefined()
  })
  it('los reportes muestran inventario, nuevos y bajas', async () => {
    // La baja de demostración es de diciembre de 2026: se fija la fecha para que el período por defecto no dependa del año en que corre la prueba.
    vi.useFakeTimers({ toFake: ['Date'] }); vi.setSystemTime(new Date('2026-12-31T12:00:00Z'))
    try {
      await show(<PhysicalLibraryReports api={api('librarian')} />, 'Historia de la Orden')
      act(() => button('Dados de baja')!.click())
      await vi.waitFor(async () => { await act(async () => { await Promise.resolve() }); expect(host.textContent).toContain('Dañado por humedad') })
      expect(host.textContent).toContain('Dónde estaba')
    } finally { vi.useRealTimers() }
  })
  it('un Hermano no puede pedir reportes ni registrar libros en la demo', async () => {
    const client = await api('brother').physicalLibrary()
    await expect(client.report('inventario')).rejects.toThrow('permiso'); await expect(client.createPlace('Otra')).rejects.toThrow('permiso')
  })
})

describe('Biblioteca física · préstamos en la demo (iguales al servidor)', () => {
  const setup = () => { const demo = new PhysicalLibraryDemo(); const made = demo.createBook(book()); return { demo, loans: demo.loans, id: made.id, label: made.labels[0], place: 'lugar-valparaiso' } }

  it('recorre pedido, apartado, entrega, renovación y devolución', () => {
    const { demo, loans, id, label, place } = setup()
    const request = loans.request('hermano-2', id, place)
    expect(() => loans.request('hermano-2', id, place)).toThrow('Ya tiene este libro')
    loans.hold(request.id)
    expect(() => loans.lend('hermano-3', label)).toThrow('apartado para otro')
    loans.deliver(request.id)
    const copy = demo.list({ q: 'Libro de prueba' }, false).items[0].copies[0]
    expect(copy.availability).toBe('loaned')
    expect(JSON.stringify(demo.list({ q: 'Libro de prueba' }, false))).not.toContain('Ejemplo Dos')
    expect(() => demo.withdrawCopy(copy.id, { kind: 'loss', on: '2026-12-30', note: 'x' })).toThrow('prestado')
    loans.renew(request.id, 'hermano-2')
    expect(() => loans.renew(request.id, 'hermano-2')).toThrow('renovaciones')
    expect(loans.giveBack(request.id, 'regular').waiting).toBe(0)
    expect(() => loans.giveBack(request.id, 'good')).toThrow('ya fue devuelto')
  })
  it('respeta el cupo, el grado y los libros atrasados', () => {
    const { demo, loans, label } = setup()
    expect(() => loans.lend('hermano-1', label)).toThrow('atrasado')
    const master = demo.createBook(book({ title: 'Solo Maestros', minimumDegree: 3 }))
    expect(() => loans.lend('hermano-3', master.labels[0])).toThrow('grado')
    loans.updateSettings({ ...loans.mine('x').settings, maxLoans: 1 })
    expect(() => loans.lend('hermano-2', label)).toThrow('máximo de 1 libro')
    expect(() => loans.updateSettings({ ...loans.mine('x').settings, loanDays: 0 })).toThrow('días de préstamo')
  })
  it('lee el número con o sin prefijo', () => {
    expect(['LIB-000014', 'lib 14', "LIB'000014", '14', '978000', 'x'].map(v => parseLabel(v))).toEqual(['LIB-000014', 'LIB-000014', 'LIB-000014', 'LIB-000014', 'LIB-978000', null])
  })
  it('un Hermano no entra a la mesa ni cambia parámetros', async () => {
    const api = new PmgmApiClient({ useMocks: true }); const client = await api.physicalLibrary()
    await expect(client.desk()).rejects.toThrow('permiso')
    await expect(client.loanReport('prestamos')).rejects.toThrow('permiso')
    await expect(client.updateSettings({ loanDays: 1, renewalDays: 1, maxRenewals: 0, maxLoans: 1, noticeDaysBefore: 1, holdDays: 1, blockWhenOverdue: false, emailNotices: true })).rejects.toThrow()
    expect((await client.mine()).items.length).toBeGreaterThanOrEqual(0)
  })
  it('informa el orden de llegada de los pedidos del mismo título y biblioteca', () => {
    const { loans, id, place } = setup()
    const first = loans.request('hermano-2', id, place); const second = loans.request('demo:brother', id, place)
    const queue = () => loans.desk().items.filter(x => [first.id, second.id].includes(x.id)).map(x => [x.id, x.queuePosition, x.queueSize])
    expect(queue()).toEqual([[first.id, 1, 2], [second.id, 2, 2]])
    loans.hold(first.id)
    expect(queue()).toEqual([[first.id, null, null], [second.id, 1, 1]])
  })
})
