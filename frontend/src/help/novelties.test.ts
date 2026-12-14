import { describe, expect, it } from 'vitest'
import { helpGuides, type HelpAccess, type HelpGuide } from './helpGuides'
import { noveltiesFor } from './novelties'

const none: HelpAccess = { everyone: false, member: false, calendar: false, notifications: false, lodgeSecretariat: false, grandSecretariat: false, systemAdmin: false, supportView: false, library: false, regimen: false, calendarPublish: false, inventory: false }
const g = (id: string, needs: HelpGuide['needs'], novelty?: string): HelpGuide => ({ id, topic: 'Sistema', title: id, summary: id, needs, steps: ['x'], novelty })
const guides = [g('a', 'systemAdmin', '2026-12-10'), g('b', 'member', '2026-12-05'), g('c', 'member'), g('d', 'member', '2026-09-01'), g('e', 'member', '2027-01-01')]

describe('Novedades de funciones nuevas', () => {
  it('muestra solo las novedades de los menús que la persona puede usar', () => {
    expect(noveltiesFor({ ...none, member: true }, false, new Set(), '2026-12-11', guides).map(x => x.id)).toEqual(['b'])
  })
  it('administradores, Máster y superusuarios ven todas, la más nueva primero', () => {
    expect(noveltiesFor(none, true, new Set(), '2026-12-11', guides).map(x => x.id)).toEqual(['a', 'b'])
  })
  it('oculta las ya vistas, las sin fecha (correcciones), las antiguas y las futuras', () => {
    expect(noveltiesFor(none, true, new Set(['a']), '2026-12-11', guides).map(x => x.id)).toEqual(['b'])
  })
  it('las novedades reales tienen fecha válida y pertenecen a una guía del Centro de ayuda', () => {
    for (const guide of helpGuides.filter(x => x.novelty)) expect(guide.novelty).toMatch(/^\d{4}-\d{2}-\d{2}$/)
    expect(helpGuides.filter(x => x.novelty).length).toBeGreaterThan(0)
  })
})
