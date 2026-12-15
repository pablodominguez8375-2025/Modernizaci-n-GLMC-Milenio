import { useEffect, useState } from 'react'
import type { OrderOffice, OrderOfficeCatalog, PmgmApiClient } from './api/pmgmApi'

export default function OrderOfficePage({ api }: { api: PmgmApiClient }) {
  const [data, setData] = useState<OrderOfficeCatalog>({ offices: [], officeOptions: [] })
  const [message, setMessage] = useState('')
  const [draft, setDraft] = useState({ memberId: '', officeCode: '', startDate: '', reason: '', supportType: 'decreto', supportReference: '', supportDate: '', supportAuthority: '' })
  const load = () => api.getOrderOfficeCatalog().then(setData).catch(e => setMessage(e instanceof Error ? e.message : 'No fue posible cargar los cargos.'))
  useEffect(() => { void load() }, [api])
  const save = async () => {
    setMessage('')
    try { await api.registerOrderOffice({ ...draft, endDate: null }); setMessage('Cargo de la Orden registrado.'); setDraft({ ...draft, memberId: '', reason: '', supportReference: '', supportDate: '', supportAuthority: '' }); await load() }
    catch (e) { setMessage(e instanceof Error ? e.message : 'No fue posible registrar el cargo.') }
  }
  return <section className="panel" aria-labelledby="order-office-title">
    <p className="eyebrow">Gran Logia · registro institucional</p><h1 id="order-office-title">Cargos de la Orden</h1>
    <p>Seleccione el Hermano y el cargo del catálogo. El respaldo normativo queda obligatorio y auditado.</p>
    <div className="system-check-grid">
      <label><span>Identificador del Hermano</span><input value={draft.memberId} onChange={e => setDraft({ ...draft, memberId: e.target.value })} placeholder="ID del hermano" /></label>
      <label><span>Cargo</span><select value={draft.officeCode} onChange={e => setDraft({ ...draft, officeCode: e.target.value })}><option value="">Seleccione…</option>{data.officeOptions.map(o => <option key={o.code} value={o.code}>{o.name}</option>)}</select></label>
      <label><span>Desde</span><input type="date" value={draft.startDate} onChange={e => setDraft({ ...draft, startDate: e.target.value })} /></label>
      <label><span>Motivo</span><input minLength={10} maxLength={500} value={draft.reason} onChange={e => setDraft({ ...draft, reason: e.target.value })} /></label>
      <label><span>Tipo de respaldo</span><select value={draft.supportType} onChange={e => setDraft({ ...draft, supportType: e.target.value })}>{['decreto', 'resolucion', 'acta', 'autorizacion'].map(x => <option key={x}>{x}</option>)}</select></label>
      <label><span>Referencia</span><input maxLength={160} value={draft.supportReference} onChange={e => setDraft({ ...draft, supportReference: e.target.value })} /></label>
      <label><span>Fecha del respaldo</span><input type="date" value={draft.supportDate} onChange={e => setDraft({ ...draft, supportDate: e.target.value })} /></label>
      <label><span>Autoridad</span><input maxLength={200} value={draft.supportAuthority} onChange={e => setDraft({ ...draft, supportAuthority: e.target.value })} /></label>
    </div>
    <button type="button" onClick={() => void save()} disabled={!draft.memberId || !draft.officeCode || !draft.startDate}>Registrar cargo</button>
    {message && <p role="status">{message}</p>}
    <h2>Cargos vigentes y cerrados</h2><ul>{data.offices.map((office: OrderOffice) => <li key={office.id}>{office.officeType} · {office.member ?? office.memberId} · desde {office.startDate ?? '—'}{office.endDate ? ` · hasta ${office.endDate}` : ' · vigente'}</li>)}</ul>
  </section>
}
