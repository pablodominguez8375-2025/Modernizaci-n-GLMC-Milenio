import { describe, expect, it } from 'vitest'
import { CITY_TAKEN, DelegationsDemo, INITIAL_DELEGATIONS, NAME_INVALID, NAME_TAKEN, TOO_MANY, UNKNOWN_DELEGATION, cleanCities, normalizeKey } from './delegations'

describe('Delegaciones', () => {
  it('parte con las seis Delegaciones actuales, sin ciudades', () => {
    const d = new DelegationsDemo().list()
    expect(d.map(x => x.name)).toEqual([...INITIAL_DELEGATIONS].sort((a, b) => a.localeCompare(b, 'es')))
    expect(d.every(x => x.cities.length === 0)).toBe(true)
  })
  it('normaliza sin tildes ni mayúsculas y limpia repetidas', () => {
    expect(normalizeKey('  Ñuble   y Bío Bío ')).toBe('nuble y bio bio')
    expect(cleanCities(['Concepción', 'concepcion', ' ', 'Temuco']).cities).toEqual(['Concepción', 'Temuco'])
    expect(cleanCities(Array.from({ length: 61 }, (_, i) => `Ciudad ${i}`)).error).toBe(TOO_MANY)
  })
  it('crea, edita y da de baja con las mismas reglas del servidor', () => {
    const demo = new DelegationsDemo()
    const maule = demo.list().find(x => x.name === 'Maule')!
    demo.update(maule.id, { name: 'Maule', cities: ['Talca', 'Curicó'] })
    expect(() => demo.create({ name: 'ab', cities: [] })).toThrow(NAME_INVALID)
    expect(() => demo.create({ name: 'MAULE', cities: [] })).toThrow(NAME_TAKEN)
    expect(() => demo.create({ name: 'Centro', cities: ['talca'] })).toThrow(CITY_TAKEN)
    const centro = demo.create({ name: 'Centro', cities: ['Santiago'] })
    demo.retire(centro.id)
    expect(demo.list().some(x => x.id === centro.id)).toBe(false)
    expect(demo.create({ name: 'Centro', cities: ['Santiago'] }).cities).toEqual(['Santiago'])
  })
  it('dar de baja libera las ciudades y asignar exige Delegaciones vigentes', () => {
    const demo = new DelegationsDemo()
    const a = demo.create({ name: 'Zona Sur', cities: ['Osorno'] })
    expect(demo.cities().length).toBeGreaterThan(0)
    expect(() => demo.setDelegations('cargo-1', ['no-existe'])).toThrow(UNKNOWN_DELEGATION)
    expect(demo.setDelegations('cargo-1', [a.id, a.id])).toEqual([a.id])
    demo.retire(a.id)
    expect(demo.create({ name: 'Otra Zona', cities: ['Osorno'] }).cities).toEqual(['Osorno'])
  })
})
