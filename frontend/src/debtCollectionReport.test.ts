import { describe, expect, it } from 'vitest'
import { buildDebtMatrix, type DebtColumn, type DebtRow } from './debtCollectionReport'

const col = (n: number): DebtColumn => ({ key: `c${n}`, label: `Col ${n}`, sublabel: '' })

describe('buildDebtMatrix', () => {
  it('incluye solo hermanos con deuda y suma totales', () => {
    const rows: DebtRow[] = [
      { id: 'a', name: 'Ana', amounts: { c1: 1500, c2: 1500 } },
      { id: 'b', name: 'Beto', amounts: { c1: 0, c2: 0 } },
      { id: 'c', name: 'Carla', amounts: { c1: 1500 } },
    ]
    const matrix = buildDebtMatrix([col(1), col(2)], rows)
    expect(matrix.debtors).toBe(2)
    expect(matrix.items).toBe(3)
    expect(matrix.total).toBe(4500)
    expect(matrix.pages).toHaveLength(1)
    expect(matrix.pages[0].rows.map(x => x.id)).toEqual(['a', 'c'])
    expect(matrix.pages[0].columnTotals).toEqual([3000, 1500])
    expect(matrix.pages[0].rowTotals).toEqual([3000, 1500])
  })

  it('descarta columnas sin deuda', () => {
    const matrix = buildDebtMatrix([col(1), col(2)], [{ id: 'a', name: 'Ana', amounts: { c2: 1000 } }])
    expect(matrix.pages[0].columns.map(x => x.key)).toEqual(['c2'])
  })

  it('reparte columnas en varias hojas y en cada una solo van los deudores de esas columnas', () => {
    const columns = Array.from({ length: 8 }, (_, i) => col(i + 1))
    const rows: DebtRow[] = [
      { id: 'a', name: 'Ana', amounts: { c1: 10, c8: 10 } },
      { id: 'b', name: 'Beto', amounts: { c7: 10 } },
    ]
    const matrix = buildDebtMatrix(columns, rows, 2)
    expect(matrix.pages).toHaveLength(2)
    expect(matrix.pages[0].columns.map(x => x.key)).toEqual(['c1', 'c7'])
    expect(matrix.pages[0].rows.map(x => x.id)).toEqual(['a', 'b'])
    expect(matrix.pages[1].rows.map(x => x.id)).toEqual(['a'])
    expect(matrix.total).toBe(30)
    expect(matrix.pages.reduce((sum, page) => sum + page.pageTotal, 0)).toBe(matrix.total)
  })

  it('reparte filas en varias hojas', () => {
    const rows = Array.from({ length: 30 }, (_, i) => ({ id: `m${i}`, name: `Hermano ${String(i).padStart(2, '0')}`, amounts: { c1: 5 } }))
    const matrix = buildDebtMatrix([col(1)], rows, 6, 12)
    expect(matrix.pages.map(x => x.rows.length)).toEqual([12, 12, 6])
  })

  it('sin deuda no hay hojas', () => {
    expect(buildDebtMatrix([col(1)], [{ id: 'a', name: 'Ana', amounts: { c1: 0 } }]).pages).toHaveLength(0)
  })
})
