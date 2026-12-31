import { useCallback, useEffect, useState } from 'react'
import type { DelegateRow, Delegation, DelegationsClient, WorkshopCity } from './api/delegations'
import type { PmgmApiClient } from './api/pmgmApi'

const messageOf = (e: unknown, fallback: string) => e instanceof Error ? e.message : fallback

/**
 * Delegaciones de la Orden: nombre y ciudades de cada una, y su asignación a los Delegados Regionales.
 * Con `canEdit` en falso es una consulta. `revision` cambia cuando se registra, edita o cierra un cargo, para releer los Delegados. Una ciudad pertenece a una sola Delegación.
 */
export default function DelegationsPanel({ api, canEdit, revision = 0 }: { api: PmgmApiClient; canEdit: boolean; revision?: number }) {
  const [client, setClient] = useState<DelegationsClient | null>(null)
  const [delegations, setDelegations] = useState<Delegation[]>([])
  const [delegates, setDelegates] = useState<DelegateRow[]>([])
  const [cities, setCities] = useState<WorkshopCity[]>([])
  const [editing, setEditing] = useState<{ id: string | null; name: string; cities: string[]; extra: string } | null>(null)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')

  useEffect(() => { let live = true; void api.delegations().then(c => { if (live) setClient(c) }); return () => { live = false } }, [api])
  const load = useCallback(async () => {
    if (!client) return
    try {
      const [d, p, c] = await Promise.all([client.list(), client.delegates(), canEdit ? client.cities() : Promise.resolve([])])
      setDelegations(d); setDelegates(p); setCities(c); setError('')
    } catch (e) { setError(messageOf(e, 'No fue posible cargar las Delegaciones.')) }
  }, [client, canEdit])
  useEffect(() => { void load() }, [load, revision])

  const run = async (action: () => Promise<void>, done: string) => {
    setMessage(''); setError('')
    try { await action(); setMessage(done); setEditing(null); await load() } catch (e) { setError(messageOf(e, 'No fue posible guardar.')) }
  }
  const save = () => {
    if (!client || !editing) return
    const all = [...editing.cities, ...editing.extra.split(',')]
    const input = { name: editing.name, cities: all }
    return run(() => editing.id ? client.update(editing.id, input) : client.create(input), editing.id ? 'Delegación actualizada.' : 'Delegación creada.')
  }
  const toggleCity = (city: string) => editing && setEditing({ ...editing, cities: editing.cities.includes(city) ? editing.cities.filter(x => x !== city) : [...editing.cities, city] })
  const toggleAssign = (row: DelegateRow, id: string) => client && run(
    () => client.assign(row.officeAssignmentId, row.delegationIds.includes(id) ? row.delegationIds.filter(x => x !== id) : [...row.delegationIds, id]), 'Delegaciones del Delegado actualizadas.')
  const ownedByOther = (city: string, current: string | null) => {
    const owner = cities.find(c => c.city === city)?.delegation
    return owner && owner !== delegations.find(d => d.id === current)?.name ? owner : null
  }

  return <section className="panel" aria-labelledby="delegations-title">
    <h2 id="delegations-title">Delegaciones y Delegados Regionales</h2>
    <p>{canEdit
      ? 'Querido hermano, cree cada Delegación con su nombre y las ciudades que gestiona, y asígnela a los Delegados Regionales. Cada Delegado ve, solo en lectura, los Talleres de las ciudades de sus Delegaciones. Una ciudad solo puede estar en una Delegación.'
      : 'Consulta de las Delegaciones de la Orden, sus ciudades y los Delegados Regionales a cargo.'}</p>
    {error && <p role="alert" className="error-banner">{error}</p>}
    {message && <p role="status">{message}</p>}
    {delegations.length === 0 ? <p>Aún no hay Delegaciones registradas.</p> : <ul>{delegations.map(d => <li key={d.id}>
      <strong>{d.name}</strong>: {d.cities.length ? d.cities.join(', ') : 'sin ciudades asignadas'}
      {canEdit && <> <button type="button" onClick={() => setEditing({ id: d.id, name: d.name, cities: d.cities, extra: '' })}>Editar</button>
        <button type="button" onClick={() => { if (client && window.confirm(`¿Dar de baja la Delegación «${d.name}»? Se liberan sus ciudades y se quita de los Delegados.`)) void run(() => client.retire(d.id), 'Delegación dada de baja.') }}>Dar de baja</button></>}
    </li>)}</ul>}
    {canEdit && !editing && <button type="button" onClick={() => setEditing({ id: null, name: '', cities: [], extra: '' })}>Nueva Delegación</button>}
    {canEdit && editing && <div role="group" aria-label={editing.id ? 'Editar Delegación' : 'Nueva Delegación'} className="system-check-grid">
      <label><span>Nombre de la Delegación</span><input maxLength={80} value={editing.name} onChange={e => setEditing({ ...editing, name: e.target.value })} /></label>
      <fieldset className="delegation-cities"><legend>Ciudades de los Talleres</legend>
        {cities.length === 0 ? <p>Aún no hay ciudades registradas en los Talleres.</p> : cities.map(c => {
          const other = ownedByOther(c.city, editing.id)
          return <label key={c.city}><input type="checkbox" checked={editing.cities.includes(c.city)} disabled={!!other} onChange={() => toggleCity(c.city)} /> {c.city} ({c.workshops} {c.workshops === 1 ? 'Taller' : 'Talleres'}){other ? ` · en ${other}` : ''}</label>
        })}
      </fieldset>
      <label><span>Otras ciudades (separadas por coma)</span><input value={editing.extra} onChange={e => setEditing({ ...editing, extra: e.target.value })} placeholder="Por ejemplo, Lima" /></label>
      <div><button type="button" onClick={() => void save()}>{editing.id ? 'Guardar cambios' : 'Crear Delegación'}</button> <button type="button" onClick={() => setEditing(null)}>Cancelar</button></div>
    </div>}
    <h3>Delegados Regionales</h3>
    {delegates.length === 0 ? <p>No hay Delegados Regionales con cargo vigente. Regístrelos en «Cargos de la Orden».</p> : <ul>{delegates.map(r => <li key={r.officeAssignmentId}>
      <strong>{r.member}</strong>: {canEdit
        ? delegations.map(d => <label key={d.id}> <input type="checkbox" checked={r.delegationIds.includes(d.id)} onChange={() => void toggleAssign(r, d.id)} /> {d.name}</label>)
        : (delegations.filter(d => r.delegationIds.includes(d.id)).map(d => d.name).join(', ') || 'sin Delegaciones asignadas')}
    </li>)}</ul>}
  </section>
}
