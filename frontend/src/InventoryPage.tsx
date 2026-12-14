import { useCallback, useEffect, useMemo, useState, type FormEvent, type ReactNode } from 'react'
import { RowMenu } from './actionKit'
import { organizationDisplayName } from './displayFormat'
import type { PmgmApiClient } from './api/pmgmApi'
import {
  inventoryAcquisitionLabels, inventoryCategoryLabels, inventoryConditionLabels, inventoryDisposalLabels,
  type InventoryAcquisition, type InventoryCategory, type InventoryCondition, type InventoryDisposal, type InventoryFilter,
  type InventoryItem, type InventoryList, type LodgeInventoryApiClient,
} from './api/lodgeInventoryApi'

interface Props {
  api: PmgmApiClient
  inventoryApi: LodgeInventoryApiClient
  /** Quien lleva el inventario (Maestro de Ceremonias) puede registrar; los demás perfiles solo consultan. */
  canManage: boolean
}

interface Draft { name: string; description: string; category: InventoryCategory; quantity: string; condition: InventoryCondition; acquisitionKind: InventoryAcquisition; acquiredOn: string; evidenceReference: string }
const emptyDraft: Draft = { name: '', description: '', category: 'furniture', quantity: '1', condition: 'good', acquisitionKind: 'purchase', acquiredOn: '', evidenceReference: '' }

const today = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date())
const message = (reason: unknown) => reason instanceof Error ? reason.message : 'No fue posible completar la operación.'
const formatDate = (value: string | null) => value ? value.split('-').reverse().join('-') : '—'

function Field({ label, children, wide = false }: { label: string; children: ReactNode; wide?: boolean }) {
  return <label className={wide ? 'inventory-field wide' : 'inventory-field'}><span>{label}</span>{children}</label>
}

export default function InventoryPage({ api, inventoryApi, canManage }: Props) {
  const [workshops, setWorkshops] = useState<{ id: string; name: string; number?: number | string | null }[]>([])
  const [organizationId, setOrganizationId] = useState('')
  const [filter, setFilter] = useState<InventoryFilter>('active')
  const [list, setList] = useState<InventoryList | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [mode, setMode] = useState<'none' | 'create' | 'edit' | 'dispose'>('none')
  const [target, setTarget] = useState<InventoryItem | null>(null)
  const [draft, setDraft] = useState<Draft>(emptyDraft)
  const [disposal, setDisposal] = useState<{ kind: InventoryDisposal; date: string; note: string }>({ kind: 'deterioration', date: '', note: '' })
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    let active = true
    api.getOrganizationOptions()
      .then(response => {
        if (!active) return
        const items = response.items.filter(item => item.type.toLowerCase() === 'workshop')
        setWorkshops(items)
        setOrganizationId(current => current || items[0]?.id || '')
        if (items.length === 0) setLoading(false)
      })
      .catch(reason => { if (active) { setError(message(reason)); setLoading(false) } })
    return () => { active = false }
  }, [api])

  const load = useCallback(() => {
    if (!organizationId) return
    setLoading(true)
    setError(null)
    inventoryApi.list(organizationId, filter)
      .then(setList)
      .catch(reason => setError(message(reason)))
      .finally(() => setLoading(false))
  }, [inventoryApi, organizationId, filter])
  useEffect(() => { load() }, [load])

  const editable = canManage && (list?.canManage ?? true)
  const close = () => { setMode('none'); setTarget(null); setDraft(emptyDraft) }
  const rows = useMemo(() => list?.items ?? [], [list])

  const openEdit = (item: InventoryItem) => {
    setTarget(item); setMode('edit'); setNotice(null)
    setDraft({ name: item.name, description: item.description ?? '', category: item.category, quantity: String(item.quantity), condition: item.condition, acquisitionKind: item.acquisitionKind, acquiredOn: item.acquiredOn ?? '', evidenceReference: item.evidenceReference ?? '' })
  }
  const openDispose = (item: InventoryItem) => { setTarget(item); setMode('dispose'); setNotice(null); setDisposal({ kind: 'deterioration', date: today(), note: '' }) }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setSaving(true); setError(null); setNotice(null)
    try {
      if (mode === 'dispose' && target) {
        await inventoryApi.dispose(organizationId, target.id, { disposalKind: disposal.kind, disposedOn: disposal.date, disposalNote: disposal.note })
        setNotice(`Se registró la baja de «${target.name}».`)
      } else {
        const input = {
          name: draft.name, description: draft.description || null, category: draft.category, quantity: Number(draft.quantity), condition: draft.condition,
          acquisitionKind: draft.acquisitionKind, acquiredOn: draft.acquisitionKind === 'initial' ? null : draft.acquiredOn || null, evidenceReference: draft.evidenceReference || null,
        }
        if (mode === 'edit' && target) { await inventoryApi.update(organizationId, target.id, input); setNotice(`Se actualizó «${draft.name.trim()}».`) }
        else { await inventoryApi.create(organizationId, input); setNotice(`Se registró el alta de «${draft.name.trim()}».`) }
      }
      close()
      load()
    } catch (reason) { setError(message(reason)) } finally { setSaving(false) }
  }

  const workshopName = workshops.find(item => item.id === organizationId)
  return <>
    <section className="page-heading">
      <div>
        <p className="eyebrow">Taller</p>
        <h1>Inventario del Taller</h1>
        <p>Bienes del Taller con su alta (compra o donación), su estado y su baja (deterioro, donación a otro Taller o extravío). {editable ? 'Lo lleva el Maestro de Ceremonias.' : 'Vista de consulta.'}</p>
      </div>
      {list && <div className="notification-summary">
        <span><strong>{list.activeItems}</strong> bienes vigentes</span>
        <span><strong>{list.activeUnits}</strong> unidades</span>
        <span><strong>{list.disposedItems}</strong> dados de baja</span>
      </div>}
    </section>

    {error && <div className="error-banner" role="alert"><strong>No fue posible completar la operación.</strong><span>{error}</span></div>}
    {notice && <div className="panel" role="status"><strong>{notice}</strong></div>}

    <section className="panel inventory-toolbar">
      {workshops.length > 1 && <label className="inventory-field"><span>Taller</span>
        <select value={organizationId} onChange={event => { setOrganizationId(event.target.value); close() }}>
          {workshops.map(item => <option key={item.id} value={item.id}>{organizationDisplayName(item.name, item.number)}</option>)}
        </select></label>}
      <div className="segmented-control" role="group" aria-label="Filtrar bienes">
        <button type="button" className={filter === 'active' ? 'active' : ''} onClick={() => setFilter('active')}>Vigentes</button>
        <button type="button" className={filter === 'disposed' ? 'active' : ''} onClick={() => setFilter('disposed')}>Dados de baja</button>
        <button type="button" className={filter === 'all' ? 'active' : ''} onClick={() => setFilter('all')}>Todos</button>
      </div>
      {editable && mode === 'none' && <button type="button" className="action-trigger primary" onClick={() => { setMode('create'); setDraft({ ...emptyDraft, acquiredOn: today() }); setNotice(null) }}>Registrar alta</button>}
    </section>

    {mode !== 'none' && editable && <form className="panel inventory-form" onSubmit={submit} aria-label={mode === 'dispose' ? 'Registrar baja' : mode === 'edit' ? 'Editar bien' : 'Registrar alta'}>
      <h2>{mode === 'dispose' ? `Registrar baja · ${target?.name ?? ''}` : mode === 'edit' ? `Editar · ${target?.name ?? ''}` : 'Registrar alta de un bien'}</h2>
      {mode === 'dispose' ? <div className="form-grid">
        <Field label="Motivo de la baja"><select value={disposal.kind} onChange={event => setDisposal({ ...disposal, kind: event.target.value as InventoryDisposal })}>
          {(Object.keys(inventoryDisposalLabels) as InventoryDisposal[]).map(key => <option key={key} value={key}>{inventoryDisposalLabels[key]}</option>)}</select></Field>
        <Field label="Fecha de la baja"><input type="date" required max={today()} value={disposal.date} onChange={event => setDisposal({ ...disposal, date: event.target.value })} /></Field>
        <Field wide label={disposal.kind === 'donation' ? 'Taller que recibe el bien' : 'Descripción (opcional)'}><input maxLength={500} required={disposal.kind === 'donation'} value={disposal.note} onChange={event => setDisposal({ ...disposal, note: event.target.value })} /></Field>
      </div> : <div className="form-grid">
        <Field wide label="Nombre del bien"><input required minLength={2} maxLength={200} value={draft.name} onChange={event => setDraft({ ...draft, name: event.target.value })} /></Field>
        <Field label="Categoría"><select value={draft.category} onChange={event => setDraft({ ...draft, category: event.target.value as InventoryCategory })}>
          {(Object.keys(inventoryCategoryLabels) as InventoryCategory[]).map(key => <option key={key} value={key}>{inventoryCategoryLabels[key]}</option>)}</select></Field>
        <Field label="Cantidad"><input type="number" required min={1} step={1} value={draft.quantity} onChange={event => setDraft({ ...draft, quantity: event.target.value })} /></Field>
        <Field label="Estado"><select value={draft.condition} onChange={event => setDraft({ ...draft, condition: event.target.value as InventoryCondition })}>
          {(Object.keys(inventoryConditionLabels) as InventoryCondition[]).map(key => <option key={key} value={key}>{inventoryConditionLabels[key]}</option>)}</select></Field>
        {mode === 'create' && <>
          <Field label="Origen"><select value={draft.acquisitionKind} onChange={event => setDraft({ ...draft, acquisitionKind: event.target.value as InventoryAcquisition })}>
            {(Object.keys(inventoryAcquisitionLabels) as InventoryAcquisition[]).map(key => <option key={key} value={key}>{inventoryAcquisitionLabels[key]}</option>)}</select></Field>
          {draft.acquisitionKind !== 'initial' && <Field label="Fecha de adquisición"><input type="date" required max={today()} value={draft.acquiredOn} onChange={event => setDraft({ ...draft, acquiredOn: event.target.value })} /></Field>}
        </>}
        <Field wide label="Descripción (opcional)"><input maxLength={1000} value={draft.description} onChange={event => setDraft({ ...draft, description: event.target.value })} /></Field>
        <Field wide label="Referencia de respaldo (factura, acta; opcional)"><input maxLength={500} value={draft.evidenceReference} onChange={event => setDraft({ ...draft, evidenceReference: event.target.value })} /></Field>
      </div>}
      {mode === 'create' && draft.acquisitionKind === 'initial' && <p className="field-hint">Los bienes anteriores al sistema se registran sin fecha: no se inventa una historia desconocida.</p>}
      <div className="inventory-form-actions">
        <button type="submit" className="action-trigger primary" disabled={saving}>{saving ? 'Guardando…' : mode === 'dispose' ? 'Registrar baja' : 'Guardar'}</button>
        <button type="button" className="action-trigger secondary" onClick={close} disabled={saving}>Cancelar</button>
      </div>
    </form>}

    <section className="panel" aria-live="polite">
      {loading ? <div className="loading-rows"><span /><span /><span /></div> : rows.length === 0
        ? <div className="empty-state"><strong>{filter === 'disposed' ? 'No hay bajas registradas.' : 'Aún no hay bienes registrados.'}</strong><span>{editable ? 'Use «Registrar alta» para comenzar el inventario de ' : 'El Maestro de Ceremonias aún no registra bienes de '}{workshopName ? organizationDisplayName(workshopName.name, workshopName.number) : 'su Taller'}.</span></div>
        : <div className="table-scroll"><table className="treasury-table">
          <caption className="sr-only">Bienes del Taller</caption>
          <thead><tr><th>Bien</th><th>Categoría</th><th>Cant.</th><th>Estado</th><th>Origen</th><th>Adquirido</th>{filter !== 'active' && <th>Baja</th>}{editable && <th><span className="sr-only">Acciones</span></th>}</tr></thead>
          <tbody>{rows.map(item => <tr key={item.id}>
            <td><strong>{item.name}</strong>{item.description && <small className="inventory-note">{item.description}</small>}{item.evidenceReference && <small className="inventory-note">Respaldo: {item.evidenceReference}</small>}</td>
            <td>{inventoryCategoryLabels[item.category] ?? item.category}</td>
            <td>{item.quantity}</td>
            <td><span className={`status-pill ${item.condition === 'deteriorated' ? 'attention' : 'active'}`}>{inventoryConditionLabels[item.condition] ?? item.condition}</span></td>
            <td>{inventoryAcquisitionLabels[item.acquisitionKind] ?? item.acquisitionKind}</td>
            <td>{formatDate(item.acquiredOn)}</td>
            {filter !== 'active' && <td>{item.status === 'disposed' ? <>{inventoryDisposalLabels[item.disposalKind as InventoryDisposal] ?? 'Baja'} · {formatDate(item.disposedOn)}{item.disposalNote && <small className="inventory-note">{item.disposalNote}</small>}</> : '—'}</td>}
            {editable && <td>{item.status === 'active' && <RowMenu items={[{ label: 'Editar', onSelect: () => openEdit(item) }, { label: 'Registrar baja', onSelect: () => openDispose(item) }]} />}</td>}
          </tr>)}</tbody>
        </table></div>}
    </section>
  </>
}
