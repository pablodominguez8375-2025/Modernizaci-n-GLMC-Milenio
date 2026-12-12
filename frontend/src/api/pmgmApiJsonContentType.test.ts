import { afterEach, describe, expect, it, vi } from 'vitest'
import { PmgmApiClient } from './pmgmApi'

afterEach(() => vi.restoreAllMocks())

describe('PmgmApiClient JSON bodies', () => {
  it('sends Content-Type application/json when resetting account access (was 415)', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({ subject: 's', name: 'n', modality: 'temporary' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = new PmgmApiClient({ baseUrl: '', getAccessToken: async () => 'token-test' })

    await client.resetUserAccountAccess('00000000-0000-4000-8000-000000000001', { modality: 'temporary', reason: 'para pruebas de usuarios' })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('/api/system/user-accounts/00000000-0000-4000-8000-000000000001/password-recovery')
    expect(new Headers(init?.headers).get('Content-Type')).toBe('application/json')
  })

  it('posts the superuser email change to change-email as JSON', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({ subject: 's', name: 'n', email: 'a@b.cl' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = new PmgmApiClient({ baseUrl: '', getAccessToken: async () => 'token-test' })

    await client.changeSuperuserAccountEmail('00000000-0000-4000-8000-000000000002', { email: 'a@b.cl', reason: 'correo duplicado con su ficha' })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('/api/system/user-accounts/00000000-0000-4000-8000-000000000002/change-email')
    expect(init?.method).toBe('POST')
    expect(JSON.parse(String(init?.body))).toEqual({ email: 'a@b.cl', reason: 'correo duplicado con su ficha' })
  })

  it('posts the own-email change to /api/session/my-email as JSON', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({ email: 'a@b.cl' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = new PmgmApiClient({ baseUrl: '', getAccessToken: async () => 'token-test' })
    await client.changeOwnEmail('a@b.cl')
    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('/api/session/my-email')
    expect(JSON.parse(String(init?.body))).toEqual({ email: 'a@b.cl' })
  })

  it('keeps an explicit Content-Type untouched', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({ status: 'ok' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = new PmgmApiClient({ baseUrl: '', getAccessToken: async () => 'token-test' })

    await client.grantSupportCorrection({} as never)

    expect(new Headers(fetchMock.mock.calls[0][1]?.headers).get('Content-Type')).toBe('application/json')
  })
})
