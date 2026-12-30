import { describe, expect, it } from 'vitest'
import { AUDIENCE_ROLES, audienceSummary, canSeeAudience, DEMO_PROFILE_ROLES, effectiveAudience } from './libraryAudience'
import { demoProfiles } from './demoProfiles'

describe('audiencia por cargo de la Biblioteca', () => {
  it('sin cargos la ven todos; con cargos solo quien los tiene, el Bibliotecario y el Venerable (cargos del Taller)', () => {
    expect(canSeeAudience([], [], false)).toBe(true)
    expect(canSeeAudience(['lodge_treasury'], ['lodge_treasury'], false)).toBe(true)
    expect(canSeeAudience(['lodge_treasury'], ['lodge_secretariat'], false)).toBe(false)
    expect(canSeeAudience(['lodge_treasury'], [], false)).toBe(false)
    expect(canSeeAudience(['lodge_treasury'], [], true)).toBe(true)
    expect(canSeeAudience(['lodge_treasury'], ['lodge_venerable'], false)).toBe(true)
    expect(canSeeAudience(['grand_treasury'], ['lodge_venerable'], false)).toBe(false)
  })
  it('la subcategoría hereda la audiencia de su categoría', () => {
    const all = [{ value: 'm', label: 'M', active: true, audience: ['lodge_treasury'] }, { value: 'h', label: 'H', parent: 'm', active: true }, { value: 'p', label: 'P', parent: 'm', active: true, audience: ['lodge_secretariat'] }]
    expect(effectiveAudience(all[1], all)).toEqual(['lodge_treasury'])
    expect(effectiveAudience(all[2], all)).toEqual(['lodge_secretariat'])
  })
  it('resume la audiencia con nombres de cargo', () => {
    expect(audienceSummary([])).toContain('Todos')
    expect(audienceSummary(['lodge_treasury', 'grand_master'])).toBe('Solo: Tesorería del Taller, Gran Maestría')
  })
  it('cada perfil de la demostración tiene sus cargos definidos y válidos', () => {
    for (const key of Object.keys(demoProfiles)) expect(DEMO_PROFILE_ROLES[key], key).toBeDefined()
    const valid = new Set(AUDIENCE_ROLES.map(r => r.value))
    for (const roles of Object.values(DEMO_PROFILE_ROLES)) for (const r of roles) expect(valid.has(r)).toBe(true)
  })
})
