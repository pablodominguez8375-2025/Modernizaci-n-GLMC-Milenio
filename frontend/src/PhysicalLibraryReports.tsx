import { useEffect, useMemo, useState } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'
import { CONDITION_LABEL, DEGREE_LABEL, ORIGIN_LABEL, WITHDRAWAL_LABEL, type BookReport, type LibraryPlace, type ReportResult, type ReportRow } from './api/physicalLibrary'
import { exportCsv, type CsvColumn } from './listing'
import { longDate, messageOf, today, usePhysicalLibrary, usePrintSheet } from './physicalLibraryShared'
import './physicalLibrary.css'

const REPORTS: Array<{ type: BookReport; label: string; title: string }> = [
  { type: 'inventario', label: 'Inventario', title: 'Inventario de libros' },
  { type: 'nuevos', label: 'Libros nuevos', title: 'Libros nuevos que ingresaron' },
  { type: 'bajas', label: 'Dados de baja', title: 'Libros dados de baja' },
]
type Period = 'year' | 'month' | 'last' | 'all'
const PERIODS: Array<[Period, string]> = [['year', 'Este año'], ['month', 'Este mes'], ['last', 'Año pasado'], ['all', 'Todas las fechas']]
export function periodRange(period: Period, day: string): { from?: string; to?: string } {
  const year = Number(day.slice(0, 4))
  if (period === 'year') return { from: `${year}-01-01`, to: `${year}-12-31` }
  if (period === 'last') return { from: `${year - 1}-01-01`, to: `${year - 1}-12-31` }
  if (period === 'month') return { from: `${day.slice(0, 7)}-01`, to: day }
  return {}
}

const lastColumn: Record<BookReport, string> = { inventario: 'Estado', nuevos: 'Ingreso y origen', bajas: 'Baja y motivo' }
function detail(type: BookReport, r: ReportRow): [string, string] {
  if (type === 'inventario') return [CONDITION_LABEL[r.condition], '']
  if (type === 'nuevos') return [longDate(r.acquiredOn), [ORIGIN_LABEL[r.origin], r.originReference, r.status === 'withdrawn' && 'Después se dio de baja'].filter(Boolean).join(' · ')]
  return [longDate(r.withdrawnOn), [r.withdrawalKind && WITHDRAWAL_LABEL[r.withdrawalKind], r.withdrawalNote].filter(Boolean).join(' · ')]
}
function ReportTable({ type, rows }: { type: BookReport; rows: ReportRow[] }) {
  return <table className="book-report"><thead><tr><th scope="col">Número</th><th scope="col">Libro</th><th scope="col">Grado</th><th scope="col">{type === 'bajas' ? 'Dónde estaba' : 'Dónde está'}</th><th scope="col">{lastColumn[type]}</th></tr></thead>
    <tbody>{rows.map(r => { const [main, extra] = detail(type, r); return <tr key={r.id}>
      <td data-label="Número">{r.label}</td><th scope="row">{r.title}<small>{r.author}</small></th><td data-label="Grado">{DEGREE_LABEL[r.minimumDegree]}</td>
      <td data-label={type === 'bajas' ? 'Dónde estaba' : 'Dónde está'}><strong>{r.place}</strong>{r.shelf && <small>Estante {r.shelf}</small>}</td>
      <td data-label={lastColumn[type]}><strong>{main}</strong>{extra && <small>{extra}</small>}</td></tr> })}</tbody></table>
}

/** Reportes del Bibliotecario: inventario, libros nuevos y bajas, por biblioteca física y período. */
export default function PhysicalLibraryReports({ api }: { api: PmgmApiClient }) {
  const client = usePhysicalLibrary(api)
  const [type, setType] = useState<BookReport>('inventario')
  const [placeId, setPlaceId] = useState('')
  const [period, setPeriod] = useState<Period>('year')
  const [places, setPlaces] = useState<LibraryPlace[]>([])
  const [data, setData] = useState<{ type: BookReport; result: ReportResult } | null>(null)
  const [error, setError] = useState('')
  const [print, sheet] = usePrintSheet()

  useEffect(() => { if (client) void client.list().then(r => setPlaces(r.places)).catch(reason => setError(messageOf(reason))) }, [client])
  useEffect(() => {
    if (!client) return undefined
    let live = true
    client.report(type, { placeId, ...periodRange(period, today()) }).then(result => { if (live) { setData({ type, result }); setError('') } }).catch(reason => { if (live) { setData(null); setError(messageOf(reason)) } })
    return () => { live = false }
  }, [client, type, placeId, period])

  const current = REPORTS.find(r => r.type === type)!
  const rows = data?.type === type ? data.result.items : null
  const scope = [current.title, places.find(p => p.id === placeId)?.name ?? 'Todas las bibliotecas', type === 'inventario' ? `al ${longDate(today())}` : PERIODS.find(([k]) => k === period)![1]].join(' · ')
  const columns: CsvColumn[] = useMemo(() => [
    { header: 'Número', value: (r: ReportRow) => r.label }, { header: 'Título', value: (r: ReportRow) => r.title }, { header: 'Autor', value: (r: ReportRow) => r.author },
    { header: 'Grado', value: (r: ReportRow) => DEGREE_LABEL[r.minimumDegree] }, { header: 'Ubicación', value: (r: ReportRow) => r.place }, { header: 'Estante', value: (r: ReportRow) => r.shelf },
    { header: 'Estado', value: (r: ReportRow) => CONDITION_LABEL[r.condition] }, { header: 'Origen', value: (r: ReportRow) => ORIGIN_LABEL[r.origin] }, { header: 'Fecha de ingreso', value: (r: ReportRow) => r.acquiredOn }, { header: 'Respaldo', value: (r: ReportRow) => r.originReference },
    ...(type === 'bajas' ? [{ header: 'Fecha de baja', value: (r: ReportRow) => r.withdrawnOn }, { header: 'Motivo', value: (r: ReportRow) => r.withdrawalKind && WITHDRAWAL_LABEL[r.withdrawalKind] }, { header: 'Explicación', value: (r: ReportRow) => r.withdrawalNote }] : []),
  ], [type])

  return <div className="physical-library">
    <section className="page-heading"><div><p className="eyebrow">Biblioteca física</p><h1>Reportes de libros</h1><p>Inventario, libros que ingresaron y libros dados de baja, con la biblioteca donde están.</p></div>
      <div className="book-actions"><button type="button" className="action-trigger secondary" disabled={!rows?.length} onClick={() => rows && exportCsv(`biblioteca-fisica-${type}`, columns, rows, scope)}>Descargar para Excel</button>
        <button type="button" className="action-trigger primary" disabled={!rows?.length} onClick={() => rows && print(<div className="book-print"><h1>Gran Logia Mixta de Chile · Biblioteca física</h1><p>{scope} · {rows.length} {rows.length === 1 ? 'libro' : 'libros'}</p><ReportTable type={type} rows={rows} /></div>)}>Imprimir</button></div></section>
    {error && <div className="error-banner" role="alert"><strong>Reportes de libros</strong><span>{error}</span></div>}
    <div className="book-report-types" role="group" aria-label="Tipo de reporte">{REPORTS.map(r => <button key={r.type} type="button" aria-pressed={type === r.type} onClick={() => setType(r.type)}><b>{data?.result.counts[r.type] ?? '–'}</b><span>{r.label}</span></button>)}</div>
    <section className="panel book-filters" aria-label="Filtros del reporte">
      <label className="book-field"><span>Ubicación</span><select value={placeId} onChange={e => setPlaceId(e.target.value)}><option value="">Todas las bibliotecas</option>{places.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select></label>
      {type !== 'inventario' && <label className="book-field"><span>Período</span><select value={period} onChange={e => setPeriod(e.target.value as Period)}>{PERIODS.map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>}
    </section>
    <section className="panel" aria-live="polite"><h2>{current.title}</h2>
      {data?.type === type && data.result.truncated && <p role="status"><strong>Se muestran los primeros {data.result.items.length} libros.</strong> Filtre por ubicación o período para ver el resto.</p>}
      {rows === null ? !error && <p className="muted" role="status">Cargando el reporte…</p> : rows.length === 0 ? <p>No hay libros para este reporte.</p> : <ReportTable type={type} rows={rows} />}
    </section>
    {sheet}
  </div>
}
