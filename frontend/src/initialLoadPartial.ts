import { INITIAL_LOAD_FILE_NAMES, MAX_CHARACTERS_PER_FILE, MAX_REQUEST_CHARACTERS, describePreview } from './initialLoadPreview'
import type { InitialLoadFileName, InitialLoadPreviewResult, PreviewView } from './initialLoadPreview'

// Módulo de carga diferida (solo lo usa la pantalla «Preparar la carga»): no debe entrar al paquete inicial.

/** Como checkTexts, pero permite revisar uno o dos archivos (exige al menos uno). */
export function checkPartialTexts(texts: Partial<Record<InitialLoadFileName, string>>): string | null {
  if (INITIAL_LOAD_FILE_NAMES.every(name => texts[name] === undefined)) return 'Elija al menos un archivo.'
  let total = 0
  for (const name of INITIAL_LOAD_FILE_NAMES) {
    const text = texts[name]
    if (text === undefined) continue
    if (text.length > MAX_CHARACTERS_PER_FILE) return `${name} supera el máximo de ${MAX_CHARACTERS_PER_FILE.toLocaleString('es-CL')} caracteres.`
    total += text.length
  }
  return total > MAX_REQUEST_CHARACTERS ? 'Los archivos juntos son demasiado grandes.' : null
}

/** Resumen de una revisión; si fue parcial lista solo lo elegido y avisa que faltan los cruces. */
export function describeReview(result: InitialLoadPreviewResult): PreviewView {
  if (!result.partial) return describePreview(result)
  const missing = new Set(result.missingFiles ?? [])
  const counts = INITIAL_LOAD_FILE_NAMES.filter(name => !missing.has(name)).map(name => ({ name, rows: result.dataRowCounts[name] ?? 0 }))
  const note = `Solo se revisó lo que eligió (${counts.map(c => c.name).join(', ')}). Los cruces entre archivos (el Taller de cada hermano, el hermano de cada cargo) se comprueban cuando se revisan los tres, y para cargar se necesitan los tres. No se guardó ningún dato.`
  return result.valid
    ? { tone: 'ok', title: 'Lo revisado está en orden', detail: note, counts }
    : { tone: 'warn', title: 'Hay que corregir lo revisado', detail: `Corrija los puntos de la lista y vuelva a revisar. ${note}`, counts }
}
