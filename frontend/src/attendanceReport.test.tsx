import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { AttendanceReportPages } from './AttendanceReport'
import { attendanceStats, buildAttendanceMatrix, buildAttendanceSummary, formatPercent, type AttendanceColumn, type AttendanceRow } from './attendanceReport'
import { AttendanceSummaryPages } from './AttendanceReport'

const columns: AttendanceColumn[] = [
  { key: 'm1', label: '07/12', sublabel: 'Maestro' }, { key: 'm2', label: '14/12', sublabel: 'Todos' }, { key: 'm3', label: '21/12', sublabel: 'Todos' }, { key: 'm4', label: '28/12', sublabel: 'Todos' },
]
const rows: AttendanceRow[] = [
  { id: 'b', name: 'Hermano Beta', marks: { m1: 'present', m2: 'present', m3: 'excused' } },
  { id: 'a', name: 'Hermano Alfa', marks: { m1: 'present', m2: 'absent', m3: 'present', m4: 'present' } },
]

describe('reporte de asistencia por hermano', () => {
  it('cuenta presentes, justificadas y ausentes; sin registro cuenta como ausente', () => {
    expect(attendanceStats(rows[0], columns)).toEqual({ obligatory: 4, present: 2, excused: 1, absent: 1, percentage: 50 })
    expect(attendanceStats(rows[1], columns)).toEqual({ obligatory: 4, present: 3, excused: 0, absent: 1, percentage: 75 })
  })
  it('ordena a los hermanos por nombre y calcula el promedio', () => {
    const matrix = buildAttendanceMatrix(columns, rows)
    expect(matrix.pages[0].rows.map(row => row.name)).toEqual(['Hermano Alfa', 'Hermano Beta'])
    expect(matrix.meetings).toBe(4)
    expect(matrix.averagePercentage).toBe(62.5)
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

describe('resumen de asistencia obligatoria', () => {
  const graded: AttendanceColumn[] = [
    { key: 'a1', label: '01/03', sublabel: 'Todos', grade: 'all' },
    { key: 'a2', label: '08/03', sublabel: 'Aprendiz', grade: 'apprentice' },
    { key: 'f1', label: '15/03', sublabel: 'Compañero', grade: 'fellowcraft' },
    { key: 'm1', label: '22/03', sublabel: 'Maestro', grade: 'master' },
  ]
  const people: AttendanceRow[] = [
    { id: 'ap', name: 'Hermana Aprendiz', grade: 'apprentice', marks: { a1: 'present', a2: 'excused', f1: 'present', m1: 'present' } },
    { id: 'co', name: 'Hermano Compañero', grade: 'fellowcraft', marks: { a1: 'present', a2: 'present', f1: 'absent' } },
    { id: 'ma', name: 'Hermano Maestro', grade: 'master', marks: { a1: 'present', a2: 'present', f1: 'present', m1: 'excused' } },
  ]
  it('las Tenidas de grado superior no obligan al hermano de grado inferior', () => {
    expect(attendanceStats(people[0], graded)).toEqual({ obligatory: 2, present: 1, excused: 1, absent: 0, percentage: 50 })
    expect(attendanceStats(people[1], graded)).toEqual({ obligatory: 3, present: 2, excused: 0, absent: 1, percentage: 66.67 })
    expect(attendanceStats(people[2], graded).obligatory).toBe(4)
  })
  it('el resumen trae grado, obligatorias, presentes, excusas y % con dos decimales', () => {
    const summary = buildAttendanceSummary(graded, people)
    expect(summary.rows.map(row => row.grade)).toEqual(['Aprendiz', 'Compañero', 'Maestro'])
    expect(summary.averagePercentage).toBe(63.89)
    const html = renderToStaticMarkup(<AttendanceSummaryPages props={{ organizationName: 'Taller Demostrativo Nº 1', periodLabel: 'Año en curso', columns: graded, rows: people, emptyText: '' }} summary={summary} />)
    expect(html).toContain('Resumen de asistencia obligatoria')
    expect(html).toContain('Tenidas obligatorias')
    expect(html).toContain('66,67%')
  })
  it('formatea el porcentaje como en Chile', () => {
    expect(formatPercent(82.86)).toBe('82,86%')
    expect(formatPercent(80)).toBe('80%')
  })
  it('sin Tenidas obligatorias el porcentaje es 0 y no entra al promedio', () => {
    const none: AttendanceRow = { id: 'x', name: 'Hermano Nuevo', grade: 'apprentice', marks: {} }
    const summary = buildAttendanceSummary([graded[3]], [none])
    expect(summary.rows[0].stats).toEqual({ obligatory: 0, present: 0, excused: 0, absent: 0, percentage: 0 })
    expect(summary.averagePercentage).toBe(0)
  })
})
