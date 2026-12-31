import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'

const app = readFileSync('src/App.tsx', 'utf8')
const page = readFileSync('src/PrivacyPage.tsx', 'utf8')

describe('Privacidad y mis datos (Ley 21.719)', () => {
  it('es una opción de Mi espacio abierta a todos los perfiles', () => {
    expect(app).toContain("label=\"Privacidad y mis datos\" allowed")
    expect(app).toContain("view === 'privacy' && <PrivacyPage")
  })
  it('explica los cinco derechos y no usa formularios abiertos', () => {
    for (const title of ['Saber qué datos tenemos', 'Corregir un dato', 'Pedir que se elimine', 'Oponerse o limitar su uso', 'Llevar sus datos consigo']) expect(page).toContain(title)
    expect(page).not.toContain('<form')
  })
  it('muestra el correo de contacto configurable en Parámetros del sistema', () => {
    expect(page).toContain('contactEmail')
    expect(readFileSync('src/api/pmgmApi.ts', 'utf8')).toContain("code:'system.privacy.contact_email'")
  })
  it('permite al Hermano descargar sus datos (portabilidad) sin pasar por correo', async () => {
    expect(page).toContain('Descargar mis datos')
    expect(app).toContain('onDownloadMyData')
    const { MembershipApiClient } = await import('./api/membershipApi')
    const { blob, fileName } = await new MembershipApiClient({ useMocks: true }).downloadMyData()
    expect(fileName).toMatch(/^mis-datos-GLMCH.*\.json$/)
    const data = JSON.parse(await blob.text())
    expect(data.formato).toBe('glmch-portabilidad-v1')
    expect(JSON.stringify(data)).not.toMatch(/\d{1,2}\.\d{3}\.\d{3}-[\dkK]/)
  })
})
