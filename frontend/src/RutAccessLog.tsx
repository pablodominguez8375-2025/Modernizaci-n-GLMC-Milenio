import { useState } from 'react'
import type { RutAccessEntry } from './api/membershipApi'
import { rutRevealReasons } from './MaskedRut'

const reasonLabel = (code: string | null) => rutRevealReasons.find(r => r.code === code)?.label ?? 'Motivo no registrado'
const when = (iso: string) => new Date(iso).toLocaleString('es-CL', { dateStyle: 'medium', timeStyle: 'short' })

/** Transparencia: el propio Hermano ve quién abrió su RUT completo con «Ver completo», cuándo y con qué motivo. */
export default function RutAccessLog({ load }: { load: () => Promise<RutAccessEntry[]> }) {
  const [items, setItems] = useState<RutAccessEntry[] | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const open = async () => {
    setBusy(true); setError('')
    try { setItems(await load()) } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible consultar los accesos a tu RUT.') } finally { setBusy(false) }
  }
  return <div className="rut-access-log">
    {items === null
      ? <button type="button" className="secondary-action" disabled={busy} onClick={() => void open()}>{busy ? 'Consultando…' : '¿Quién ha visto mi RUT?'}</button>
      : <section aria-label="Quién ha visto mi RUT">
        <h3>Quién ha visto mi RUT completo</h3>
        {items.length === 0
          ? <p className="muted">Nadie ha abierto tu RUT completo.</p>
          : <table className="rut-access-table"><thead><tr><th>Fecha</th><th>Quién</th><th>Motivo</th></tr></thead>
            <tbody>{items.map((x, i) => <tr key={`${x.occurredAtUtc}-${i}`}><td>{when(x.occurredAtUtc)}</td><td>{x.actor}</td><td>{reasonLabel(x.reason)}</td></tr>)}</tbody></table>}
        <p className="muted">Cada vez que alguien con autorización pulsa «Ver completo» queda registrado con su nombre y el motivo.</p>
      </section>}
    {error && <p role="alert" className="form-error">{error}</p>}
  </div>
}
