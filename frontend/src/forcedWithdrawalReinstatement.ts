// Espejo en el frontend de ForcedWithdrawalReinstatementPolicy (art. 2.2 del Reglamento); el servidor es quien decide.
export type ForcedWithdrawalCause = 'unjustified_absence' | 'non_payment' | 'lack_of_masonic_spirit'

export const FORCED_WITHDRAWAL_CAUSE_LABEL: Record<ForcedWithdrawalCause, string> = {
  unjustified_absence: 'Inasistencia injustificada',
  non_payment: 'Falta de pago',
  lack_of_masonic_spirit: 'Falta de espíritu masónico',
}

export interface ForcedWithdrawalInput {
  cause: ForcedWithdrawalCause | ''
  letterDate: string
  duesPaid?: boolean | null
  chamberFavorableResolution?: boolean | null
  issuingLodgeActive?: boolean | null
  grandMasterAuthorization?: boolean
}

function addYears(date: string, years: number) {
  const [y, m, d] = date.split('-').map(Number)
  const result = new Date(Date.UTC(y + years, m - 1, d))
  if (result.getUTCMonth() !== m - 1) result.setUTCDate(0)
  return result.toISOString().slice(0, 10)
}

export function evaluateForcedWithdrawalReinstatement(input: ForcedWithdrawalInput, asOf: string): { complies: boolean; reason: string } {
  if (!input.letterDate || input.letterDate > asOf) return { complies: false, reason: 'La fecha de la Carta de Retiro Forzoso no puede ser futura.' }
  if (input.grandMasterAuthorization) {
    if (input.issuingLodgeActive !== false) return { complies: false, reason: 'La autorización del Gran Maestro solo sustituye los requisitos si el Taller que emitió la carta no está en actividad.' }
    if (asOf < addYears(input.letterDate, 2)) return { complies: false, reason: 'La autorización del Gran Maestro solo procede transcurridos dos años desde la carta.' }
    return { complies: true, reason: 'Reintegro autorizado por el Gran Maestro: pasaron dos años desde la carta y el Taller emisor no está en actividad (art. 2.2).' }
  }
  switch (input.cause) {
    case 'unjustified_absence':
      return asOf >= addYears(input.letterDate, 1)
        ? { complies: true, reason: 'Transcurrió un año desde la carta de Retiro Forzoso por inasistencia injustificada (art. 2.2 a).' }
        : { complies: false, reason: `Debe transcurrir un año desde la carta; se cumple el ${addYears(input.letterDate, 1)} (art. 2.2 a).` }
    case 'non_payment':
      return input.duesPaid === true
        ? { complies: true, reason: 'Las cuotas adeudadas están canceladas según el art. 4.4 (art. 2.2 b).' }
        : { complies: false, reason: 'Deben estar canceladas las cuotas adeudadas según el art. 4.4 (art. 2.2 b).' }
    case 'lack_of_masonic_spirit':
      return input.chamberFavorableResolution === true
        ? { complies: true, reason: 'La Cámara del Medio que emitió la carta resolvió favorablemente la reincorporación (art. 2.2 c).' }
        : { complies: false, reason: 'Se requiere resolución favorable de la Cámara del Medio que emitió la carta (art. 2.2 c).' }
    default:
      return { complies: false, reason: 'Indique la causa de la Carta de Retiro Forzoso.' }
  }
}

/** Estado que la demo guarda para la revisión del art. 2.2 (el servidor calcula lo mismo). */
export function demoReinstatementStatus(payload: { cause?: string; letterDate?: string; asOfDate?: string; duesPaid?: boolean | null; chamberFavorableResolution?: boolean | null; issuingLodgeActive?: boolean | null; grandMasterAuthorization?: boolean }): 'approved' | 'rejected' {
  const asOf = payload.asOfDate ?? new Date().toISOString().slice(0, 10)
  return evaluateForcedWithdrawalReinstatement({ ...payload, cause: (payload.cause ?? '') as ForcedWithdrawalCause | '', letterDate: payload.letterDate ?? '' }, asOf).complies ? 'approved' : 'rejected'
}
