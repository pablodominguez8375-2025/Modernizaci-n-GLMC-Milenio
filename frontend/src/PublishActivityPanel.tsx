import { useState } from 'react'
import type { CalendarApiClient, CalendarGrade, PublishActivityResult } from './api/calendarApi'
import { santiagoLocalToUtcIso } from './calendarExport'

type Option = { id: string; label: string }

const gradeOptions: Array<{ value: CalendarGrade; label: string }> = [
  { value: 'all', label: 'Todos los grados' },
  { value: 'apprentice', label: 'Aprendices y superiores' },
  { value: 'fellow_craft', label: 'Compañeros y superiores' },
  { value: 'master', label: 'Sólo Maestros' },
]


/** Cargado de forma diferida. El servidor decide quién puede publicar y quién recibe el aviso por grado. */
export default function PublishActivityPanel({ calendarApi, organizations, allowOrder = true, allowLodges = true, onPublished }: { calendarApi: CalendarApiClient; organizations: Option[]; allowOrder?: boolean; allowLodges?: boolean; onPublished: (result: PublishActivityResult) => void }) {
  // Comunicaciones publica solo para la Obediencia; la Secretaría de Taller solo para su Taller (el servidor lo vuelve a exigir).
  const lodgeOptions = allowLodges ? organizations : []
  const [title, setTitle] = useState('')
  const [date, setDate] = useState('')
  const [start, setStart] = useState('19:00')
  const [end, setEnd] = useState('21:00')
  const [place, setPlace] = useState('')
  const [scope, setScope] = useState(allowOrder ? '' : (lodgeOptions[0]?.id ?? ''))
  const [grade, setGrade] = useState<CalendarGrade>('all')
  const [notify, setNotify] = useState(true)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<{ kind: 'ok' | 'error'; text: string } | null>(null)
  const [retryEventId, setRetryEventId] = useState<string | null>(null)

  const valid = title.trim().length >= 3 && date !== '' && end > start

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (!valid || busy) return
    setBusy(true)
    setMessage(null)
    try {
      const result = await calendarApi.publishActivity({
        title, startsAtUtc: santiagoLocalToUtcIso(date, start), endsAtUtc: santiagoLocalToUtcIso(date, end), locationDisplay: place,
        organizationId: scope || null, grade, notifyMembers: notify,
      })
      const sent = result.announcement?.status === 'completed' ? result.announcement : null
      setRetryEventId(result.announcement?.status === 'failed' ? result.event.id : null)
      if (result.announcement?.status === 'failed') {
        setMessage({ kind: 'error', text: result.announcement.message ?? 'La actividad se publicó, pero el aviso no se completó.' })
        onPublished(result)
        return
      }
      setMessage({ kind: 'ok', text: sent ? `Actividad publicada. Se avisó a ${sent.queued ?? 0} hermano(s) que pueden verla según su grado${sent.alreadyNotified ? ` (${sent.alreadyNotified} ya tenían el aviso)` : ''}.` : 'Actividad publicada sin aviso.' })
      setTitle('')
      onPublished(result)
    } catch (reason) {
      setMessage({ kind: 'error', text: reason instanceof Error ? reason.message : 'No fue posible publicar la actividad.' })
    } finally {
      setBusy(false)
    }
  }

  return <form className="panel publish-activity" onSubmit={event => void submit(event)} aria-label="Publicar una actividad">
    <h2>Publicar actividad</h2>
    <div className="publish-activity-grid">
      <label><span>Título</span><input value={title} maxLength={200} onChange={event => setTitle(event.target.value)} required /></label>
      <label><span>Fecha</span><input type="date" value={date} onChange={event => setDate(event.target.value)} required /></label>
      <label><span>Desde</span><input type="time" value={start} onChange={event => setStart(event.target.value)} required /></label>
      <label><span>Hasta</span><input type="time" value={end} onChange={event => setEnd(event.target.value)} required /></label>
      <label><span>Lugar (opcional)</span><input value={place} maxLength={200} onChange={event => setPlace(event.target.value)} /></label>
      <label><span>Para</span><select value={scope} onChange={event => setScope(event.target.value)}>{allowOrder && <option value="">Toda la Obediencia</option>}{lodgeOptions.map(org => <option key={org.id} value={org.id}>{org.label}</option>)}</select></label>
      <label><span>Grado</span><select value={grade} onChange={event => setGrade(event.target.value as CalendarGrade)}>{gradeOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}</select></label>
    </div>
    <label className="publish-activity-notify"><input type="checkbox" checked={notify} onChange={event => setNotify(event.target.checked)} /> Avisar a los hermanos que pueden ver esta actividad según su grado</label>
    <p className="muted">El aviso llega sólo a la bandeja de la plataforma, a quienes tienen cuenta activa. Si más tarde cambia algo, puede avisar de nuevo sin duplicar.</p>
    <button type="submit" disabled={!valid || busy}>{busy ? 'Publicando…' : 'Publicar actividad'}</button>
    {message && <p role={message.kind === 'error' ? 'alert' : 'status'}>{message.text}</p>}
    {retryEventId && <button type="button" disabled={busy} onClick={() => {
      setBusy(true)
      calendarApi.announceActivity(retryEventId)
        .then(sent => { setRetryEventId(null); setMessage({ kind: 'ok', text: `Aviso completado: ${sent.queued} nuevo(s)${sent.alreadyNotified ? `, ${sent.alreadyNotified} ya lo tenían` : ''}.` }) })
        .catch(reason => setMessage({ kind: 'error', text: reason instanceof Error ? reason.message : 'No fue posible avisar de nuevo.' }))
        .finally(() => setBusy(false))
    }}>Avisar de nuevo</button>}
  </form>
}
