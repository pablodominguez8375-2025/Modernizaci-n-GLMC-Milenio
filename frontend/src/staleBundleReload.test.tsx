// @vitest-environment jsdom
import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { expect, it, vi } from 'vitest'
import { PmgmApiClient } from './api/pmgmApi'
import OrderOfficePage from './OrderOfficePage'
import { isMissingFile } from './staleBundleReload'

const preloadError = (payload: unknown) => { const e = new Event('vite:preloadError', { cancelable: true }) as Event & { payload: unknown }; e.payload = payload; window.dispatchEvent(e); return e }

it('solo trata como actualización la falta de un archivo', () => {
  for (const text of ['Failed to fetch dynamically imported module: https://x/a.js', 'error loading dynamically imported module', 'Importing a module script failed.', 'Unable to preload CSS for /assets/a.css']) expect(isMissingFile(new Error(text))).toBe(true)
  expect(isMissingFile(new Error('No puede asignarse un cargo a sí mismo.'))).toBe(false)
  // Un dato rechazado sigue su curso: sin cancelar el evento, Vite entrega el error a la pantalla.
  expect(preloadError(new Error('El motivo debe tener entre 10 y 500 caracteres.')).defaultPrevented).toBe(false)
  expect(window.sessionStorage.getItem('pmgm-preload-reload')).toBeNull()
})

it('el Delegado Regional aparece para asignarle su Delegación apenas se registra el cargo', async () => {
  (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true
  const host = document.createElement('div'); document.body.appendChild(host); const root = createRoot(host)
  const button = (text: string, from: ParentNode = host) => [...from.querySelectorAll('button')].find(b => b.textContent === text)!
  const field = (label: string) => [...host.querySelectorAll('label')].find(l => l.querySelector('span')?.textContent?.startsWith(label))!.querySelector<HTMLInputElement | HTMLSelectElement>('input, select')!
  const set = (el: HTMLInputElement | HTMLSelectElement, value: string) => act(() => { Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el), 'value')!.set!.call(el, value); el.dispatchEvent(new Event(el.tagName === 'SELECT' ? 'change' : 'input', { bubbles: true })) })
  const until = (check: () => void) => vi.waitFor(async () => { await act(async () => { await Promise.resolve() }); check() })
  await act(async () => root.render(<OrderOfficePage api={new PmgmApiClient({ useMocks: true })} />))
  await until(() => expect(host.textContent).toContain('No hay Delegados Regionales'))
  set(field('Buscar Hermano'), 'Demo Dos'); await act(async () => button('Buscar').click())
  await until(() => expect(button('Elegir')).toBeDefined()); act(() => button('Elegir').click())
  set(field('Cargo'), 'delegado_regional'); set(field('Desde'), '2026-12-30'); set(field('Motivo'), 'Designación de prueba')
  set(field('Referencia'), 'Decreto 1'); set(field('Fecha del respaldo'), '2026-12-30'); set(field('Autoridad'), 'Gran Maestra')
  await act(async () => button('Registrar cargo').click())
  await until(() => expect(host.querySelector('section[aria-labelledby=delegations-title] h3 + ul')?.textContent).toContain('Hermano Demo Dos'))
  await act(async () => button('Cerrar').click()); await act(async () => button('Confirmar cierre').click())
  await until(() => expect(host.textContent).toContain('Cargo cerrado.'))
  act(() => root.unmount()); host.remove()
})
