import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import DelegatedWorkshopsPage from './DelegatedWorkshopsPage'
import { DelegatedWorkshopsClient, attentionPoints, type WorkshopSummary } from './api/delegatedWorkshops'
import type { PmgmApiClient } from './api/pmgmApi'

const base: WorkshopSummary = { brothers: 20, meetingsHeldLast12Months: 12, lastMeeting: '2026-12-10', attendancePercent: 80, instructionsHeldLast12Months: 6, lastInstruction: '2026-11-20', currentOfficeTypes: 9 }

describe('Talleres a mi cargo (Delegado Regional)', () => {
  it('no señala nada cuando el Taller está al día', () => {
    expect(attentionPoints(base, new Date('2026-12-30T12:00:00'))).toEqual([])
  })

  it('señala sin Tenidas, asistencia baja, sin docencia y cargos incompletos', () => {
    const weak: WorkshopSummary = { ...base, meetingsHeldLast12Months: 0, lastMeeting: null, attendancePercent: 40, instructionsHeldLast12Months: 0, lastInstruction: null, currentOfficeTypes: 3 }
    expect(attentionPoints(weak, new Date('2026-12-30T12:00:00')).length).toBeGreaterThanOrEqual(3)
  })

  it('la demostración entrega Talleres sin RUT ni contactos', async () => {
    const client = new DelegatedWorkshopsClient(async () => ({}) as never, true)
    const list = await client.list()
    expect(list.workshops.length).toBeGreaterThan(0)
    const brothers = await client.brothers(list.workshops[0].id)
    expect(JSON.stringify(brothers)).not.toMatch(/rut|@|\+56/i)
  })

  it('la pantalla se abre en modo de consulta, sin botones de edición', () => {
    const api = { useMocks: true, delegatedWorkshops: () => new Promise(() => undefined) } as unknown as PmgmApiClient
    const html = renderToStaticMarkup(<DelegatedWorkshopsPage api={api} />)
    expect(html).toContain('Talleres a mi cargo')
    expect(html).toContain('no modifica nada')
    expect(html).not.toMatch(/Guardar|Eliminar|Editar/)
  })
})
