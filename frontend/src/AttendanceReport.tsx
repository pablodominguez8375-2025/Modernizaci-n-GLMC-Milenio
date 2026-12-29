import { createPortal } from 'react-dom'
import { buildAttendanceMatrix, buildMemberDetail, chunkDetail, type AttendanceColumn, type AttendanceMark, type AttendanceMatrix, type AttendanceRow } from './attendanceReport'
import './debt-report.css'

export interface AttendanceReportProps {
  organizationName: string
  periodLabel: string
  columns: AttendanceColumn[]
  rows: AttendanceRow[]
  emptyText: string
  /** Si se indica, el reporte es el detalle de ese hermano (una línea por Tenida). */
  memberId?: string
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
        <div><span>Asistencia promedio</span><strong>{matrix.averagePercentage}%</strong></div>
      </div>
      <table className="debt-table attendance-table">
        <thead><tr><th>Hermano</th>{page.columns.map(column => <th key={column.key}>{column.label}<small>{column.sublabel}</small></th>)}<th>Pres.</th><th>Just.</th><th>Aus.</th><th>%</th></tr></thead>
        <tbody>
          {page.rows.map((row, rowIndex) => <tr key={row.id}><td>{row.name}</td>{page.columns.map(column => {
            const mark = row.marks[column.key]
            return <td className={mark ? `attendance-${mark}` : 'debt-none'} key={column.key}>{mark ? markText[mark] : '—'}</td>
          })}<td>{page.stats[rowIndex].present}</td><td>{page.stats[rowIndex].excused}</td><td>{page.stats[rowIndex].absent}</td><td className="debt-sum">{page.stats[rowIndex].percentage}%</td></tr>)}
        </tbody>
      </table>
      <p className="debt-legend"><b>P</b> presente · <b>J</b> justificado · <b>A</b> ausente · —: sin registro (cuenta como ausente). Pres., Just., Aus. y % corresponden a todo el período, no solo a esta hoja; % = presentes ÷ Tenidas realizadas.</p>
      <p className="debt-part">Parte {page.index + 1} de {matrix.pages.length}</p>
    </section>
  ))}</>
}

export function AttendanceDetailPages({ props }: { props: AttendanceReportProps }) {
  const row = props.rows.find(item => item.id === props.memberId)
  if (!row) return null
  const detail = buildMemberDetail(props.columns, row)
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
        <div><span>Tenidas realizadas</span><strong>{detail.entries.length}</strong></div>
        <div><span>Asistencia</span><strong>{detail.stats.percentage}%</strong></div>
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
  const hasPages = single ? props.columns.length > 0 : matrix.pages.length > 0
  const pages = single ? <AttendanceDetailPages props={props} /> : <AttendanceReportPages props={props} matrix={matrix} />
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
