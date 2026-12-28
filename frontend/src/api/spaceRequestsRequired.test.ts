import { describe, expect, it } from 'vitest'
import { mockSpaceOptions, mockSpaceRequests } from './spaceRequests'

const payload = (preferredSpaceId: string | null) => ({
  spaceType: 'temple' as const, preferredSpaceId,
  startsAtUtc: new Date(Date.now() + 3 * 86_400_000).toISOString(),
  endsAtUtc: new Date(Date.now() + 3 * 86_400_000 + 7_200_000).toISOString(),
  purpose: 'tenida' as const, ceremonyRequestId: null, notes: null, expectedAttendees: null,
  equipmentRequest: null, equipmentResponsible: null, vmApprovalReference: null,
})

describe('solicitud de templo o sala', () => {
  it('exige elegir el espacio a reservar', () => {
    expect(() => mockSpaceRequests.create('org', payload(null))).toThrow(/Elija el templo o la sala/)
  })
  it('acepta una solicitud con espacio elegido', () => {
    const temple = mockSpaceOptions.find(x => x.spaceType === 'temple')!
    expect(mockSpaceRequests.create('org', payload(temple.id)).preferredSpaceId).toBe(temple.id)
  })
})
