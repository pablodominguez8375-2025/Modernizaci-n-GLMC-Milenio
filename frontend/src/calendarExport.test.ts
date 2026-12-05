import { describe, expect, it } from 'vitest'
import type { CalendarEvent } from './api/calendarApi'
import { santiagoLocalToUtcIso, buildEventIcs, canAddToCalendar, escapeIcs, foldIcsLine, googleCalendarUrl, icsFileName, isAllDay, outlookCalendarUrl } from './calendarExport'

const base: CalendarEvent = {
  id: '11111111-2222-3333-4444-555555555555', title: 'Taller DAM, aprendices; sesión', eventType: 'activity',
  startsAtUtc: '2026-12-12T22:00:00Z', endsAtUtc: '2026-12-13T00:00:00Z', timeZoneId: 'America/Santiago',
  locationDisplay: 'Templo Central', spaceId: null, organizationId: null, visibility: 'members', status: 'confirmed',
  sourceModule: null, sourceEntityType: null, sourceEntityId: null, responsibleSubject: null, isMasked: false, grade: 'apprentice',
}

describe('exportación de una actividad al calendario personal', () => {
  it('genera un .ics válido con UID estable, UTC, escape y CRLF', () => {
    const ics = buildEventIcs(base, new Date('2026-12-05T20:00:00Z'))
    expect(ics.startsWith('BEGIN:VCALENDAR\r\n')).toBe(true)
    expect(ics.endsWith('END:VCALENDAR\r\n')).toBe(true)
    expect(ics).toContain('UID:11111111222233334444555555555555@pmgm')
    expect(ics).toContain('DTSTART:20261212T220000Z')
    expect(ics).toContain('DTEND:20261213T000000Z')
    expect(ics).toContain('SUMMARY:Taller DAM\\, aprendices\; sesión')
    expect(ics).toContain('LOCATION:Templo Central')
    expect(ics).toContain('STATUS:CONFIRMED')
    expect(ics).not.toMatch(/[^\r]\n/)
  })
  it('la última importación gana: SEQUENCE crece con el tiempo', () => {
    const a = /SEQUENCE:(\d+)/.exec(buildEventIcs(base, new Date('2026-12-05T20:00:00Z')))![1]
    const b = /SEQUENCE:(\d+)/.exec(buildEventIcs(base, new Date('2026-12-05T20:01:00Z')))![1]
    expect(Number(b)).toBeGreaterThan(Number(a))
  })
  it('detecta actividad de todo el día y usa fechas sin hora', () => {
    const allDay = { ...base, startsAtUtc: '2026-12-12T03:00:00Z', endsAtUtc: '2026-12-13T03:00:00Z' }
    expect(isAllDay(allDay)).toBe(true)
    const ics = buildEventIcs(allDay)
    expect(ics).toContain('DTSTART;VALUE=DATE:20261212')
    expect(ics).toContain('DTEND;VALUE=DATE:20261213')
    expect(outlookCalendarUrl(allDay, 'live')).toContain('allday=true')
  })
  it('pliega líneas largas a 75 octetos sin partir caracteres', () => {
    const folded = foldIcsLine('SUMMARY:' + 'ñ'.repeat(80))
    for (const line of folded.split('\r\n')) expect(new TextEncoder().encode(line).length).toBeLessThanOrEqual(75)
    expect(folded.replace(/\r\n /g, '')).toBe('SUMMARY:' + 'ñ'.repeat(80))
  })
  it('arma enlaces de Google y Outlook con sólo título, fecha y lugar', () => {
    const g = new URL(googleCalendarUrl(base))
    expect(g.origin + g.pathname).toBe('https://calendar.google.com/calendar/render')
    expect(g.searchParams.get('dates')).toBe('20261212T220000Z/20261213T000000Z')
    expect(g.searchParams.get('text')).toBe(base.title)
    const live = new URL(outlookCalendarUrl(base, 'live'))
    expect(live.host).toBe('outlook.live.com')
    expect(live.searchParams.get('startdt')).toBe('2026-12-12T22:00:00.000Z')
    expect(new URL(outlookCalendarUrl(base, 'office')).host).toBe('outlook.office.com')
    expect([...g.searchParams.keys()].sort()).toEqual(['action', 'ctz', 'dates', 'location', 'text'])
  })
  it('no ofrece exportar actividades protegidas, canceladas o en borrador', () => {
    expect(canAddToCalendar(base)).toBe(true)
    expect(canAddToCalendar({ ...base, isMasked: true })).toBe(false)
    expect(canAddToCalendar({ ...base, status: 'cancelled' })).toBe(false)
    expect(canAddToCalendar({ ...base, status: 'draft' })).toBe(false)
  })
  it('escapa y nombra el archivo', () => {
    expect(escapeIcs('a\\b;c,d\ne')).toBe('a\\\\b\;c\\,d\\ne')
    expect(icsFileName({ title: 'Sesión DAM — Aprendices' })).toBe('sesion-dam-aprendices.ics')
  })

  it('convierte horario de Santiago a UTC con verano y invierno', () => {
    expect(santiagoLocalToUtcIso('2026-12-12', '19:00')).toBe('2026-12-12T22:00:00.000Z')
    expect(santiagoLocalToUtcIso('2026-07-10', '19:00')).toBe('2026-07-10T23:00:00.000Z')
  })
})
