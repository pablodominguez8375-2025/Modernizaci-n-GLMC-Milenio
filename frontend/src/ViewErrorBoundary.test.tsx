// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, expect, it, vi } from 'vitest'
import ViewErrorBoundary, { isStaleBundleError } from './ViewErrorBoundary'

;(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true
let root: Root | null = null
afterEach(() => { act(() => root?.unmount()); document.body.innerHTML = ''; root = null })

function Broken({ message }: { message: string }): never { throw new Error(message) }

it('muestra un mensaje con opciones en vez de dejar la pantalla en blanco', async () => {
  vi.spyOn(console, 'error').mockImplementation(() => {})
  const host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host)
  await act(async () => { root!.render(<ViewErrorBoundary onGoHome={() => {}}><Broken message="boom" /></ViewErrorBoundary>) })
  expect(host.textContent).toContain('No pudimos mostrar esta pantalla')
  expect(host.textContent).toContain('Recargar')
  expect(host.textContent).toContain('Volver al inicio')
  expect(host.textContent).toContain('boom')
})

it('explica la actualización cuando el archivo de la pantalla ya no existe', async () => {
  vi.spyOn(console, 'error').mockImplementation(() => {})
  const message = 'Failed to fetch dynamically imported module: https://x/assets/MemberDirectoryPage-abc.js'
  expect(isStaleBundleError(new Error(message))).toBe(true)
  expect(isStaleBundleError(new Error('otro'))).toBe(false)
  const host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host)
  await act(async () => { root!.render(<ViewErrorBoundary><Broken message={message} /></ViewErrorBoundary>) })
  expect(host.textContent).toContain('La plataforma se actualizó')
})

it('se recupera al cambiar de pantalla', async () => {
  vi.spyOn(console, 'error').mockImplementation(() => {})
  const host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host)
  await act(async () => { root!.render(<ViewErrorBoundary resetKey="a"><Broken message="boom" /></ViewErrorBoundary>) })
  await act(async () => { root!.render(<ViewErrorBoundary resetKey="b"><p>Pantalla sana</p></ViewErrorBoundary>) })
  expect(host.textContent).toContain('Pantalla sana')
})
