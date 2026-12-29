import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { DebtReportPages } from './DebtCollectionReport'
import { buildDebtMatrix } from './debtCollectionReport'

const props = {
  title: 'Reposiciones pendientes por hermano', organizationName: 'Taller Demostrativo Nº 1', periodLabel: 'Período 2026',
  itemsLabel: 'Reposiciones pendientes', emptyText: 'Sin deudas.',
  columns: [{ key: 'x', label: 'Hermano Fallecido', sublabel: '24/10/2026' }],
  rows: [{ id: 'a', name: 'Hermano Uno', amounts: { x: 1500 } }, { id: 'b', name: 'Hermano Dos', amounts: { x: 0 } }],
}

describe('DebtReportPages', () => {
  it('muestra encabezado, deuda del hermano, totales y numeración de hojas', () => {
    const html = renderToStaticMarkup(<DebtReportPages props={props} matrix={buildDebtMatrix(props.columns, props.rows)} />)
    expect(html).toContain('Reposiciones pendientes por hermano')
    expect(html).toContain('Taller Demostrativo Nº 1')
    expect(html).toContain('Hermano Uno')
    expect(html).not.toContain('Hermano Dos')
    expect(html).toContain('Hermano Fallecido')
    expect(html).toContain('Parte 1 de 1')
    expect(html).toContain('Valores en pesos')
  })
})

describe('DebtReportPages · moneda', () => {
  it('en dólares conserva los centavos y lo indica', () => {
    const rows = [{ id: 'a', name: 'Hermano Uno', amounts: { x: 12.5 } }]
    const html = renderToStaticMarkup(<DebtReportPages props={{ ...props, rows, currency: 'USD' }} matrix={buildDebtMatrix(props.columns, rows)} />)
    expect(html).toContain('Valores en dólares (USD)')
    expect(html).toMatch(/12,50/)
    expect(html).not.toContain('Valores en pesos')
  })
})

describe('DebtReportPages · textos propios', () => {
  it('usa la etiqueta de totales indicada y la leyenda por defecto si no hay otra', () => {
    const matrix = buildDebtMatrix(props.columns, props.rows)
    const custom = renderToStaticMarkup(<DebtReportPages props={{ ...props, totalLabel: 'Total por reposición' }} matrix={matrix} />)
    expect(custom).toContain('Total por reposición')
    expect(custom).not.toContain('Total por columna')
    expect(renderToStaticMarkup(<DebtReportPages props={props} matrix={matrix} />)).toContain('Total por columna')
  })
})
