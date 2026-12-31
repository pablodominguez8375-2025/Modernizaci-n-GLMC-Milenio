import { useEffect, useMemo, useState } from 'react'
import { attentionPoints, type DelegatedBrother, type DelegatedInstruction, type DelegatedMeetingAttendance, type DelegatedOffice, type DelegatedWorkshop, type DelegatedWorkshopList, type DelegatedWorkshopsClient, type WorkshopSummary } from './api/delegatedWorkshops'
import type { PmgmApiClient } from './api/pmgmApi'
import { officeLabel } from './officeLabels'
import './delegatedWorkshops.css'

type Tab = 'summary' | 'brothers' | 'offices' | 'attendance' | 'instruction'
const TABS: Array<[Tab, string]> = [['summary', 'Resumen'], ['brothers', 'Hermanos'], ['offices', 'Cargos'], ['attendance', 'Asistencia'], ['instruction', 'Docencia']]
const GRADES: Record<string, string> = { apprentice: 'Aprendiz', fellowcraft: 'Compañero', master: 'Maestro', all: 'Todos los grados' }
const MEETING_TYPES: Record<string, string> = { regular: 'Ordinaria', solemn: 'Solemne', instruction: 'De instrucción', anniversary: 'Aniversario', funeral: 'Fúnebre', special: 'Especial' }
const grade = (v?: string | null) => (v ? GRADES[v.toLowerCase()] ?? v : '—')
const date = (v?: string | null) => v ? new Date(`${v}T12:00:00`).toLocaleDateString('es-CL') : '—'
const messageOf = (e: unknown, fallback: string) => e instanceof Error ? e.message : fallback

/**
 * «Talleres a mi cargo»: el Delegado Regional vela por la gestión de los Talleres de las ciudades de sus Delegaciones.
 * Solo lectura; los hermanos se muestran sin RUT ni contactos y la asistencia, solo en cantidades.
 */
export default function DelegatedWorkshopsPage({ api }: { api: PmgmApiClient }) {
  const [client, setClient] = useState<DelegatedWorkshopsClient | null>(null)
  const [list, setList] = useState<DelegatedWorkshopList | null>(null)
  const [workshopId, setWorkshopId] = useState('')
  const [tab, setTab] = useState<Tab>('summary')
  const [error, setError] = useState('')

  useEffect(() => {
    let live = true
    void api.delegatedWorkshops().then(async c => { const l = await c.list(); if (!live) return; setClient(c); setList(l); setWorkshopId(l.workshops[0]?.id ?? '') })
      .catch(e => { if (live) setError(messageOf(e, 'No fue posible cargar sus Talleres a cargo.')) })
    return () => { live = false }
  }, [api])

  const workshop = list?.workshops.find(w => w.id === workshopId)
  return <div className="delegated-page">
    <header className="delegated-heading"><p className="eyebrow">Delegado/a Regional</p><h2>Talleres a mi cargo</h2><p className="muted">Querido hermano, desde aquí vela por la buena gestión de los Talleres de sus Delegaciones. Es una consulta: no modifica nada.</p></header>
    {error && <div className="error-banner" role="alert"><strong>Talleres a mi cargo</strong><span>{error}</span></div>}
    {!list && !error && <p className="muted" role="status">Cargando sus Talleres a cargo…</p>}
    {list && <>
      <p className="muted">{list.delegations.length > 0 ? `Delegaciones: ${list.delegations.join(', ')}. ` : ''}{list.cities.length > 0 ? `Ciudades: ${list.cities.join(', ')}.` : ''}</p>
      {list.workshops.length === 0
        ? <div className="panel"><p>Aún no tiene Talleres a su cargo. La Gran Maestría o la Gran Secretaría deben asignarle una Delegación con ciudades que tengan Talleres.</p></div>
        : <>
          <label className="delegated-picker"><span>Taller</span>
            <select value={workshopId} onChange={e => { setWorkshopId(e.target.value); setTab('summary') }}>
              {list.workshops.map(w => <option key={w.id} value={w.id}>{`${w.number ? `Nº ${w.number} · ` : ''}${w.name}${w.city ? ` (${w.city})` : ''}`}</option>)}
            </select>
          </label>
          <div className="museum-tabs" role="tablist" aria-label="Secciones del Taller">
            {TABS.map(([key, label]) => <button key={key} type="button" role="tab" aria-selected={tab === key} className={tab === key ? 'active' : ''} onClick={() => setTab(key)}>{label}</button>)}
          </div>
          {workshop && client && <WorkshopSection key={`${workshop.id}-${tab}`} client={client} workshop={workshop} tab={tab} />}
        </>}
    </>}
  </div>
}

function useLoaded<T>(load: () => Promise<T>, deps: unknown[]): { data: T | null; error: string } {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState('')
  useEffect(() => {
    let live = true
    void load().then(d => { if (live) setData(d) }).catch(e => { if (live) setError(messageOf(e, 'No fue posible cargar la información.')) })
    return () => { live = false }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, deps)
  return { data, error }
}

function Loading({ error, ready, children }: { error: string; ready: boolean; children: React.ReactNode }) {
  if (error) return <p className="error-banner" role="alert">{error}</p>
  return ready ? <>{children}</> : <p className="muted" role="status">Cargando…</p>
}

function WorkshopSection({ client, workshop, tab }: { client: DelegatedWorkshopsClient; workshop: DelegatedWorkshop; tab: Tab }) {
  if (tab === 'summary') return <SummaryTab client={client} workshop={workshop} />
  if (tab === 'brothers') return <BrothersTab client={client} id={workshop.id} />
  if (tab === 'offices') return <OfficesTab client={client} id={workshop.id} />
  if (tab === 'attendance') return <AttendanceTab client={client} id={workshop.id} />
  return <InstructionTab client={client} id={workshop.id} />
}

function SummaryTab({ client, workshop }: { client: DelegatedWorkshopsClient; workshop: DelegatedWorkshop }) {
  const { data, error } = useLoaded<WorkshopSummary>(() => client.summary(workshop.id), [client, workshop.id])
  const points = useMemo(() => data ? attentionPoints(data) : [], [data])
  return <Loading error={error} ready={!!data}>{data && <section className="panel delegated-summary" aria-label="Resumen del Taller">
    <h3>{workshop.name}</h3>
    <p className="muted">{[workshop.city, workshop.orienteCode ? `Oriente ${workshop.orienteCode}` : null, workshop.establishedOn ? `fundado el ${date(workshop.establishedOn)}` : null].filter(Boolean).join(' · ')}</p>
    <dl className="delegated-figures">
      <div><dt>Hermanos activos</dt><dd>{data.brothers}</dd></div>
      <div><dt>Tenidas realizadas (12 meses)</dt><dd>{data.meetingsHeldLast12Months}</dd></div>
      <div><dt>Última Tenida</dt><dd>{date(data.lastMeeting)}</dd></div>
      <div><dt>Asistencia promedio</dt><dd>{data.attendancePercent === null ? '—' : `${data.attendancePercent} %`}</dd></div>
      <div><dt>Sesiones de docencia (12 meses)</dt><dd>{data.instructionsHeldLast12Months}</dd></div>
      <div><dt>Cargos vigentes</dt><dd>{data.currentOfficeTypes}</dd></div>
    </dl>
    {points.length === 0
      ? <p className="delegated-ok">Sin observaciones: la gestión del Taller se ve al día.</p>
      : <div className="delegated-attention" role="note"><strong>Para su atención</strong><ul>{points.map(p => <li key={p}>{p}</li>)}</ul></div>}
  </section>}</Loading>
}

function BrothersTab({ client, id }: { client: DelegatedWorkshopsClient; id: string }) {
  const { data, error } = useLoaded<DelegatedBrother[]>(() => client.brothers(id), [client, id])
  return <Loading error={error} ready={!!data}>{data && (data.length === 0 ? <p className="muted">El Taller no tiene Hermanos activos registrados.</p> :
    <div className="table-scroll"><table className="delegated-table"><caption>Fichas de los Hermanos del Taller (sin RUT ni datos de contacto)</caption>
      <thead><tr><th scope="col">Nombre</th><th scope="col">Grado</th><th scope="col">Miembro desde</th></tr></thead>
      <tbody>{data.map(b => <tr key={b.id}><th scope="row">{b.name}</th><td>{grade(b.degree)}</td><td>{date(b.since)}</td></tr>)}</tbody></table></div>)}</Loading>
}

function OfficesTab({ client, id }: { client: DelegatedWorkshopsClient; id: string }) {
  const { data, error } = useLoaded<DelegatedOffice[]>(() => client.offices(id), [client, id])
  return <Loading error={error} ready={!!data}>{data && (data.length === 0 ? <p className="muted">El Taller no tiene cargos registrados.</p> :
    <div className="table-scroll"><table className="delegated-table"><caption>Cargos del Taller</caption>
      <thead><tr><th scope="col">Cargo</th><th scope="col">Hermano</th><th scope="col">Período</th><th scope="col">Estado</th></tr></thead>
      <tbody>{data.map((o, i) => <tr key={`${o.office}-${o.name}-${i}`}><th scope="row">{officeLabel(o.office)}</th><td>{o.name}</td><td>{o.period}</td><td>{o.current ? 'Vigente' : 'Anterior'}</td></tr>)}</tbody></table></div>)}</Loading>
}

function AttendanceTab({ client, id }: { client: DelegatedWorkshopsClient; id: string }) {
  const { data, error } = useLoaded<DelegatedMeetingAttendance[]>(() => client.attendance(id), [client, id])
  return <Loading error={error} ready={!!data}>{data && (data.length === 0 ? <p className="muted">No hay Tenidas realizadas en los últimos 12 meses.</p> :
    <div className="table-scroll"><table className="delegated-table"><caption>Asistencia por Tenida (últimos 12 meses, solo cantidades)</caption>
      <thead><tr><th scope="col">Fecha</th><th scope="col">Tipo</th><th scope="col">Grado</th><th scope="col">Presentes</th><th scope="col">Excusados</th><th scope="col">Ausentes</th></tr></thead>
      <tbody>{data.map((m, i) => <tr key={`${m.date}-${i}`}><th scope="row">{date(m.date)}</th><td>{MEETING_TYPES[m.type] ?? m.type}</td><td>{grade(m.grade)}</td><td>{m.present}</td><td>{m.excused}</td><td>{m.absent}</td></tr>)}</tbody></table></div>)}</Loading>
}

function InstructionTab({ client, id }: { client: DelegatedWorkshopsClient; id: string }) {
  const { data, error } = useLoaded<DelegatedInstruction[]>(() => client.instruction(id), [client, id])
  return <Loading error={error} ready={!!data}>{data && (data.length === 0 ? <p className="muted">No hay sesiones de docencia registradas en los últimos 12 meses.</p> :
    <div className="table-scroll"><table className="delegated-table"><caption>Docencia del Taller (últimos 12 meses)</caption>
      <thead><tr><th scope="col">Fecha</th><th scope="col">Grado</th><th scope="col">Tema</th><th scope="col">Categoría</th><th scope="col">Responsable</th><th scope="col">Asistentes</th></tr></thead>
      <tbody>{data.map((s, i) => <tr key={`${s.date}-${i}`}><th scope="row">{date(s.date)}</th><td>{grade(s.grade)}</td><td>{s.topic}</td><td>{s.category ?? '—'}</td><td>{officeLabel(s.office)}</td><td>{s.present}</td></tr>)}</tbody></table></div>)}</Loading>
}
