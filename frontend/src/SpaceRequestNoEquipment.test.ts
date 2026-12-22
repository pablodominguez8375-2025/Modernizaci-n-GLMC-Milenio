import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'

/** PO 22-12-2026: los equipos del templo están descartados; el formulario de la Secretaría no los pide. */
describe('solicitud de templo o sala sin equipos', () => {
  const source = readFileSync('src/SpaceRequestPanels.tsx', 'utf8')
  it('no muestra «Equipos que necesita» ni «Responsable de los equipos»', () => {
    expect(source).not.toContain('Equipos que necesita')
    expect(source).not.toContain('Responsable de los equipos')
  })
  it('envía los campos de equipos vacíos', () => {
    expect(source).toContain('equipmentRequest: null')
    expect(source).toContain('equipmentResponsible: null')
  })
})
