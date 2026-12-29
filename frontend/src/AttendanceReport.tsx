import { createPortal } from 'react-dom'
import { buildAttendanceMatrix, buildAttendanceSummary, buildMemberDetail, chunkDetail, formatPercent, isObligatory, type AttendanceSummary, type AttendanceColumn, type AttendanceMark, type AttendanceMatrix, type AttendanceRow } from './attendanceReport'
import './debt-report.css'

export interface AttendanceReportProps {
  organizationName: string
  periodLabel: string
  columns: AttendanceColumn[]
  rows: AttendanceRow[]
  emptyText: string
  /** Si se indica, el reporte es el detalle de ese hermano (una línea por Tenida). */
  memberId?: string
  /** «summary»: tabla resumen por hermano (por defecto). «matrix»: hermanos × Tenidas. */
  layout?: 'summary' | 'matrix'
}

const markText: Record<AttendanceMark, string> = { present: 'P', excused: 'J', absent: 'A' }
const markWord: Record<AttendanceMark, string> = { present: 'Presente', excused: 'Justificado', absent: 'Ausente' }

function issuedOn() {
  return new Intl.DateTimeFormat('es-CL', { dateStyle: 'short', timeZone: 'America/Santiago' }).format(new Date())
}

export function AttendanceReportPages({ props, matrix }: { props: AttendanceReportProps; matrix: AttendanceMatrix }) {
  const issued = issuedOn()
  return <>{matrix.pages.map(page => (
    <section className="debt-page" key={page.index}>
      <header className="debt-head">
        <div><h2>Asistencia a Tenidas por hermano</h2><p>{props.organizationName}</p></div>
        <div className="debt-head-meta"><strong>{props.periodLabel}</strong><span>Emitido: {issued}</span></div>
      </header>
      <div className="debt-kpis">
        <div><span>Tenidas realizadas</span><strong>{matrix.meetings}</strong></div>
        <div><span>Hermanos</span><strong>{matrix.members}</strong></div>
        <div><span>Asistencia promedio</span><strong>{formatPercent(matrix.averagePercentage)}</strong></div>
      </div>
      <table className="debt-table attendance-table">
        <thead><tr><th>Hermano</th>{page.columns.map(column => <th key={column.key}>{column.label}<small>{column.sublabel}</small></th>)}<th>Oblig.</th><th>Pres.</th><th>Just.</th><th>Aus.</th><th>%</th></tr></thead>
        <tbody>
          {page.rows.map((row, rowIndex) => <tr key={row.id}><td>{row.name}</td>{page.columns.map(column => {
            if (!isObligatory(row, column)) return <td className="debt-none" key={column.key}>n/c</td>
            const mark = row.marks[column.key]
            return <td className={mark ? `attendance-${mark}` : 'debt-none'} key={column.key}>{mark ? markText[mark] : '—'}</td>
          })}<td>{page.stats[rowIndex].obligatory}</td><td>{page.stats[rowIndex].present}</td><td>{page.stats[rowIndex].excused}</td><td>{page.stats[rowIndex].absent}</td><td className="debt-sum">{formatPercent(page.stats[rowIndex].percentage)}</td></tr>)}
        </tbody>
      </table>
      <p className="debt-legend"><b>P</b> presente · <b>J</b> justificado · <b>A</b> ausente · —: sin registro (cuenta como ausente) · n/c: la Tenida no obliga a su grado. Oblig., Pres., Just., Aus. y % corresponden a todo el período, no solo a esta hoja; % = presentes ÷ Tenidas realizadas.</p>
      <p className="debt-part">Parte {page.index + 1} de {matrix.pages.length}</p>
    </section>
  ))}</>
}

export function AttendanceSummaryTable({ rows }: { rows: AttendanceSummary['rows'] }) {
  return <table className="debt-table attendance-summary-table">
    <thead><tr><th>Hermano</th><th>Grado</th><th>Tenidas obligatorias</th><th>Presentes</th><th>Excusas</th><th>Ausentes</th><th>% asistencia real</th></tr></thead>
    <tbody>{rows.map(row => <tr key={row.id}><td>{row.name}</td><td>{row.grade}</td><td>{row.stats.obligatory}</td><td>{row.stats.present}</td><td>{row.stats.excused}</td><td>{row.stats.absent}</td><td className="debt-sum">{formatPercent(row.stats.percentage)}</td></tr>)}</tbody>
  </table>
}

export function AttendanceSummaryPages({ props, summary }: { props: AttendanceReportProps; summary: AttendanceSummary }) {
  const issued = issuedOn()
  return <>{summary.pages.map(page => (
    <section className="debt-page" key={page.index}>
      <header className="debt-head">
        <div><h2>Resumen de asistencia obligatoria</h2><p>{props.organizationName}</p></div>
        <div className="debt-head-meta"><strong>{props.periodLabel}</strong><span>Emitido: {issued}</span></div>
      </header>
      <div className="debt-kpis">
        <div><span>Tenidas realizadas</span><strong>{summary.meetings}</strong></div>
        <div><span>Hermanos</span><strong>{summary.members}</strong></div>
        <div><span>Asistencia promedio</span><strong>{formatPercent(summary.averagePercentage)}</strong></div>
      </div>
      <AttendanceSummaryTable rows={page.rows} />
      <p className="debt-legend">Tenidas obligatorias: las de «todos los grados» y las del grado del hermano o de grados inferiores. % asistencia real = presentes ÷ Tenidas obligatorias; las excusas (justificadas) se informan aparte y «sin registro» cuenta como ausente.</p>
      <p className="debt-part">Parte {page.index + 1} de {summary.pages.length}</p>
    </section>
  ))}</>
}

export function AttendanceDetailPages({ props }: { props: AttendanceReportProps }) {
  const row = props.rows.find(item => item.id === props.memberId)
  if (!row) return null
  const detail = buildMemberDetail(props.columns.filter(column => isObligatory(row, column)), row)
  const issued = issuedOn()
  const pages = chunkDetail(detail.entries)
  return <>{pages.map((entries, index) => (
    <section className="debt-page" key={index}>
      <header className="debt-head">
        <div><h2>Asistencia a Tenidas de {detail.name}</h2><p>{props.organizationName}</p></div>
        <div className="debt-head-meta"><strong>{props.periodLabel}</strong><span>Emitido: {issued}</span></div>
      </header>
      <div className="debt-kpis">
        <div><span>Presente / Justificado / Ausente</span><strong>{detail.stats.present} / {detail.stats.excused} / {detail.stats.absent}</strong></div>
        <div><span>Tenidas obligatorias</span><strong>{detail.stats.obligatory}</strong></div>
        <div><span>Asistencia</span><strong>{formatPercent(detail.stats.percentage)}</strong></div>
      </div>
      <table className="debt-table attendance-detail-table">
        <thead><tr><th>Tenida</th><th>Grado</th><th>Asistencia</th></tr></thead>
        <tbody>{entries.map(entry => <tr key={entry.key}><td>{entry.title}</td><td>{entry.sublabel}</td><td className={entry.mark ? `attendance-${entry.mark}` : 'debt-none'}>{entry.mark ? markWord[entry.mark] : 'Sin registro (cuenta como ausente)'}</td></tr>)}</tbody>
      </table>
      <p className="debt-legend">% = presentes ÷ Tenidas realizadas del período; las justificadas se informan aparte.</p>
      <p className="debt-part">Parte {index + 1} de {pages.length}</p>
    </section>
  ))}</>
}

/** Reporte de asistencia por hermano en carta horizontal (vista previa en pantalla; al imprimir sale solo el reporte). */
export default function AttendanceReport(props: AttendanceReportProps) {
  const single = props.memberId !== undefined && props.rows.some(item => item.id === props.memberId)
  const matrix = buildAttendanceMatrix(props.columns, props.rows)
  const summary = buildAttendanceSummary(props.columns, props.rows)
  const asMatrix = props.layout === 'matrix'
  const hasPages = single ? props.columns.length > 0 : asMatrix ? matrix.pages.length > 0 : summary.pages.length > 0
  const pages = single ? <AttendanceDetailPages props={props} /> : asMatrix ? <AttendanceReportPages props={props} matrix={matrix} /> : <AttendanceSummaryPages props={props} summary={summary} />
  return (
    <section className="debt-report">
      <div className="debt-toolbar">
        <button type="button" className="regularity-primary" disabled={!hasPages} onClick={() => window.print()}>Imprimir o guardar PDF horizontal</button>
        <small>Hoja carta horizontal. En el diálogo de impresión elija «Guardar como PDF» si lo prefiere.</small>
      </div>
      {!hasPages
        ? <p>{props.emptyText}</p>
        : <>
          <div className="debt-preview">{pages}</div>
          {createPortal(<div className="debt-print-sheet" aria-hidden="true">{pages}</div>, document.body)}
        </>}
    </section>
  )
}
