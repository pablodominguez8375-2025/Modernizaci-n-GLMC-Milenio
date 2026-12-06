import type { CalendarEvent } from './api/calendarApi'

/** Exportación de UNA actividad ya visible para la persona (el servidor filtró por grado/ámbito). Sin red. */
const TZ = 'America/Santiago'

export function canAddToCalendar(event: Pick<CalendarEvent, 'isMasked' | 'status'>) {
  return !event.isMasked && event.status !== 'cancelled' && event.status !== 'draft'
}

function localParts(iso: string) {
  const values: Record<string, string> = {}
  for (const part of new Intl.DateTimeFormat('en-CA', { year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', hour12: false, timeZone: TZ }).formatToParts(new Date(iso))) values[part.type] = part.value
  if (values.hour === '24') values.hour = '00'
  return values
}
function utcStamp(iso: string) { return new Date(iso).toISOString().replace(/[-:]/g, '').replace(/\.\d{3}Z$/, 'Z') }
function dateOnly(iso: string) { const p = localParts(iso); return `${p.year}${p.month}${p.day}` }
export function isAllDay(event: Pick<CalendarEvent, 'startsAtUtc' | 'endsAtUtc'>) {
  const s = localParts(event.startsAtUtc); const e = localParts(event.endsAtUtc)
  return s.hour === '00' && s.minute === '00' && e.hour === '00' && e.minute === '00' && dateOnly(event.endsAtUtc) > dateOnly(event.startsAtUtc)
}
function range(event: CalendarEvent) {
  return isAllDay(event)
    ? { allDay: true, start: dateOnly(event.startsAtUtc), end: dateOnly(event.endsAtUtc) }
    : { allDay: false, start: utcStamp(event.startsAtUtc), end: utcStamp(event.endsAtUtc) }
}

export function escapeIcs(value: string) {
  return value.replace(/\\/g, '\\\\').replace(/;/g, '\;').replace(/,/g, '\\,').replace(/\r?\n/g, '\\n')
}
/** RFC 5545: líneas de máximo 75 octetos, continuación con CRLF + espacio, sin partir caracteres multibyte. */
export function foldIcsLine(line: string) {
  const encoder = new TextEncoder()
  const out: string[] = []
  let current = ''
  let size = 0
  for (const char of line) {
    const bytes = encoder.encode(char).length
    const limit = out.length === 0 ? 75 : 74
    if (size + bytes > limit) { out.push(current); current = ''; size = 0 }
    current += char; size += bytes
  }
  out.push(current)
  return out.join('\r\n ')
}

export function buildEventIcs(event: CalendarEvent, now = new Date()) {
  const r = range(event)
  const lines = [
    'BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//Gran Logia Mixta de Chile//Proyecto Milenio//ES', 'CALSCALE:GREGORIAN', 'METHOD:PUBLISH',
    'BEGIN:VEVENT',
    `UID:${event.id.replace(/-/g, '')}@pmgm`, // mismo UID que la exportación por rango: reimportar actualiza, no duplica
    `DTSTAMP:${utcStamp(now.toISOString())}`,
    `SEQUENCE:${Math.floor(now.getTime() / 60000)}`, // creciente: la última importación gana
    r.allDay ? `DTSTART;VALUE=DATE:${r.start}` : `DTSTART:${r.start}`,
    r.allDay ? `DTEND;VALUE=DATE:${r.end}` : `DTEND:${r.end}`,
    `SUMMARY:${escapeIcs(event.title)}`,
  ]
  if (event.locationDisplay?.trim()) lines.push(`LOCATION:${escapeIcs(event.locationDisplay.trim())}`)
  lines.push(`STATUS:${event.status === 'confirmed' || event.status === 'completed' ? 'CONFIRMED' : 'TENTATIVE'}`, 'END:VEVENT', 'END:VCALENDAR')
  return lines.map(foldIcsLine).join('\r\n') + '\r\n'
}

export function googleCalendarUrl(event: CalendarEvent) {
  const r = range(event)
  const url = new URL('https://calendar.google.com/calendar/render')
  url.searchParams.set('action', 'TEMPLATE')
  url.searchParams.set('text', event.title)
  url.searchParams.set('dates', `${r.start}/${r.end}`)
  if (!r.allDay) url.searchParams.set('ctz', TZ)
  if (event.locationDisplay?.trim()) url.searchParams.set('location', event.locationDisplay.trim())
  return url.toString()
}

export type OutlookFlavor = 'live' | 'office'
export function outlookCalendarUrl(event: CalendarEvent, flavor: OutlookFlavor) {
  const url = new URL(`https://outlook.${flavor === 'live' ? 'live' : 'office'}.com/calendar/0/deeplink/compose`)
  url.searchParams.set('path', '/calendar/action/compose')
  url.searchParams.set('rru', 'addevent')
  url.searchParams.set('subject', event.title)
  const allDay = isAllDay(event)
  url.searchParams.set('startdt', allDay ? new Date(event.startsAtUtc).toISOString().slice(0, 10) : new Date(event.startsAtUtc).toISOString())
  url.searchParams.set('enddt', allDay ? new Date(event.endsAtUtc).toISOString().slice(0, 10) : new Date(event.endsAtUtc).toISOString())
  if (allDay) url.searchParams.set('allday', 'true')
  if (event.locationDisplay?.trim()) url.searchParams.set('location', event.locationDisplay.trim())
  return url.toString()
}

export function icsFileName(event: Pick<CalendarEvent, 'title'>) {
  const slug = event.title.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '').slice(0, 60)
  return `${slug || 'actividad'}.ics`
}

export function downloadIcs(event: CalendarEvent) {
  const blob = new Blob([buildEventIcs(event)], { type: 'text/calendar;charset=utf-8' })
  const href = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = href
  anchor.download = icsFileName(event)
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(href), 1000)
}

/** Hora ingresada en horario institucional (America/Santiago) a instante UTC, sin depender de la zona del navegador. */
export function santiagoLocalToUtcIso(date: string, time: string) {
  const asUtc = Date.parse(`${date}T${time}:00Z`)
  let guess = asUtc
  for (let i = 0; i < 3; i++) {
    const p = localParts(new Date(guess).toISOString())
    const shown = Date.parse(`${p.year}-${p.month}-${p.day}T${p.hour}:${p.minute}:00Z`)
    guess += asUtc - shown
  }
  return new Date(guess).toISOString()
}
