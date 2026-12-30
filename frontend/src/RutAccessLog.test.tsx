import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import RutAccessLog from './RutAccessLog'
import { MembershipApiClient } from './api/membershipApi'

describe('Quién ha visto mi RUT', () => {
  it('ofrece la consulta con un botón claro', () => {
    expect(renderToStaticMarkup(<RutAccessLog load={async () => []} />)).toContain('¿Quién ha visto mi RUT?')
  })
  it('la demo entrega quién, cuándo y el motivo de catálogo, sin el RUT', async () => {
    const api = new MembershipApiClient({ useMocks: true })
    const items = await api.getMyRutAccess()
    expect(items.length).toBeGreaterThan(0)
    expect(items.every(x => x.actor && x.reason && x.occurredAtUtc)).toBe(true)
    expect(JSON.stringify(items)).not.toMatch(/\d{1,2}\.\d{3}\.\d{3}-[\dkK]/)
  })
})
