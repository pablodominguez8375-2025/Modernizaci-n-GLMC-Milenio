import { useCallback, useEffect, useState } from 'react'
import DelegationsPanel from './DelegationsPanel'
import './delegations.css'
import type { OrderOffice, OrderOfficeCatalog, OrderOfficeMember, PmgmApiClient } from './api/pmgmApi'

const emptyDraft = { memberId: '', officeCode: '', startDate: '', endDate: '', reason: '', supportType: 'decreto', supportReference: '', supportDate: '', supportAuthority: '' }

/** Registro de cargos de la Orden. Con `canEdit` en falso es una consulta de solo lectura (Gran Tesorería, Gran Hospitalaria y cargos de Taller). */
export default function OrderOfficePage({ api, canEdit = true }: { api: PmgmApiClient; canEdit?: boolean }) {
  const [data, setData] = useState<OrderOfficeCatalog>({ offices: [], officeOptions: [] })
  const [message, setMessage] = useState('')
  const [draft, setDraft] = useState(emptyDraft)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [query, setQuery] = useState('')
  const [results, setResults] = useState<OrderOfficeMember[]>([])
  const [picked, setPicked] = useState<OrderOfficeMember | null>(null)
  const [closing, setClosing] = useState<{ id: string; endDate: string; reason: string } | null>(null)
  const [revision, setRevision] = useState(0)
  const load = useCallback(() => api.getOrderOfficeCatalog().then(setData).catch(e => setMessage(e instanceof Error ? e.message : 'No fue posible cargar los cargos.')), [api])
  useEffect(() => { void load() }, [load])
  const names = new Map(data.officeOptions.map(o => [o.code, o.name]))
  const search = async () => {
    setMessage('')
    try { setResults(await api.searchOrderOfficeMembers(query)) } catch (e) { setMessage(e instanceof Error ? e.message : 'No fue posible buscar Hermanos.') }
  }
  const reset = () => { setDraft(emptyDraft); setEditingId(null); setPicked(null); setQuery(''); setResults([]) }
  const save = async () => {
    setMessage('')
    try {
      const payload = { ...draft, endDate: draft.endDate || null }
      if (editingId) await api.updateOrderOffice(editingId, payload); else await api.registerOrderOffice(payload)
      setMessage(editingId ? 'Cargo de la Orden actualizado.' : 'Cargo de la Orden registrado.')
      reset(); await load(); setRevision(x => x + 1)
    } catch (e) { setMessage(e instanceof Error ? e.message : 'No fue posible guardar el cargo.') }
  }
  const edit = (o: OrderOffice) => {
    setEditingId(o.id); setPicked({ id: o.memberId, name: o.member ?? o.memberId }); setResults([])
    setDraft({ memberId: o.memberId, officeCode: o.officeType, startDate: o.startDate ?? '', endDate: o.endDate ?? '', reason: o.reason ?? '', supportType: o.supportType ?? 'decreto', supportReference: o.supportReference ?? '', supportDate: o.supportDate ?? '', supportAuthority: o.supportAuthority ?? '' })
  }
  const confirmClose = async () => {
    if (!closing) return
    setMessage('')
    try { await api.closeOrderOffice(closing.id, { endDate: closing.endDate || null, reason: closing.reason || null }); setClosing(null); setMessage('Cargo cerrado.'); await load(); setRevision(x => x + 1) }
    catch (e) { setMessage(e instanceof Error ? e.message : 'No fue posible cerrar el cargo.') }
  }
  const today = new Date().toISOString().slice(0, 10)
  const isOpen = (o: OrderOffice) => !o.endDate || o.endDate > today
  return <>
  <section className="panel" aria-labelledby="order-office-title">
    <p className="eyebrow">Gran Logia · registro institucional</p><h1 id="order-office-title">Cargos de la Orden</h1>
    {canEdit ? <>
    <p>Busque al Hermano por nombre y elija el cargo del catálogo. El respaldo normativo es obligatorio y queda auditado. Un Hermano puede sumar cargos de Taller y de la Orden.</p>
    <div className="system-check-grid">
      <label><span>Buscar Hermano (nombre)</span><input value={query} onChange={e => setQuery(e.target.value)} placeholder="Al menos 2 letras" disabled={!!editingId} /></label>
      <div><button type="button" onClick={() => void search()} disabled={query.trim().length < 2 || !!editingId}>Buscar</button></div>
      {picked
        ? <p role="status">Hermano seleccionado: <strong>{picked.name}</strong>{!editingId && <> <button type="button" onClick={() => { setPicked(null); setDraft({ ...draft, memberId: '' }) }}>Cambiar</button></>}</p>
        : results.length > 0 && <ul aria-label="Resultados de la búsqueda">{results.map(m => <li key={m.id}>{m.name}{m.institutionalNumber ? ` · N.º ${m.institutionalNumber}` : ''} <button type="button" onClick={() => { setPicked(m); setDraft({ ...draft, memberId: m.id }); setResults([]) }}>Elegir</button></li>)}</ul>}
      <label><span>Cargo</span><select value={draft.officeCode} onChange={e => setDraft({ ...draft, officeCode: e.target.value })}><option value="">Seleccione…</option>{data.officeOptions.map(o => <option key={o.code} value={o.code}>{o.name}</option>)}</select></label>
      <label><span>Desde</span><input type="date" value={draft.startDate} onChange={e => setDraft({ ...draft, startDate: e.target.value })} /></label>
      <label><span>Hasta (opcional)</span><input type="date" value={draft.endDate} onChange={e => setDraft({ ...draft, endDate: e.target.value })} /></label>
      <label><span>Motivo</span><input minLength={10} maxLength={500} value={draft.reason} onChange={e => setDraft({ ...draft, reason: e.target.value })} /></label>
      <label><span>Tipo de respaldo</span><select value={draft.supportType} onChange={e => setDraft({ ...draft, supportType: e.target.value })}>{['decreto', 'resolucion', 'acta', 'autorizacion'].map(x => <option key={x}>{x}</option>)}</select></label>
      <label><span>Referencia</span><input maxLength={160} value={draft.supportReference} onChange={e => setDraft({ ...draft, supportReference: e.target.value })} /></label>
      <label><span>Fecha del respaldo</span><input type="date" value={draft.supportDate} onChange={e => setDraft({ ...draft, supportDate: e.target.value })} /></label>
      <label><span>Autoridad</span><input maxLength={200} value={draft.supportAuthority} onChange={e => setDraft({ ...draft, supportAuthority: e.target.value })} /></label>
    </div>
    <button type="button" onClick={() => void save()} disabled={!draft.memberId || !draft.officeCode || !draft.startDate}>{editingId ? 'Guardar cambios' : 'Registrar cargo'}</button>
    {editingId && <button type="button" onClick={reset}>Cancelar edición</button>}
    </> : <p>Consulta de los cargos vigentes y cerrados de la Orden. Los registran Régimen Interior, la Gran Secretaría y la Gran Maestría.</p>}
    {message && <p role="status">{message}</p>}
    {canEdit && closing && <div role="group" aria-label="Cerrar cargo"><label><span>Fecha de término (vacía = hoy)</span><input type="date" value={closing.endDate} onChange={e => setClosing({ ...closing, endDate: e.target.value })} /></label>
      <label><span>Motivo del cierre (opcional)</span><input maxLength={500} value={closing.reason} onChange={e => setClosing({ ...closing, reason: e.target.value })} /></label>
      <button type="button" onClick={() => void confirmClose()}>Confirmar cierre</button> <button type="button" onClick={() => setClosing(null)}>Cancelar</button></div>}
    <h2>Cargos vigentes y cerrados</h2>
    {data.offices.length === 0 ? <p>Aún no hay cargos de la Orden registrados.</p> : <ul>{data.offices.map((o: OrderOffice) => <li key={o.id}>{names.get(o.officeType) ?? o.officeType} · {o.member ?? o.memberId} · desde {o.startDate ?? '—'}{o.endDate ? ` · hasta ${o.endDate}` : ''} · {isOpen(o) ? 'vigente' : 'cerrado'}
      {canEdit && <>{' '}<button type="button" onClick={() => edit(o)}>Editar</button></>}{canEdit && isOpen(o) && <> <button type="button" onClick={() => setClosing({ id: o.id, endDate: '', reason: '' })}>Cerrar</button></>}</li>)}</ul>}
  </section>
  <DelegationsPanel api={api} canEdit={canEdit} revision={revision} />
  </>
}
