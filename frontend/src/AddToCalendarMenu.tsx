import type { CalendarEvent } from './api/calendarApi'
import { canAddToCalendar, downloadIcs, googleCalendarUrl, outlookCalendarUrl } from './calendarExport'

/** Cargado de forma diferida desde CalendarPage: no pesa en el presupuesto inicial. */
export default function AddToCalendarMenu({ event }: { event: CalendarEvent }) {
  if (!canAddToCalendar(event)) return null
  return <details className="add-to-calendar">
    <summary>Agregar a mi calendario</summary>
    <div role="group" aria-label={`Agregar «${event.title}» a mi calendario`}>
      <a href={googleCalendarUrl(event)} target="_blank" rel="noopener noreferrer">Google Calendar</a>
      <a href={outlookCalendarUrl(event, 'live')} target="_blank" rel="noopener noreferrer">Outlook.com</a>
      <a href={outlookCalendarUrl(event, 'office')} target="_blank" rel="noopener noreferrer">Outlook (Microsoft 365)</a>
      <button type="button" onClick={() => downloadIcs(event)}>Descargar archivo .ics</button>
      <small>Google y Outlook reciben el título, la fecha y el lugar sólo al pulsar. El archivo .ics no sale de su equipo.</small>
    </div>
  </details>
}
