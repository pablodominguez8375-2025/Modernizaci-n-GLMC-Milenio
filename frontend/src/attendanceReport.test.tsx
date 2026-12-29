import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { AttendanceReportPages } from './AttendanceReport'
import { attendanceStats, buildAttendanceMatrix, type AttendanceColumn, type AttendanceRow } from './attendanceReport'

const columns: AttendanceColumn[] = [
  { key: 'm1', label: '07/12', sublabel: 'Maestro' }, { key: 'm2', label: '14/12', sublabel: 'Todos' }, { key: 'm3', label: '21/12', sublabel: 'Todos' }, { key: 'm4', label: '28/12', sublabel: 'Todos' },
]
const rows: AttendanceRow[] = [
  { id: 'b', name: 'Hermano Beta', marks: { m1: 'present', m2: 'present', m3: 'excused' } },
  { id: 'a', name: 'Hermano Alfa', marks: { m1: 'present', m2: 'absent', m3: 'present', m4: 'present' } },
]

describe('reporte de asistencia por hermano', () => {
  it('cuenta presentes, justificadas y ausentes; sin registro cuenta como ausente', () => {
    expect(attendanceStats(rows[0], columns)).toEqual({ present: 2, excused: 1, absent: 1, percentage: 50 })
    expect(attendanceStats(rows[1], columns)).toEqual({ present: 3, excused: 0, absent: 1, percentage: 75 })
  })
  it('ordena a los hermanos por nombre y calcula el promedio', () => {
    const matrix = buildAttendanceMatrix(columns, rows)
    expect(matrix.pages[0].rows.map(row => row.name)).toEqual(['Hermano Alfa', 'Hermano Beta'])
    expect(matrix.meetings).toBe(4)
    expect(matrix.averagePercentage).toBe(63)
  })
  it('reparte en hojas por columnas y por filas, repitiendo los totales del período', () => {
    const many = Array.from({ length: 12 }, (_, i) => ({ key: `c${i}`, label: `${i + 1}`, sublabel: '' }))
    const members = Array.from({ length: 20 }, (_, i) => ({ id: `h${i}`, name: `Hermano ${String(i).padStart(2, '0')}`, marks: { c0: 'present' as const } }))
    const matrix = buildAttendanceMatrix(many, members)
    expect(matrix.pages).toHaveLength(4) // 2 grupos de columnas × 2 grupos de filas
    expect(matrix.pages[0].columns).toHaveLength(10)
    expect(matrix.pages[0].rows).toHaveLength(16)
    expect(matrix.pages[0].stats[0].present).toBe(1)
  })
  it('sin Tenidas no hay hojas', () => {
    expect(buildAttendanceMatrix([], rows).pages).toHaveLength(0)
  })
  it('la hoja muestra P, J, A, — y la leyenda', () => {
    const matrix = buildAttendanceMatrix(columns, rows)
    const html = renderToStaticMarkup(<AttendanceReportPages props={{ organizationName: 'Taller Demostrativo Nº 1', periodLabel: '01/01/2026 al 28/12/2026', columns, rows, emptyText: '' }} matrix={matrix} />)
    expect(html).toContain('Asistencia a Tenidas por hermano')
    expect(html).toContain('Taller Demostrativo Nº 1')
    expect(html).toContain('attendance-excused')
    expect(html).toContain('—')
    expect(html).toContain('75%')
  })
})

describe('detalle por hermano', () => {
  it('lista una línea por Tenida con su estado y el porcentaje', async () => {
    const { buildMemberDetail } = await import('./attendanceReport')
    const detail = buildMemberDetail(columns.map(column => ({ ...column, title: `Tenida ${column.label}` })), rows[0])
    expect(detail.entries.map(entry => entry.mark)).toEqual(['present', 'present', 'excused', undefined])
    expect(detail.entries[0].title).toBe('Tenida 07/12')
    expect(detail.stats.percentage).toBe(50)
  })
  it('la hoja del detalle nombra al hermano y marca «Sin registro»', async () => {
    const { AttendanceDetailPages } = await import('./AttendanceReport')
    const html = renderToStaticMarkup(<AttendanceDetailPages props={{ organizationName: 'Taller Demostrativo Nº 1', periodLabel: 'Hasta 28/12/2026', columns, rows, emptyText: '', memberId: 'b' }} />)
    expect(html).toContain('Asistencia a Tenidas de Hermano Beta')
    expect(html).toContain('Justificado')
    expect(html).toContain('Sin registro')
  })
})
