// @vitest-environment jsdom
import { createRoot, type Root } from 'react-dom/client'
import { act } from 'react'
import { afterEach, describe, expect, it } from 'vitest'
import PublishActivityPanel from './PublishActivityPanel'
import { createDefaultCalendarApiClient } from './api/calendarApi'

;(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true

const organizations = [{ id: 'taller-1', label: 'Taller Uno N° 1' }, { id: 'taller-2', label: 'Taller Dos N° 2' }]
let root: Root | null = null
let host: HTMLElement | null = null

async function render(allowOrder: boolean, allowLodges: boolean) {
  host = document.createElement('div')
  document.body.append(host)
  root = createRoot(host)
  await act(async () => { root!.render(<PublishActivityPanel calendarApi={createDefaultCalendarApiClient()} organizations={organizations} allowOrder={allowOrder} allowLodges={allowLodges} onPublished={() => undefined} />) })
  return Array.from(host.querySelectorAll('select')[0].options).map(option => option.textContent)
}

afterEach(async () => { await act(async () => { root?.unmount() }); host?.remove(); root = null; host = null })

describe('PublishActivityPanel según el perfil', () => {
  it('Comunicaciones solo puede publicar para toda la Obediencia', async () => {
    expect(await render(true, false)).toEqual(['Toda la Obediencia'])
  })
  it('la Secretaría de Taller solo ve Talleres, nunca la Obediencia', async () => {
    expect(await render(false, true)).toEqual(['Taller Uno N° 1', 'Taller Dos N° 2'])
  })
  it('Gran Secretaría ve ambas opciones', async () => {
    expect(await render(true, true)).toEqual(['Toda la Obediencia', 'Taller Uno N° 1', 'Taller Dos N° 2'])
  })
})
