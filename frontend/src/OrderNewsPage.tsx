import { useCallback, useEffect, useState } from 'react'
import type { MuseumEntry, PmgmApiClient } from './api/pmgmApi'
import type { OrderNewsClient } from './api/orderNews'
import MuseumAdmin from './MuseumAdmin'
import { NewsList, MuseumReader } from './MuseumPage'
import './museum.css'

const errorText = (e: unknown, fallback: string) => e instanceof Error ? e.message : fallback

/** Comunicaciones → Novedades: noticias escritas que se leen en pantalla. Las escribe Comunicaciones con el mismo editor del Museo. */
export default function OrderNewsPage({ api, canManage }: { api: PmgmApiClient; canManage: boolean }) {
  const [client, setClient] = useState<OrderNewsClient | null>(null)
  const [items, setItems] = useState<MuseumEntry[] | null>(null)
  const [open, setOpen] = useState<MuseumEntry | null>(null)
  const [managing, setManaging] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    let live = true
    api.orderNews().then(c => { if (live) setClient(c) }).catch(e => { if (live) setError(errorText(e, 'No fue posible cargar las novedades.')) })
    return () => { live = false }
  }, [api])
  const load = useCallback(async () => {
    if (!client) return
    try { setItems(await client.getMuseumEntries()); setError('') } catch (e) { setItems([]); setError(errorText(e, 'No fue posible cargar las novedades.')) }
  }, [client])
  useEffect(() => { void load() }, [load])

  const show = async (entry: MuseumEntry) => {
    if (!client) return
    try { setOpen(await client.getMuseumEntry(entry.id)); setError('') } catch (e) { setError(errorText(e, 'No fue posible abrir la novedad.')) }
  }

  return <div className="museum-page">
    <section className="page-heading"><div><p className="eyebrow">Comunicaciones</p><h1>Novedades</h1><p>{managing ? 'Escriba, corrija y publique las novedades de nuestra Orden.' : 'Noticias de nuestra Orden para leer aquí mismo.'}</p></div>
      {canManage && client && <button type="button" className="primary-action" onClick={() => { setManaging(!managing); setOpen(null) }}>{managing ? 'Volver a las novedades' : 'Administrar novedades'}</button>}
    </section>
    {error && <div className="error-banner" role="alert"><strong>Novedades</strong><span>{error}</span></div>}
    {managing && canManage && client ? <MuseumAdmin api={client} files={client.files} onChanged={load} orderNews />
      : open && client ? <MuseumReader entry={open} files={client.files} onBack={() => setOpen(null)} />
        : items === null ? !error && <p className="muted" role="status">Cargando las novedades…</p>
          : <NewsList items={items} onOpen={show} />}
  </div>
}
