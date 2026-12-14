const formatter = new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: 'UTC' })

/**
 * Fecha para mostrar en las fichas. Nunca lanza: una fecha ausente o mal formada
 * (por ejemplo un cargo cargado sin fecha, o una fecha con hora) no debe dejar la pantalla en error.
 */
export function safeDate(value: string | null | undefined, empty = 'Sin fecha'): string {
  if (!value) return empty
  const day = value.length > 10 && value[10] === 'T' ? value.slice(0, 10) : value
  const date = new Date(`${day}T12:00:00Z`)
  return Number.isNaN(date.getTime()) ? empty : formatter.format(date)
}
