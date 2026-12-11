import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'

describe('Configuración inicial: paquete por defecto', () => {
  const page = readFileSync('src/BootstrapPage.tsx', 'utf8')
  it('propone el Taller 00 - Soporte y no Libertad Nº 23', () => {
    expect(page).toContain("name: 'Taller 00 - Soporte', number: '00'")
    expect(page).not.toContain('Libertad Nº 23')
    expect(page).toContain("packageKey: 'glmch-pilot-v2'")
  })
})
