/** Matriz de cobro por hermano: filas = hermanos con deuda, columnas = fallecidos (Hospitalaria) o meses (Tesorería). */
export interface DebtColumn { key: string; label: string; sublabel: string }
export interface DebtRow { id: string; name: string; amounts: Record<string, number> }
export interface DebtPage { columns: DebtColumn[]; rows: DebtRow[]; columnTotals: number[]; rowTotals: number[]; pageTotal: number; index: number }
export interface DebtMatrix { pages: DebtPage[]; debtors: number; items: number; total: number }

export const DEBT_COLUMNS_PER_PAGE = 6
export const DEBT_ROWS_PER_PAGE = 12

function chunk<T>(list: T[], size: number): T[][] {
  const out: T[][] = []
  for (let i = 0; i < list.length; i += size) out.push(list.slice(i, i + size))
  return out
}

const owed = (row: DebtRow, key: string) => Math.max(0, row.amounts[key] ?? 0)

/**
 * Reparte la deuda en páginas carta horizontal. En cada página solo van los hermanos
 * que deben algo en las columnas de esa página, y se descartan las columnas sin deuda.
 */
export function buildDebtMatrix(columns: DebtColumn[], rows: DebtRow[], columnsPerPage = DEBT_COLUMNS_PER_PAGE, rowsPerPage = DEBT_ROWS_PER_PAGE): DebtMatrix {
  const activeColumns = columns.filter(column => rows.some(row => owed(row, column.key) > 0))
  const sortedRows = [...rows].sort((a, b) => a.name.localeCompare(b.name, 'es-CL'))
  const pages: Omit<DebtPage, 'index'>[] = []
  for (const columnGroup of chunk(activeColumns, columnsPerPage)) {
    const debtors = sortedRows.filter(row => columnGroup.some(column => owed(row, column.key) > 0))
    for (const rowGroup of chunk(debtors, rowsPerPage)) {
      const columnTotals = columnGroup.map(column => rowGroup.reduce((sum, row) => sum + owed(row, column.key), 0))
      const rowTotals = rowGroup.map(row => columnGroup.reduce((sum, column) => sum + owed(row, column.key), 0))
      pages.push({ columns: columnGroup, rows: rowGroup, columnTotals, rowTotals, pageTotal: rowTotals.reduce((a, b) => a + b, 0) })
    }
  }
  const total = sortedRows.reduce((sum, row) => sum + activeColumns.reduce((s, column) => s + owed(row, column.key), 0), 0)
  const items = sortedRows.reduce((sum, row) => sum + activeColumns.filter(column => owed(row, column.key) > 0).length, 0)
  return {
    pages: pages.map((page, index) => ({ ...page, index })),
    debtors: sortedRows.filter(row => activeColumns.some(column => owed(row, column.key) > 0)).length,
    items,
    total,
  }
}
