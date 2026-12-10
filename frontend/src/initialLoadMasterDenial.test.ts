import { describe, expect, it } from 'vitest'
import { describeMasterDenial, describeMasterDenialMessage } from './initialLoadMasterDenial'

describe('motivo del rechazo al Máster', () => {
  it('403 con motivo explica la causa; sin motivo o desconocido usa el texto general', () => {
    expect(describeMasterDenialMessage('IMPERSONATION_DENIED')).toContain('Ver como')
    expect(describeMasterDenialMessage('MASTER_REGISTRATION_UNAVAILABLE')).toContain('configuración')
    expect(describeMasterDenialMessage('ALGO_NUEVO')).toBeNull()
    expect(describeMasterDenialMessage(undefined)).toBeNull()
    expect(describeMasterDenial('MASTER_ISSUER_MISMATCH')).not.toMatch(/http|sub|claim/i)
  })
})
