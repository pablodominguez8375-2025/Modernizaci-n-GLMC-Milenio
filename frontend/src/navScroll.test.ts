import { describe, expect, it } from 'vitest'
import { hasMoreBelow, sidebarScrollDelta } from './navGroups'

describe('menú lateral con scroll propio', () => {
  const nav = { top: 72, bottom: 872 }

  it('no desplaza el menú si la opción activa ya está a la vista', () => {
    expect(sidebarScrollDelta(nav, { top: 300, bottom: 344 })).toBe(0)
  })

  it('sube el menú hasta dejar visible una opción activa que quedó abajo', () => {
    const delta = sidebarScrollDelta(nav, { top: 900, bottom: 944 })
    expect(delta).toBeGreaterThan(0)
    expect(944 - delta).toBeLessThanOrEqual(nav.bottom - 48)
  })

  it('baja el menú hasta dejar visible una opción activa que quedó arriba', () => {
    const delta = sidebarScrollDelta(nav, { top: 20, bottom: 64 })
    expect(delta).toBeLessThan(0)
    expect(20 - delta).toBeGreaterThanOrEqual(nav.top)
  })

  it('avisa que hay más opciones abajo solo mientras queden ocultas', () => {
    expect(hasMoreBelow(0, 800, 1400)).toBe(true)
    expect(hasMoreBelow(600, 800, 1400)).toBe(false)
    expect(hasMoreBelow(0, 800, 800)).toBe(false)
  })
})
