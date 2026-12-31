import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import AuditableEventLog, { auditCsv } from './AuditableEventLog'
import { PmgmApiClient } from './api/pmgmApi'

describe('Bitácora de eventos auditables', () => {
  it('muestra campos inmutables, filtros, detalle técnico y exportación', () => {
    const html = renderToStaticMarkup(<AuditableEventLog api={new PmgmApiClient({ useMocks: true })} />)
    for (const text of ['Bitácora de eventos auditables', 'Usuario / IP', 'Menú / submenú', 'Detalle técnico', 'Exportar CSV', 'Inmutable', 'Desde', 'Hasta', 'Filas por página']) expect(html).toContain(text)
  })

  it('en QA devuelve eventos ficticios de acceso y sistema', async () => {
    const result = await new PmgmApiClient({ useMocks: true }).getAuditLog()
    expect(result.immutable).toBe(true)
    expect(result.items.some(x => x.action === 'identity.login.rejected')).toBe(true)
    expect(result.items.every(x => x.user && x.ipAddress && x.summary)).toBe(true)
  })

  it('pagina, filtra por usuario, resultado y fechas', async () => {
    const api = new PmgmApiClient({ useMocks: true })
    const first = await api.getAuditLog({ pageSize: 25 })
    expect(first.total).toBe(120); expect(first.items).toHaveLength(25)
    const second = await api.getAuditLog({ pageSize: 25, page: 2 })
    expect(second.items[0].id).not.toBe(first.items[0].id)
    const rejected = await api.getAuditLog({ result: 'rejected', pageSize: 200 })
    expect(rejected.items.length).toBeGreaterThan(0); expect(rejected.items.every(x => x.result === 'rejected')).toBe(true)
    const user = await api.getAuditLog({ user: 'secretaría', pageSize: 200 })
    expect(user.items.every(x => x.user === 'Secretaría QA')).toBe(true)
    const day = await api.getAuditLog({ from: '2026-12-31T00:00:00Z', to: '2026-12-31T23:59:59Z', pageSize: 200 })
    expect(day.items.length).toBeGreaterThan(0); expect(day.items.every(x => x.occurredAtUtc.startsWith('2026-12-31'))).toBe(true)
  })

  it('el CSV neutraliza fórmulas y conserva el detalle técnico', async () => {
    const rows = (await new PmgmApiClient({ useMocks: true }).getAuditLog({ pageSize: 1 })).items
    const csv = auditCsv([{ ...rows[0], user: '=SUMA(1)' }])
    expect(csv).toContain('"\'=SUMA(1)"'); expect(csv).toContain('Detalle técnico'); expect(csv).toContain(rows[0].action)
  })
})
