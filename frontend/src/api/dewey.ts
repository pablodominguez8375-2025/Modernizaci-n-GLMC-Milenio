/** Clasificación Decimal Dewey: diez clases principales y un número libre (por ejemplo 297.4). Mismas reglas que el servidor. */
export const DEWEY_CLASSES: ReadonlyArray<{ code: string; name: string }> = [
  { code: '000', name: 'Generalidades, informática y obras de referencia' },
  { code: '100', name: 'Filosofía y psicología' },
  { code: '200', name: 'Religión' },
  { code: '300', name: 'Ciencias sociales' },
  { code: '400', name: 'Lenguas' },
  { code: '500', name: 'Ciencias naturales y matemáticas' },
  { code: '600', name: 'Tecnología y ciencias aplicadas' },
  { code: '700', name: 'Artes y recreación' },
  { code: '800', name: 'Literatura' },
  { code: '900', name: 'Historia y geografía' },
]
export const DEWEY_INVALID = 'El número Dewey debe tener tres dígitos y, si quiere, decimales; por ejemplo 297 o 297.4.'
const PATTERN = /^\d{3}(\.\d{1,12})?$/

/** Limpia lo escrito (espacios y coma decimal); null si quedó vacío. */
export const cleanDewey = (value?: string | null): string | null => {
  const text = value?.trim().replace(',', '.')
  return text ? text : null
}
/** null si es válido o está vacío (es opcional); si no, el mensaje en español. */
export const validateDewey = (value?: string | null): string | null => {
  const n = cleanDewey(value)
  return n && !PATTERN.test(n) ? DEWEY_INVALID : null
}
/** Clase principal (000 a 900) de un número válido; null si no hay número. */
export const deweyClassOf = (value?: string | null): string | null => {
  const n = cleanDewey(value)
  return n && PATTERN.test(n) ? `${n[0]}00` : null
}
export const deweyClassName = (code?: string | null): string => DEWEY_CLASSES.find(c => c.code === code)?.name ?? ''
/** Texto corto para listados: «Dewey 297.4 · Religión». */
export const deweyLabel = (value?: string | null): string => {
  const n = cleanDewey(value)
  return n ? `Dewey ${n}${deweyClassName(deweyClassOf(n)) ? ` · ${deweyClassName(deweyClassOf(n))}` : ''}` : ''
}
