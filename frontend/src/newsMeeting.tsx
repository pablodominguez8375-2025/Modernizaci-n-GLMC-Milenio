import type { MuseumEntry } from './api/pmgmApi'
import type { CalendarEvent } from './api/calendarApi'
import './calendar.css'
import AddToCalendarMenu from './AddToCalendarMenu'
import { santiagoLocalToUtcIso } from './calendarExport'

const TZ = 'America/Santiago'
type Meeting = Pick<MuseumEntry, 'meetingStartsAtUtc' | 'meetingEndsAtUtc' | 'meetingPlace'>

/** Campos del formulario: la fecha es opcional; sin fecha, el evento queda «por confirmar» y no pasa a la Agenda. */
export interface MeetingDraft { on: boolean; date: string; start: string; end: string; place: string }
export const noMeeting: MeetingDraft = { on: false, date: '', start: '', end: '', place: '' }

const datePart = (iso: string) => new Intl.DateTimeFormat('en-CA', { year: 'numeric', month: '2-digit', day: '2-digit', timeZone: TZ }).format(new Date(iso))
const timePart = (iso: string) => new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', timeZone: TZ }).format(new Date(iso))

export function meetingDraftOf(e: Meeting): MeetingDraft {
  if (!e.meetingStartsAtUtc && !e.meetingPlace) return noMeeting
  return { on: true, date: e.meetingStartsAtUtc ? datePart(e.meetingStartsAtUtc) : '', start: e.meetingStartsAtUtc ? timePart(e.meetingStartsAtUtc) : '', end: e.meetingEndsAtUtc ? timePart(e.meetingEndsAtUtc) : '', place: e.meetingPlace ?? '' }
}

/** Motivo por el que no se puede guardar, o null. */
export function meetingProblem(m: MeetingDraft): string | null {
  if (!m.on) return null
  if (!m.date) return m.start || m.end ? 'Indique la fecha del evento o borre las horas.' : m.place.trim() ? null : 'Escriba al menos el lugar o la fecha del evento, o desmarque «Es un evento presencial».'
  if (!m.start || !m.end) return 'Indique la hora de inicio y la hora de término del evento.'
  return m.end <= m.start ? 'La hora de término del evento debe ser posterior a la de inicio.' : null
}

export function meetingInput(m: MeetingDraft): Meeting {
  const dated = m.on && m.date && m.start && m.end
  return { meetingStartsAtUtc: dated ? santiagoLocalToUtcIso(m.date, m.start) : null, meetingEndsAtUtc: dated ? santiagoLocalToUtcIso(m.date, m.end) : null, meetingPlace: m.on ? m.place.trim() || null : null }
}

export function meetingLabel(e: Meeting): string {
  if (!e.meetingStartsAtUtc || !e.meetingEndsAtUtc) return e.meetingPlace ? 'Fecha por confirmar' : ''
  const day = new Intl.DateTimeFormat('es-CL', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric', timeZone: TZ }).format(new Date(e.meetingStartsAtUtc))
  return `${day.charAt(0).toUpperCase()}${day.slice(1)}, ${timePart(e.meetingStartsAtUtc)} a ${timePart(e.meetingEndsAtUtc)} h (hora de Chile)`
}

export function newsCalendarEvent(e: Meeting & Pick<MuseumEntry, 'id' | 'title' | 'minimumDegree'>): CalendarEvent | null {
  if (!e.meetingStartsAtUtc || !e.meetingEndsAtUtc) return null
  return { id: e.id, title: e.title, eventType: 'order_news_event', startsAtUtc: e.meetingStartsAtUtc, endsAtUtc: e.meetingEndsAtUtc, timeZoneId: TZ, locationDisplay: e.meetingPlace ?? null, spaceId: null, organizationId: null,
    visibility: 'institutional', status: 'confirmed', sourceModule: 'communications', sourceEntityType: 'order-news', sourceEntityId: e.id, responsibleSubject: null, isMasked: false, grade: e.minimumDegree === 3 ? 'master' : e.minimumDegree === 2 ? 'fellow_craft' : null }
}

/** Recuadro del evento dentro de la novedad; el botón de calendario solo aparece si hay fecha y el evento no ha terminado. */
export function NewsMeeting({ entry }: { entry: Meeting & Pick<MuseumEntry, 'id' | 'title' | 'minimumDegree'> }) {
  const label = meetingLabel(entry)
  if (!label) return null
  const event = newsCalendarEvent(entry)
  const past = event !== null && new Date(event.endsAtUtc).getTime() < Date.now()
  return <section className="news-meeting" aria-label="Evento presencial">
    <strong>{past ? 'Evento realizado' : 'Evento presencial'}</strong>
    <span>{label}</span>{entry.meetingPlace && <span>Lugar: {entry.meetingPlace}</span>}
    {event && !past && <AddToCalendarMenu event={event} />}
  </section>
}
