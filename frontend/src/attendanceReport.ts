/** Matriz de asistencia a Tenidas: filas = hermanos del Taller, columnas = Tenidas realizadas del período. */
export type AttendanceMark = 'present' | 'excused' | 'absent'
export type AttendanceGrade = 'apprentice' | 'fellowcraft' | 'master'
const gradeRank: Record<AttendanceGrade | 'all', number> = { all: 0, apprentice: 1, fellowcraft: 2, master: 3 }
export const attendanceGradeLabel: Record<AttendanceGrade, string> = { apprentice: 'Aprendiz', fellowcraft: 'Compañero', master: 'Maestro' }
export interface AttendanceColumn { key: string; label: string; sublabel: string; /** Grado de la Tenida: la obligación es de quien tiene ese grado o uno superior. */ grade?: AttendanceGrade | 'all'; /** Texto largo para el detalle por hermano, p. ej. «Lunes 14-12-2026 · Regular». */ title?: string }
export interface AttendanceRow { id: string; name: string; marks: Record<string, AttendanceMark | undefined>; /** Grado del hermano a la fecha de corte; sin grado, todas las Tenidas le obligan. */ grade?: AttendanceGrade }
export interface AttendanceStats { obligatory: number; present: number; excused: number; absent: number; percentage: number }
export interface AttendancePage { columns: AttendanceColumn[]; rows: AttendanceRow[]; stats: AttendanceStats[]; index: number }
export interface AttendanceMatrix { pages: AttendancePage[]; meetings: number; members: number; averagePercentage: number }
export interface AttendanceSummaryRow { id: string; name: string; grade: string; stats: AttendanceStats }
export interface AttendanceSummaryPage { rows: AttendanceSummaryRow[]; index: number }
export interface AttendanceSummary { pages: AttendanceSummaryPage[]; meetings: number; members: number; averagePercentage: number; rows: AttendanceSummaryRow[] }

export const ATTENDANCE_COLUMNS_PER_PAGE = 10
export const ATTENDANCE_ROWS_PER_PAGE = 16

function chunk<T>(list: T[], size: number): T[][] {
  const out: T[][] = []
  for (let i = 0; i < list.length; i += size) out.push(list.slice(i, i + size))
  return out
}

/** ¿Le obliga esta Tenida? Las Tenidas «de todos» obligan a todos; una de grado obliga a ese grado y a los superiores. */
export function isObligatory(row: AttendanceRow, column: AttendanceColumn): boolean {
  if (!row.grade || !column.grade) return true
  return gradeRank[row.grade] >= gradeRank[column.grade]
}

const round2 = (value: number) => Math.round(value * 100) / 100
export const formatPercent = (value: number) => `${new Intl.NumberFormat('es-CL', { maximumFractionDigits: 2 }).format(value)}%`

/**
 * Estadística del hermano en el período, solo con las Tenidas que le obligan: «sin registro» cuenta como ausente.
 * % asistencia real = presentes ÷ Tenidas obligatorias; las justificadas (excusas) se informan aparte.
 */
export function attendanceStats(row: AttendanceRow, columns: AttendanceColumn[]): AttendanceStats {
  let present = 0, excused = 0, absent = 0, obligatory = 0
  for (const column of columns) {
    if (!isObligatory(row, column)) continue
    obligatory += 1
    const mark = row.marks[column.key]
    if (mark === 'present') present += 1
    else if (mark === 'excused') excused += 1
    else absent += 1
  }
  return { obligatory, present, excused, absent, percentage: obligatory ? round2((present / obligatory) * 100) : 0 }
}

export function buildAttendanceMatrix(columns: AttendanceColumn[], rows: AttendanceRow[], columnsPerPage = ATTENDANCE_COLUMNS_PER_PAGE, rowsPerPage = ATTENDANCE_ROWS_PER_PAGE): AttendanceMatrix {
  const sortedRows = [...rows].sort((a, b) => a.name.localeCompare(b.name, 'es-CL'))
  const statsById = new Map(sortedRows.map(row => [row.id, attendanceStats(row, columns)]))
  const pages: Omit<AttendancePage, 'index'>[] = []
  for (const columnGroup of chunk(columns, columnsPerPage)) {
    for (const rowGroup of chunk(sortedRows, rowsPerPage)) {
      pages.push({ columns: columnGroup, rows: rowGroup, stats: rowGroup.map(row => statsById.get(row.id)!) })
    }
  }
  const withTenidas = [...statsById.values()].filter(item => item.obligatory > 0)
  const averagePercentage = withTenidas.length ? round2(withTenidas.reduce((sum, item) => sum + item.percentage, 0) / withTenidas.length) : 0
  return { pages: pages.map((page, index) => ({ ...page, index })), meetings: columns.length, members: sortedRows.length, averagePercentage }
}

export interface AttendanceDetailEntry { key: string; title: string; sublabel: string; mark: AttendanceMark | undefined }
export interface AttendanceMemberDetail { name: string; entries: AttendanceDetailEntry[]; stats: AttendanceStats }

/** Detalle de un solo hermano: una línea por Tenida del período (en el mismo orden de las columnas). */
export function buildMemberDetail(columns: AttendanceColumn[], row: AttendanceRow): AttendanceMemberDetail {
  return {
    name: row.name,
    entries: columns.map(column => ({ key: column.key, title: column.title ?? column.label, sublabel: column.sublabel, mark: row.marks[column.key] })),
    stats: attendanceStats(row, columns),
  }
}

export const ATTENDANCE_DETAIL_ROWS_PER_PAGE = 24
export function chunkDetail<T>(list: T[], size = ATTENDANCE_DETAIL_ROWS_PER_PAGE): T[][] { return list.length ? chunk(list, size) : [] }

export const ATTENDANCE_SUMMARY_ROWS_PER_PAGE = 18

/** Resumen por hermano (grado, Tenidas obligatorias, presentes, excusas y % real), una hoja cada 18 hermanos. */
export function buildAttendanceSummary(columns: AttendanceColumn[], rows: AttendanceRow[], rowsPerPage = ATTENDANCE_SUMMARY_ROWS_PER_PAGE): AttendanceSummary {
  const summaryRows = [...rows].sort((a, b) => a.name.localeCompare(b.name, 'es-CL')).map(row => ({
    id: row.id, name: row.name, grade: row.grade ? attendanceGradeLabel[row.grade] : '—', stats: attendanceStats(row, columns),
  }))
  const withTenidas = summaryRows.filter(row => row.stats.obligatory > 0)
  return {
    rows: summaryRows,
    pages: chunk(summaryRows, rowsPerPage).map((pageRows, index) => ({ rows: pageRows, index })),
    meetings: columns.length,
    members: summaryRows.length,
    averagePercentage: withTenidas.length ? round2(withTenidas.reduce((sum, row) => sum + row.stats.percentage, 0) / withTenidas.length) : 0,
  }
}
