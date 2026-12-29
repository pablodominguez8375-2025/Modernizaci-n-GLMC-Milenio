import { useEffect, useMemo, useState } from 'react'
import type { LodgeApiClient, LodgeMeeting, LodgeMemberOption } from './api/lodgeApi'
import AttendanceReport from './AttendanceReport'
import type { AttendanceColumn, AttendanceGrade, AttendanceMark, AttendanceRow } from './attendanceReport'

const MAX_MEETINGS = 40
const typeLabel: Record<LodgeMeeting['meetingType'], string> = { regular: 'Regular', solemn: 'Solemne', instruction: 'Instrucción', anniversary: 'Aniversario', funeral: 'Fúnebre', special: 'Especial' }
const weekdayDate = (iso: string) => new Intl.DateTimeFormat('es-CL', { weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'America/Santiago' }).format(new Date(iso))
const gradeLabel: Record<LodgeMeeting['grade'], string> = { apprentice: 'Aprendiz', fellowcraft: 'Compañero', master: 'Maestro', all: 'Todos' }

const shortDate = (iso: string) => new Intl.DateTimeFormat('es-CL', { day: '2-digit', month: '2-digit', timeZone: 'America/Santiago' }).format(new Date(iso))
const longDate = (iso: string) => new Intl.DateTimeFormat('es-CL', { dateStyle: 'short', timeZone: 'America/Santiago' }).format(new Date(iso))
const dayKey = (iso: string) => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date(iso))

/**
 * Reporte de asistencia por hermano del Taller (Secretaría). Lee la asistencia de cada Tenida realizada
 * del período elegido; no guarda nada ni agrega permisos: usa la misma lectura de asistencia que ya tiene el Taller.
 */
export default function AttendanceReportPanel({ lodgeApi, organizationId, organizationName, members, meetings }: { lodgeApi: LodgeApiClient; organizationId: string; organizationName: string; members: LodgeMemberOption[]; meetings: LodgeMeeting[] }) {
  const year = new Date().getFullYear()
  const [from, setFrom] = useState(`${year}-01-01`)
  const [memberId, setMemberId] = useState('')
  const [preset, setPreset] = useState<'year' | 'previous' | 'custom'>('year')
  const [layout, setLayout] = useState<'summary' | 'matrix'>('summary')
  const [grades, setGrades] = useState<{ key: string; byMember: Map<string, AttendanceGrade> | null } | null>(null)
  const [to, setTo] = useState(dayKey(new Date().toISOString()))
  const choosePreset = (value: 'year' | 'previous' | 'custom') => {
    setPreset(value)
    if (value === 'year') { setFrom(`${year}-01-01`); setTo(dayKey(new Date().toISOString())) }
    if (value === 'previous') { setFrom(`${year - 1}-01-01`); setTo(`${year - 1}-12-31`) }
  }
  const gradeKey = `${organizationId}|${to}`
  useEffect(() => {
    let active = true
    const order: AttendanceGrade[] = ['apprentice', 'fellowcraft', 'master']
    Promise.all(order.map(grade => lodgeApi.getMemberOptions(organizationId, grade, to).then(response => response.items.map(item => [item.id, grade] as const))))
      .then(lists => { if (active) setGrades({ key: gradeKey, byMember: new Map(lists.flat()) }) })
      .catch(() => { if (active) setGrades({ key: gradeKey, byMember: null }) })
    return () => { active = false }
  }, [lodgeApi, organizationId, to, gradeKey])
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

  const columns: AttendanceColumn[] = selected.map(item => ({ key: item.id, label: shortDate(item.meetingDate), sublabel: gradeLabel[item.grade], grade: item.grade, title: `${weekdayDate(item.meetingDate)} · ${typeLabel[item.meetingType]}` }))
  const gradeMap = grades?.key === gradeKey ? grades.byMember : null
  // Con la lista de grados a la fecha de corte, solo van los hermanos con grado en esa fecha; sin ella (falla o demora), todos y sin grado.
  const rows: AttendanceRow[] = members.filter(member => !gradeMap || gradeMap.has(member.id)).map(member => ({
    id: member.id, name: member.displayName, grade: gradeMap?.get(member.id),
    marks: Object.fromEntries(selected.map(item => [item.id, marks?.byMeeting[item.id]?.get(member.id)])),
  }))
  const ready = marks?.key === key && grades?.key === gradeKey
  return <section className="lodge-section attendance-report-panel">
    <div><p className="eyebrow">Reporte</p><h3>Asistencia a Tenidas por hermano</h3><small>Elija el período o la fecha de corte y, si lo necesita, un solo hermano para ver su detalle Tenida por Tenida. Sin elegir hermano, el resumen muestra grado, Tenidas obligatorias, presentes, excusas y % de asistencia real. Se imprime en carta horizontal.</small></div>
    <div className="lodge-form-grid">
      <label><span>Período</span><select value={preset} onChange={event => choosePreset(event.target.value as 'year' | 'previous' | 'custom')}><option value="year">Año en curso</option><option value="previous">Año anterior</option><option value="custom">Personalizado</option></select></label>
      <label><span>Desde</span><input type="date" value={from} max={to} onChange={event => { setPreset('custom'); setFrom(event.target.value) }} /></label>
      <label><span>Hasta (fecha de corte)</span><input type="date" value={to} min={from} onChange={event => { setPreset('custom'); setTo(event.target.value) }} /></label>
      <label><span>Hermano</span><select value={memberId} onChange={event => setMemberId(event.target.value)}><option value="">Todos los hermanos</option>{[...members].sort((a, b) => a.displayName.localeCompare(b.displayName, 'es-CL')).map(member => <option key={member.id} value={member.id}>{member.displayName}</option>)}</select></label>
    </div>
    {!memberId && <div className="action-bar"><button type="button" aria-pressed={layout === 'summary'} className={layout === 'summary' ? 'regularity-primary' : undefined} onClick={() => setLayout('summary')}>Resumen por hermano</button><button type="button" aria-pressed={layout === 'matrix'} className={layout === 'matrix' ? 'regularity-primary' : undefined} onClick={() => setLayout('matrix')}>Detalle por Tenida</button></div>}
    {limited && <p role="status">Hay {held.length} Tenidas en el período: el reporte muestra las últimas {MAX_MEETINGS}. Acorte el período para ver las anteriores.</p>}
    {error && <p role="alert" className="error-banner">{error}</p>}
    {!error && !ready && selected.length > 0 && <p>Leyendo la asistencia de {selected.length} Tenidas…</p>}
    {(ready || selected.length === 0) && !error && <AttendanceReport organizationName={organizationName} periodLabel={`${longDate(`${from}T12:00:00-03:00`)} al ${longDate(`${to}T12:00:00-03:00`)}`} columns={columns} rows={rows} memberId={memberId || undefined} layout={layout}
      emptyText="No hay Tenidas realizadas con asistencia en este período." />}
  </section>
}
