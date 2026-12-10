import { describe, expect, it } from 'vitest'
import { MAX_CHARACTERS_PER_FILE } from './initialLoadPreview'
import { applyReadiness } from './initialLoadApply'
import { checkPartialTexts, describeReview } from './initialLoadPartial'

describe('revisión parcial de la Carga inicial', () => {
  it('permite elegir uno o dos archivos, exige al menos uno y respeta el tamaño', () => {
    expect(checkPartialTexts({ 'Hermanos.csv': 'x' })).toBeNull()
    expect(checkPartialTexts({})).toMatch(/al menos un archivo/)
    expect(checkPartialTexts({ 'Hermanos.csv': 'x'.repeat(MAX_CHARACTERS_PER_FILE + 1) })).toMatch(/supera/)
  })

  it('lista solo lo elegido, avisa que faltan los cruces y nunca permite cargar', () => {
    const partial = { valid: true, canApply: false, writesPerformed: 0, status: 'PARTIAL_VALID', dataRowCounts: { 'Hermanos.csv': 17 }, findings: [], partial: true, missingFiles: ['Talleres.csv', 'CargosVigentes.csv'] }
    const view = describeReview(partial)
    expect(view.counts).toEqual([{ name: 'Hermanos.csv', rows: 17 }])
    expect(view.detail).toMatch(/se necesitan los tres/)
    expect(view.detail).toMatch(/No se guardó/)
    expect(applyReadiness(partial, 'open', Date.now()).canApply).toBe(false)
    expect(applyReadiness(partial, 'open', Date.now()).reason).toMatch(/revisión parcial/i)
    expect(describeReview({ ...partial, valid: false, status: 'PARTIAL_REQUIRES_CORRECTION' }).tone).toBe('warn')
  })

  it('una revisión completa se describe como siempre', () => {
    const full = { valid: true, canApply: false, writesPerformed: 0, status: 'PREVIEW_VALID', dataRowCounts: { 'Talleres.csv': 1, 'Hermanos.csv': 2, 'CargosVigentes.csv': 2 }, findings: [] }
    expect(describeReview(full).counts).toHaveLength(3)
  })
})
