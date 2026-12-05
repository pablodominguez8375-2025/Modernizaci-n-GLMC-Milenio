import { useState } from 'react'
import type { CalendarApiClient, CalendarEvent } from './api/calendarApi'
import AddToCalendarMenu from './AddToCalendarMenu'

/** Cargado de forma diferida. Trae la actividad sólo al pulsar; el servidor decide si la persona puede verla. */
export default function NotificationCalendarAction({ calendarApi, eventId }: { calendarApi: CalendarApiClient; eventId: string }) {
  const [event, setEvent] = useState<CalendarEvent | null>(null)
  const [state, setState] = useState<'idle' | 'loading' | 'error'>('idle')
  if (event) return <AddToCalendarMenu event={event} />
  return <>
    <button type="button" className="secondary-button" disabled={state === 'loading'} onClick={() => {
      setState('loading')
      calendarApi.getEvent(eventId).then(found => setEvent(found)).catch(() => setState('error'))
    }}>{state === 'loading' ? 'Buscando actividad…' : 'Agregar a mi calendario'}</button>
    {state === 'error' && <small role="alert">No fue posible obtener la actividad. Puede que ya no esté disponible para su perfil.</small>}
  </>
}
