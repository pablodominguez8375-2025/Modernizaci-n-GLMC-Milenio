import { useEffect, useState } from 'react'
import { type AuditLogEvent, type AuditLogQuery, type PmgmApiClient } from './api/pmgmApi'
import './auditableEventLog.css'

const PAGE_SIZES = [25, 50, 100]
const RESULT_LABEL: Record<AuditLogEvent['result'], string> = { success: 'Satisfactorio', rejected: 'No satisfactorio', observed: 'Observado' }

/** Convierte «aaaa-mm-dd» en el inicio o el fin de ese día en hora de Chile continental (UTC-3 como referencia estable para la consulta). */
function dayBoundary(day: string, end: boolean) {
  if (!day) return undefined
  return new Date(`${day}T${end ? '23:59:59' : '00:00:00'}-03:00`).toISOString()
}

export function auditCsv(rows: AuditLogEvent[]) {
  const header = ['Fecha y hora', 'Usuario', 'IP', 'Menú', 'Submenú', 'Acción', 'Detalle técnico', 'Código de seguimiento', 'Resultado']
  const body = rows.map(x => [new Date(x.occurredAtUtc).toLocaleString('es-CL'), x.user, x.ipAddress, x.menu ?? '', x.submenu ?? '', x.summary, x.action, x.correlationId, RESULT_LABEL[x.result]])
  return [header, ...body].map(r => r.map(v => { const t = String(v); return `"${(/^[=+\-@\t\r]/.test(t) ? "'" : '') + t.replaceAll('"', '""')}"` }).join(';')).join('\n')
}

export default function AuditableEventLog({ api }: { api: PmgmApiClient }) {
  const [filters, setFilters] = useState({ user: '', result: '', from: '', to: '' })
  const [applied, setApplied] = useState(filters)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(50)
  const [items, setItems] = useState<AuditLogEvent[]>([])
  const [total, setTotal] = useState(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [refresh, setRefresh] = useState(0)

  useEffect(() => {
    let active = true
    const query: AuditLogQuery = { user: applied.user, result: (applied.result || undefined) as AuditLogQuery['result'], from: dayBoundary(applied.from, false), to: dayBoundary(applied.to, true), page, pageSize }
    api.getAuditLog(query)
      .then(x => { if (active) { setItems(x.items); setTotal(x.total); setError(null); setLoading(false) } })
      .catch(x => { if (active) { setError(x instanceof Error ? x.message : 'No fue posible consultar la bitácora.'); setLoading(false) } })
    return () => { active = false }
  }, [api, applied, page, pageSize, refresh])

  const pages = Math.max(1, Math.ceil(total / pageSize))
  const invalidRange = !!filters.from && !!filters.to && filters.from > filters.to
  const search = (e: React.FormEvent) => { e.preventDefault(); if (invalidRange) return; setLoading(true); setPage(1); setApplied(filters) }
  const clear = () => { const empty = { user: '', result: '', from: '', to: '' }; setLoading(true); setFilters(empty); setApplied(empty); setPage(1) }
  const exportCsv = () => {
    const a = document.createElement('a')
    a.href = URL.createObjectURL(new Blob([auditCsv(items)], { type: 'text/csv;charset=utf-8' }))
    a.download = 'bitacora-eventos-auditables.csv'; a.click(); URL.revokeObjectURL(a.href)
  }

  return <section className="system-event-log">
    <header><div><p className="eyebrow">Trazabilidad institucional</p><h3>Bitácora de eventos auditables</h3><p>Registro cronológico de accesos y acciones. Los eventos son de solo lectura y no pueden modificarse ni eliminarse desde el sistema.</p></div><span className="system-demo-badge">Inmutable</span></header>
    {error && <div className="error-banner" role="alert">{error}</div>}
    <form className="system-event-toolbar" onSubmit={search} aria-label="Filtros de la bitácora">
      <label><span>Usuario</span><input type="search" value={filters.user} onChange={e => setFilters({ ...filters, user: e.target.value })} placeholder="Nombre del usuario" /></label>
      <label><span>Desde</span><input type="date" value={filters.from} max={filters.to || undefined} onChange={e => setFilters({ ...filters, from: e.target.value })} /></label>
      <label><span>Hasta</span><input type="date" value={filters.to} min={filters.from || undefined} onChange={e => setFilters({ ...filters, to: e.target.value })} /></label>
      <label><span>Resultado</span><select value={filters.result} onChange={e => setFilters({ ...filters, result: e.target.value })}><option value="">Todos</option><option value="success">Satisfactorio</option><option value="rejected">No satisfactorio</option><option value="observed">Observado</option></select></label>
      <div className="system-event-actions">
        <button type="submit" disabled={invalidRange}>Buscar</button>
        <button type="button" className="secondary" onClick={clear}>Limpiar</button>
        <button type="button" className="secondary" onClick={() => { setLoading(true); setRefresh(n => n + 1) }}>Refrescar</button>
        <button type="button" className="secondary" onClick={exportCsv} disabled={items.length === 0}>Exportar CSV</button>
      </div>
      {invalidRange && <p className="system-event-hint" role="alert">La fecha «Desde» no puede ser posterior a «Hasta».</p>}
    </form>
    <div className="system-event-table"><table>
      <thead><tr><th>Fecha y hora</th><th>Usuario / IP</th><th>Menú / submenú</th><th>Acción resumida</th><th>Detalle técnico</th><th>Resultado</th></tr></thead>
      <tbody>
        {items.map(x => <tr key={x.id}>
          <td>{new Date(x.occurredAtUtc).toLocaleString('es-CL')}</td>
          <td><strong>{x.user}</strong><small>{x.ipAddress}</small></td>
          <td><strong>{x.menu}</strong><small>{x.submenu}</small></td>
          <td>{x.summary}</td>
          <td><code>{x.action}</code><small>{x.correlationId}</small></td>
          <td><span className={`system-event-result ${x.result}`}>{RESULT_LABEL[x.result]}</span></td>
        </tr>)}
        {!loading && items.length === 0 && <tr><td colSpan={6}>No hay eventos para los filtros elegidos.</td></tr>}
      </tbody>
    </table></div>
    <nav className="system-event-pager" aria-label="Páginas de la bitácora">
      <span aria-live="polite">{loading ? 'Cargando…' : `Total de registros: ${total}`}</span>
      <label><span>Filas por página</span><select value={pageSize} onChange={e => { setLoading(true); setPageSize(Number(e.target.value)); setPage(1) }}>{PAGE_SIZES.map(n => <option key={n} value={n}>{n}</option>)}</select></label>
      <button type="button" className="secondary" disabled={page <= 1} onClick={() => { setLoading(true); setPage(page - 1) }}>Anterior</button>
      <span>Página {page} de {pages}</span>
      <button type="button" className="secondary" disabled={page >= pages} onClick={() => { setLoading(true); setPage(page + 1) }}>Siguiente</button>
    </nav>
  </section>
}
