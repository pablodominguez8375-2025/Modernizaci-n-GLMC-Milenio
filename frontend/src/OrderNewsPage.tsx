import { useCallback, useEffect, useState } from 'react'
import type { MuseumEntry, PmgmApiClient } from './api/pmgmApi'
import type { OrderNewsClient } from './api/orderNews'
import MuseumAdmin from './MuseumAdmin'
import { NewsList, MuseumReader } from './MuseumPage'
import './museum.css'

const errorText = (e: unknown, fallback: string) => e instanceof Error ? e.message : fallback

/** Categoría Novedades de Comunicaciones (el encabezado lo pone CommunicationsPage): noticias escritas que se leen en pantalla. Las escribe Comunicaciones con el mismo editor del Museo. */
export default function OrderNewsPage({ api, canManage, openId = null }: { api: PmgmApiClient; canManage: boolean; openId?: string | null }) {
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

  const showId = useCallback(async (id: string) => {
    if (!client) return
    try { setOpen(await client.getMuseumEntry(id)); setError('') } catch (e) { setError(errorText(e, 'No fue posible abrir la novedad.')) }
  }, [client])
  const show = (entry: MuseumEntry) => { void showId(entry.id) }
  // Al llegar desde un aviso se abre directamente la novedad avisada.
  useEffect(() => { if (openId) void showId(openId) }, [openId, showId])

  return <div className="museum-page">
    {canManage && client && <div className="button-row news-toolbar"><button type="button" className={managing ? 'secondary-action' : 'primary-action'} onClick={() => { setManaging(!managing); setOpen(null) }}>{managing ? 'Volver a las novedades' : 'Administrar novedades'}</button></div>}
    {error && <div className="error-banner" role="alert"><strong>Novedades</strong><span>{error}</span></div>}
    {managing && canManage && client ? <MuseumAdmin api={client} files={client.files} onChanged={load} orderNews />
      : open && client ? <MuseumReader entry={open} files={client.files} onBack={() => setOpen(null)} />
        : items === null ? !error && <p className="muted" role="status">Cargando las novedades…</p>
          : <NewsList items={items} onOpen={show} />}
  </div>
}
