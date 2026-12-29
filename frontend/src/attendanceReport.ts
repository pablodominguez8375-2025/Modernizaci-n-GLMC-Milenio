/** Matriz de asistencia a Tenidas: filas = hermanos del Taller, columnas = Tenidas realizadas del período. */
export type AttendanceMark = 'present' | 'excused' | 'absent'
export interface AttendanceColumn { key: string; label: string; sublabel: string; /** Texto largo para el detalle por hermano, p. ej. «Lunes 14-12-2026 · Regular». */ title?: string }
export interface AttendanceRow { id: string; name: string; marks: Record<string, AttendanceMark | undefined> }
export interface AttendanceStats { present: number; excused: number; absent: number; percentage: number }
export interface AttendancePage { columns: AttendanceColumn[]; rows: AttendanceRow[]; stats: AttendanceStats[]; index: number }
export interface AttendanceMatrix { pages: AttendancePage[]; meetings: number; members: number; averagePercentage: number }

export const ATTENDANCE_COLUMNS_PER_PAGE = 10
export const ATTENDANCE_ROWS_PER_PAGE = 16

function chunk<T>(list: T[], size: number): T[][] {
  const out: T[][] = []
  for (let i = 0; i < list.length; i += size) out.push(list.slice(i, i + size))
  return out
}

/**
 * Estadística del hermano en todo el período: «sin registro» cuenta como ausente (el Taller no lo marcó presente ni justificado).
 * El porcentaje es presentes ÷ Tenidas del período; las justificadas se informan aparte.
 */
export function attendanceStats(row: AttendanceRow, columns: AttendanceColumn[]): AttendanceStats {
  let present = 0, excused = 0, absent = 0
  for (const column of columns) {
    const mark = row.marks[column.key]
    if (mark === 'present') present += 1
    else if (mark === 'excused') excused += 1
    else absent += 1
  }
  return { present, excused, absent, percentage: columns.length ? Math.round((present / columns.length) * 100) : 0 }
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
  const averagePercentage = sortedRows.length ? Math.round([...statsById.values()].reduce((sum, item) => sum + item.percentage, 0) / sortedRows.length) : 0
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
