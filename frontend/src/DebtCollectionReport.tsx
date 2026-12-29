import { createPortal } from 'react-dom'
import { buildDebtMatrix, type DebtColumn, type DebtMatrix, type DebtRow } from './debtCollectionReport'
import './debt-report.css'

const moneyFormats = {
  CLP: new Intl.NumberFormat('es-CL', { style: 'currency', currency: 'CLP', maximumFractionDigits: 0 }),
  USD: new Intl.NumberFormat('es-CL', { style: 'currency', currency: 'USD', minimumFractionDigits: 2, maximumFractionDigits: 2 }),
}

export interface DebtCollectionReportProps {
  title: string
  organizationName: string
  periodLabel: string
  itemsLabel: string
  columns: DebtColumn[]
  rows: DebtRow[]
  emptyText: string
  note?: string
  /** Texto de la fila de totales; por defecto «Total por columna». */
  totalLabel?: string
  /** Moneda de los montos; por defecto pesos chilenos. */
  currency?: 'CLP' | 'USD'
}

function issuedOn() {
  return new Intl.DateTimeFormat('es-CL', { dateStyle: 'short', timeZone: 'America/Santiago' }).format(new Date())
}

export function DebtReportPages({ props, matrix }: { props: DebtCollectionReportProps; matrix: DebtMatrix }) {
  const issued = issuedOn()
  const currency = props.currency ?? 'CLP'
  const money = moneyFormats[currency]
  return <>{matrix.pages.map(page => (
    <section className="debt-page" key={page.index}>
      <header className="debt-head">
        <div><h2>{props.title}</h2><p>{props.organizationName}</p></div>
        <div className="debt-head-meta"><strong>{props.periodLabel}</strong><span>Emitido: {issued}</span><span>{currency === 'USD' ? 'Valores en dólares (USD)' : 'Valores en pesos'}</span></div>
      </header>
      <div className="debt-kpis">
        <div><span>Hermanos con deuda</span><strong>{matrix.debtors}</strong></div>
        <div><span>{props.itemsLabel}</span><strong>{matrix.items}</strong></div>
        <div><span>Total pendiente</span><strong>{money.format(matrix.total)}</strong></div>
      </div>
      <table className="debt-table">
        <thead><tr><th>Hermano</th>{page.columns.map(column => <th key={column.key}>{column.label}<small>{column.sublabel}</small></th>)}<th>Debe en esta página</th></tr></thead>
        <tbody>
          {page.rows.map((row, rowIndex) => <tr key={row.id}><td>{row.name}</td>{page.columns.map(column => {
            const value = row.amounts[column.key] ?? 0
            return value > 0 ? <td className="debt-owed" key={column.key}>{money.format(value)}</td> : <td className="debt-none" key={column.key}>—</td>
          })}<td className="debt-sum">{money.format(page.rowTotals[rowIndex])}</td></tr>)}
          <tr className="debt-total"><td>{props.totalLabel ?? 'Total por columna'}</td>{page.columnTotals.map((value, index) => <td key={page.columns[index].key}>{money.format(value)}</td>)}<td>{money.format(page.pageTotal)}</td></tr>
        </tbody>
      </table>
      <p className="debt-legend"><b>Monto destacado</b>: pendiente de pago · —: sin deuda · {props.note ?? 'Solo se incluyen hermanos con deuda en las columnas de esta página.'}</p>
      <p className="debt-part">Parte {page.index + 1} de {matrix.pages.length}</p>
    </section>
  ))}</>
}

/**
 * Reporte de cobro por hermano en carta horizontal. En pantalla es una vista previa;
 * al imprimir (o guardar como PDF) solo sale el reporte, una hoja por página (debt-report.css).
 */
export default function DebtCollectionReport(props: DebtCollectionReportProps) {
  const matrix = buildDebtMatrix(props.columns, props.rows)
  return (
    <section className="debt-report">
      <div className="debt-toolbar">
        <button type="button" className="regularity-primary" disabled={matrix.pages.length === 0} onClick={() => window.print()}>Imprimir o guardar PDF horizontal</button>
        <small>Hoja carta horizontal. En el diálogo de impresión elija «Guardar como PDF» si lo prefiere.</small>
      </div>
      {matrix.pages.length === 0
        ? <p>{props.emptyText}</p>
        : <>
          <div className="debt-preview"><DebtReportPages props={props} matrix={matrix} /></div>
          {createPortal(<div className="debt-print-sheet" aria-hidden="true"><DebtReportPages props={props} matrix={matrix} /></div>, document.body)}
        </>}
    </section>
  )
}
