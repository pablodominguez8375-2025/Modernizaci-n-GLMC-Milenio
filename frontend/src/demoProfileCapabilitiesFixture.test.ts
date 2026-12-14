import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { expect, it } from 'vitest'
import { demoProfiles, type DemoProfileKey } from './demoProfiles'

/**
 * La demo aprobada es la definición de lo que cada perfil ve. El mismo archivo lo lee el test del backend
 * (`DemoProfileParityTests`): si cambia la demo hay que actualizar el archivo, y el backend debe seguirla.
 */
const fixturePath = fileURLToPath(new URL('../../backend/tests/PMGM.Api.Tests/Authorization/demo-profile-capabilities.json', import.meta.url))

it('el archivo de paridad coincide con las capacidades de cada perfil de la demo', () => {
  const fixture = JSON.parse(readFileSync(fixturePath, 'utf8')) as Record<string, { supportProfile: string; capabilities: Record<string, boolean> }>
  for (const [key, entry] of Object.entries(fixture)) {
    const demo = demoProfiles[key as DemoProfileKey]
    expect(demo, `perfil de demo ${key}`).toBeDefined()
    const actual = Object.fromEntries(Object.entries(demo.capabilities as unknown as Record<string, unknown>).map(([name, value]) => [name, Boolean(value)]).sort(([a], [b]) => String(a).localeCompare(String(b), 'en')))
    const expected = Object.fromEntries(Object.entries(entry.capabilities).sort(([a], [b]) => a.localeCompare(b, 'en')))
    expect(actual, `capacidades del perfil ${key}`).toEqual(expected)
  }
})
