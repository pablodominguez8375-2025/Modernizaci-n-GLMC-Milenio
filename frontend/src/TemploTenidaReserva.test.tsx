import { describe, expect, it } from 'vitest'
import { LodgeApiClient } from './api/lodgeApi'
import { PmgmApiClient } from './api/pmgmApi'
import { demoTempleBookings } from './api/spaceRequests'

const ORG = '11111111-1111-1111-1111-111111111111'
const TEMPLE = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'
const base = { meetingType: 'regular', grade: 'all', modality: 'in_person' } as const

describe('Reserva automática de templo al registrar la Tenida (demo)', () => {
  it('reserva, bloquea a otro Taller, lo muestra a Gran Secretaría y se libera al cancelar', async () => {
    const lodge = new LodgeApiClient({ useMocks: true })
    const grand = new PmgmApiClient({ useMocks: true })
    const meeting = await lodge.createMeeting(ORG, { ...base, meetingDate: '2027-03-10', startTime: '19:00', durationMinutes: 180, spaceId: TEMPLE })
    expect(meeting.spaceId).toBe(TEMPLE)
    expect(meeting.locationReference).toBe('Templo Principal')

    const from = '2027-03-10T00:00:00Z'; const to = '2027-03-11T12:00:00Z'
    const options = await lodge.getSpaceOptions(from, to)
    expect(options.find(x => x.id === TEMPLE)?.isAvailable).toBe(false)
    expect(options.find(x => x.spaceType === 'temple' && x.id !== TEMPLE)?.isAvailable).toBe(true)

    await expect(lodge.createMeeting(ORG, { ...base, meetingDate: '2027-03-10', startTime: '20:00', spaceId: TEMPLE }))
      .rejects.toThrow('ya fue reservado')

    const reservations = await grand.getSecretariatReservations(from, to)
    expect(reservations).toHaveLength(1)
    expect(reservations[0]).toMatchObject({ spaceName: 'Templo Principal', purpose: 'tenida', status: 'reserved' })
    const availability = await grand.getSecretariatAvailability(from, to)
    expect(availability.items.find(x => x.id === TEMPLE)?.isAvailable).toBe(false)

    await lodge.cancelMeeting(meeting.id)
    expect((await lodge.getSpaceOptions(from, to)).find(x => x.id === TEMPLE)?.isAvailable).toBe(true)
    expect(await grand.getSecretariatReservations(from, to)).toHaveLength(0)
    await expect(lodge.cancelMeeting(meeting.id)).rejects.toThrow('ya está cancelada')
    expect(demoTempleBookings).toHaveLength(0)
  })

  it('exige hora de inicio válida y solo templos presenciales', async () => {
    const lodge = new LodgeApiClient({ useMocks: true })
    await expect(lodge.createMeeting(ORG, { ...base, meetingDate: '2027-03-12', spaceId: TEMPLE })).rejects.toThrow('HH:mm')
    await expect(lodge.createMeeting(ORG, { ...base, modality: 'virtual', meetingDate: '2027-03-12', startTime: '19:00', spaceId: TEMPLE })).rejects.toThrow('presencial')
    await expect(lodge.createMeeting(ORG, { ...base, meetingDate: '2027-03-12', startTime: '19:00', spaceId: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb' })).rejects.toThrow('no existe')
  })
})
