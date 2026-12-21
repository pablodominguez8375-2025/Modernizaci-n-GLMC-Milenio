import { describe, expect, it } from 'vitest'
import { guideSearchEntries } from './guideSearch'
import { rankEntries } from './GlobalSearch'
import type { HelpAccess } from './help/helpGuides'

const base: HelpAccess = {
  everyone: true, member: true, calendar: true, notifications: true, lodgeSecretariat: false, grandSecretariat: false,
  systemAdmin: false, supportView: false, library: false, regimen: false, calendarPublish: false, inventory: false,
}

describe('buscador de funciones (guías en el buscador de arriba)', () => {
  it('una persona con acceso de administración encuentra «ver como hermano»', () => {
    const entries = guideSearchEntries({ ...base, systemAdmin: true }, () => undefined)
    const found = rankEntries(entries, 'ver como hermano')
    expect(found.map(e => e.id)).toContain('guide:ver-como-hermano')
  })

  it('no muestra funciones de cargos que la persona no tiene', () => {
    const entries = guideSearchEntries(base, () => undefined)
    expect(entries.map(e => e.id)).not.toContain('guide:ver-como-hermano')
    expect(rankEntries(entries, 'ver como hermano').map(e => e.id)).not.toContain('guide:ver-como-hermano')
  })

  it('sin tildes ni mayúsculas, y elegir un resultado abre esa guía', () => {
    const opened: string[] = []
    const entries = guideSearchEntries(base, id => opened.push(id))
    const found = rankEntries(entries, 'MIS PAGOS')
    expect(found.length).toBeGreaterThan(0)
    found[0].onSelect()
    expect(opened).toEqual([found[0].id.replace('guide:', '')])
  })

  it('cada resultado dice de qué tema de la ayuda viene', () => {
    const entries = guideSearchEntries(base, () => undefined)
    expect(entries.every(e => e.section.startsWith('Ayuda · '))).toBe(true)
  })
})
