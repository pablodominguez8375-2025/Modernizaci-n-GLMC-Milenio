import { useEffect, useMemo, useState } from 'react'
import type { LodgeApiClient, LodgeMeeting, LodgeMemberOption } from './api/lodgeApi'
import AttendanceReport from './AttendanceReport'
import type { AttendanceColumn, AttendanceMark, AttendanceRow } from './attendanceReport'

const MAX_MEETINGS = 40
const gradeLabel: Record<LodgeMeeting['grade'], string> = { apprentice: 'Aprendiz', fellowcraft: 'Compañero', master: 'Maestro', all: 'Todos' }

const shortDate = (iso: string) => new Intl.DateTimeFormat('es-CL', { day: '2-digit', month: '2-digit', timeZone: 'America/Santiago' }).format(new Date(iso))
const longDate = (iso: string) => new Intl.DateTimeFormat('es-CL', { dateStyle: 'short', timeZone: 'America/Santiago' }).format(new Date(iso))
const dayKey = (iso: string) => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date(iso))

/**
 * Reporte de asistencia por hermano del Taller (Secretaría). Lee la asistencia de cada Tenida realizada
 * del período elegido; no guarda nada ni agrega permisos: usa la misma lectura de asistencia que ya tiene el Taller.
 */
export default function AttendanceReportPanel({ lodgeApi, organizationName, members, meetings }: { lodgeApi: LodgeApiClient; organizationName: string; members: LodgeMemberOption[]; meetings: LodgeMeeting[] }) {
  const year = new Date().getFullYear()
  const [from, setFrom] = useState(`${year}-01-01`)
  const [to, setTo] = useState(dayKey(new Date().toISOString()))
  const held = useMemo(() => meetings
    .filter(item => (item.status === 'held' || item.status === 'closed') && dayKey(item.meetingDate) >= from && dayKey(item.meetingDate) <= to)
    .sort((a, b) => a.meetingDate.localeCompare(b.meetingDate)), [meetings, from, to])
  const limited = held.length > MAX_MEETINGS
  const selected = useMemo(() => held.slice(-MAX_MEETINGS), [held])
  const [marks, setMarks] = useState<{ key: string; byMeeting: Record<string, Map<string, AttendanceMark>> } | null>(null)
  const [error, setError] = useState('')
  const key = selected.map(item => item.id).join('|')

  useEffect(() => {
    let active = true
    Promise.all(selected.map(item => lodgeApi.getAttendance(item.id).then(response => {
      const map = new Map<string, AttendanceMark>()
      for (const record of response.items) if (record.attendanceType !== 'visitor') map.set(record.memberId, record.status)
      return [item.id, map] as const
    })))
      .then(entries => { if (active) { setMarks({ key, byMeeting: Object.fromEntries(entries) }); setError('') } })
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudo leer la asistencia.') })
    return () => { active = false }
  }, [lodgeApi, key, selected])

  const columns: AttendanceColumn[] = selected.map(item => ({ key: item.id, label: shortDate(item.meetingDate), sublabel: gradeLabel[item.grade] }))
  const rows: AttendanceRow[] = members.map(member => ({
    id: member.id, name: member.displayName,
    marks: Object.fromEntries(selected.map(item => [item.id, marks?.byMeeting[item.id]?.get(member.id)])),
  }))
  const ready = marks?.key === key
  return <section className="lodge-section attendance-report-panel">
    <div><p className="eyebrow">Reporte</p><h3>Asistencia a Tenidas por hermano</h3><small>Cada fila es un hermano del Taller y cada columna una Tenida realizada. Se imprime en carta horizontal.</small></div>
    <div className="lodge-form-grid">
      <label><span>Desde</span><input type="date" value={from} max={to} onChange={event => setFrom(event.target.value)} /></label>
      <label><span>Hasta</span><input type="date" value={to} min={from} onChange={event => setTo(event.target.value)} /></label>
    </div>
    {limited && <p role="status">Hay {held.length} Tenidas en el período: el reporte muestra las últimas {MAX_MEETINGS}. Acorte el período para ver las anteriores.</p>}
    {error && <p role="alert" className="error-banner">{error}</p>}
    {!error && !ready && selected.length > 0 && <p>Leyendo la asistencia de {selected.length} Tenidas…</p>}
    {(ready || selected.length === 0) && !error && <AttendanceReport organizationName={organizationName} periodLabel={`${longDate(`${from}T12:00:00-03:00`)} al ${longDate(`${to}T12:00:00-03:00`)}`} columns={columns} rows={rows}
      emptyText="No hay Tenidas realizadas con asistencia en este período." />}
  </section>
}
