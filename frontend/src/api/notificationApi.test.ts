import { afterEach, describe, expect, it, vi } from 'vitest'
import { NotificationApiClient } from './notificationApi'

afterEach(() => vi.unstubAllGlobals())

it('uses bearer-only boundary for the personal inbox', async () => {
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify([])))
  vi.stubGlobal('fetch', fetch)
  await new NotificationApiClient({ getAccessToken: async () => 'notification-token' }).getMine({ unreadOnly: true, limit: 5 })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('/api/notifications/me?unreadOnly=true&limit=5')
  expect(options.headers.get('Authorization')).toBe('Bearer notification-token')
  expect(options).toMatchObject({ credentials: 'omit', cache: 'no-store', redirect: 'error' })
})

it('marks one notification as read using the dedicated endpoint', async () => {
  const fetch = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
  vi.stubGlobal('fetch', fetch)
  await new NotificationApiClient({ getAccessToken: async () => 'token' }).markRead('message-1')
  expect(fetch.mock.calls[0][0]).toBe('/api/notifications/message-1/read')
  expect(fetch.mock.calls[0][1].method).toBe('POST')
})

it('demo mode exposes a populated inbox and persists read state in-memory', async () => {
  const fetch = vi.fn()
  vi.stubGlobal('fetch', fetch)
  const client = new NotificationApiClient({ useMocks: true })
  const unreadBefore = await client.getMine({ unreadOnly: true })
  expect(unreadBefore.length).toBeGreaterThanOrEqual(3)
  expect(unreadBefore.some(item => item.mandatory)).toBe(true)
  await client.markRead(unreadBefore[0].id)
  const unreadAfter = await client.getMine({ unreadOnly: true })
  expect(unreadAfter.length).toBe(unreadBefore.length - 1)
  expect(fetch).not.toHaveBeenCalled()
})

it('demo mode includes the Gran Secretaría approval notice linked to published candidates', async () => {
  const client = new NotificationApiClient({ useMocks: true })
  const inbox = await client.getMine()
  const approval = inbox.find(item => item.typeCode === 'candidate.publication.approved')

  expect(approval).toBeDefined()
  expect(approval?.subject).toBe('Nueva insinuación publicada')
  expect(approval?.actionUrl).toBe('/candidates')
  expect(approval?.body).toContain('Gran Secretaría aprobó la ficha')
})

import { demoNoticeVisible, NotificationApiClient as DemoClient } from './notificationApi'
describe('Avisos de la demo según el perfil', () => {
  it('el hermano ve avisos de insinuaciones, agenda y documentos oficiales; no los de gestión ni administración', async () => {
    const client = new DemoClient({ useMocks: true })
    client.setMockProfile('brother')
    const types = (await client.getMine()).map(item => item.typeCode).sort()
    expect(types).toEqual(['calendar.activity.published', 'calendar.space.reserved', 'candidate.publication.approved', 'grandarchive.official.published'])
    expect((await client.getMine()).some(item => item.actionRequired || item.mandatory)).toBe(false)
  })
  it('los perfiles de gestión ven los avisos de gestión; solo el Administrador ve los de privacidad', () => {
    expect(demoNoticeVisible('initiation.approval.required', 'lodge')).toBe(true)
    expect(demoNoticeVisible('privacy.retention.review', 'lodge')).toBe(false)
    expect(demoNoticeVisible('privacy.retention.review', 'systemAdmin')).toBe(true)
  })

  it('el aviso de actividad publicada apunta a una actividad que el perfil Hermano puede ver en la demo', async () => {
    const { CalendarApiClient } = await import('./calendarApi')
    const client = new NotificationApiClient({ baseUrl: 'http://demo.invalid', useMocks: true })
    client.setMockProfile('brother')
    const notice = (await client.getMine()).find(item => item.typeCode === 'calendar.activity.published')
    expect(notice?.relatedResourceType).toBe('calendar_event')
    const calendar = new CalendarApiClient({ baseUrl: 'http://demo.invalid', useMocks: true })
    const event = await calendar.getEvent(notice!.relatedResourceId!)
    expect(event.grade).toBe('apprentice')
    await expect(calendar.getEvent('ffffffff-0000-0000-0000-000000000000')).rejects.toThrow()
  })
})
