import ModuleHeading from './ModuleHeading'
import { useCallback, useEffect, useState } from 'react'
import type { MuseumEntry, MuseumKind, PmgmApiClient } from './api/pmgmApi'
import type { DocumentApiClient } from './api/documentApi'
import type { MuseumFile, MuseumFilesClient } from './api/museumFiles'
import './museum.css'
import MuseumAdmin from './MuseumAdmin'
import { NewsMeeting, meetingLabel } from './newsMeeting'
import { MUSEUM_CATEGORIES, lifeSpan, formatDate, MuseumImage, openDocument, MuseumArticle } from './museumShared'
export { MUSEUM_CATEGORIES, MUSEUM_AUDIENCES, audienceName, lifeSpan, formatDate } from './museumShared'
type Tab = 'news' | 'lodge' | 'museumHistory' | 'album' | 'manage'

/** Museo de la Orden: solo lectura para los Hermanos (el servidor entrega lo publicado para su grado); administra «Administración de Museo». */
function useFilesClient(documentApi: DocumentApiClient): MuseumFilesClient | null {
  const [client, setClient] = useState<MuseumFilesClient | null>(null)
  useEffect(() => { let live = true; void documentApi.museumFiles().then(c => { if (live) setClient(c) }); return () => { live = false } }, [documentApi])
  return client
}

function MuseumGallery({ files, items, setError }: { files: MuseumFilesClient; items: MuseumFile[]; setError: (m: string) => void }) {
  if (items.length === 0) return null
  return <section aria-label="Fotografías y documentos"><h3>Fotografías y documentos</h3>
    <ul className="museum-files">{items.map(f => <li key={f.id}>
      {f.kind === 'image' ? <MuseumImage files={files} file={f} /> : <button type="button" className="secondary-action" onClick={() => void openDocument(files, f).catch(e => setError(e instanceof Error ? e.message : 'No fue posible abrir el documento.'))}>Abrir documento PDF</button>}
      <strong>{f.title}</strong>{f.story && <p>{f.story}</p>}{f.credit && <p className="muted">Crédito: {f.credit}</p>}
    </li>)}</ul></section>
}

export default function MuseumPage({ api, documentApi, canManage }: { api: PmgmApiClient; documentApi: DocumentApiClient; canManage: boolean }) {
  const files = useFilesClient(documentApi)
  const [tab, setTab] = useState<Tab>('news')
  const [items, setItems] = useState<MuseumEntry[]>([])
  const [open, setOpen] = useState<MuseumEntry | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    setLoading(true); setError('')
    try { setItems(await api.getMuseumEntries()) } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible cargar el Museo.') } finally { setLoading(false) }
  }, [api])
  useEffect(() => { void load() }, [load])

  const show = async (entry: MuseumEntry) => {
    setError('')
    try { setOpen(await api.getMuseumEntry(entry.id)) } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible abrir el contenido.') }
  }
  const tabs: Array<[Tab, string]> = [['news', 'Novedades'], ['lodge', 'Línea de tiempo'], ['museumHistory', 'Historia del Museo'], ['album', 'Galerías'], ...(canManage ? [['manage', 'Administrar'] as [Tab, string]] : [])]
  const byKind = (kind: MuseumKind) => items.filter(x => x.kind === kind)

  return <div className="museum-page">
    <ModuleHeading api={api} module="museo" eyebrow="Gran Logia Mixta de Chile" title="Museo de la Orden" fallbackText="La historia, las personas destacadas y las noticias del Museo, publicadas para usted según su grado." />
    <div className="museum-tabs" role="tablist" aria-label="Secciones del Museo">
      {tabs.map(([key, label]) => <button key={key} type="button" role="tab" aria-selected={tab === key} className={tab === key ? 'active' : ''} onClick={() => { setTab(key); setOpen(null) }}>{label}</button>)}
    </div>
    {error && <div className="error-banner" role="alert"><strong>Museo</strong><span>{error}</span></div>}
    {tab === 'manage' && canManage
      ? <MuseumAdmin api={api} files={files} onChanged={load} />
      : open ? <MuseumReader entry={open} files={files} onBack={() => setOpen(null)} />
        : loading ? <p className="muted" role="status">Cargando el Museo…</p>
          : tab === 'news' ? <NewsList items={byKind('news')} onOpen={show} />
            : tab === 'album' ? <AlbumList items={byKind('album')} onOpen={show} />
            : tab === 'museumHistory' ? <MuseumHistory api={api} files={files} items={byKind('museum_history')} />
              : <LodgeHistory timeline={byKind('milestone')} people={byKind('person')} onOpen={show} />}
  </div>
}

function Empty({ text }: { text: string }) { return <section className="panel museum-empty"><p>{text}</p></section> }

export function NewsList({ items, onOpen }: { items: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  if (items.length === 0) return <Empty text="Aún no hay novedades publicadas para su grado." />
  return <ul className="museum-list">{items.map(e => <li key={e.id} className="panel">
    <p className="eyebrow">{formatDate(e.publishedAtUtc)}</p><h2>{e.title}</h2>{e.summary && <p>{e.summary}</p>}
    {meetingLabel(e) && <p className="news-meeting-line"><strong>Evento presencial:</strong> {meetingLabel(e)}{e.meetingPlace ? ` · ${e.meetingPlace}` : ''}</p>}
    <button type="button" className="secondary-action" onClick={() => onOpen(e)}>Leer</button>
  </li>)}</ul>
}

function AlbumList({ items, onOpen }: { items: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  if (items.length === 0) return <Empty text="Aún no hay galerías publicadas para su grado." />
  return <ul className="museum-cards">{items.map(e => <li key={e.id} className="panel">
    <h3>{e.title}</h3>{e.summary && <p>{e.summary}</p>}
    <button type="button" className="secondary-action" onClick={() => onOpen(e)}>Ver galería</button>
  </li>)}</ul>
}

/** Año con que una entrada se ubica en la línea de tiempo: el del hito o, en una persona, el de su intervención. Nacimiento y fallecimiento no ubican a nadie: quedan en el texto. */
export const timelineYear = (e: MuseumEntry): number | null => e.eventYear ?? null

/** «1980 – 1982» cuando la intervención tuvo término; si no, solo el año de inicio. */
export const timelineLabel = (e: MuseumEntry): string | null => e.eventYear == null ? null : e.eventYearEnd != null && e.eventYearEnd !== e.eventYear ? `${e.eventYear} – ${e.eventYearEnd}` : String(e.eventYear)

/** Línea de tiempo: hitos y personas destacadas mezclados y ordenados por año (las entradas sin año, al final). */
export function Timeline({ items, onOpen }: { items: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  if (items.length === 0) return <Empty text="Aún no hay hitos históricos de la Gran Logia Mixta ni personas destacadas publicados para su grado." />
  const sorted = [...items].sort((a, b) => (timelineYear(a) ?? Infinity) - (timelineYear(b) ?? Infinity) || (a.kind === b.kind ? 0 : a.kind === 'milestone' ? -1 : 1))
  return <ol className="museum-timeline">{sorted.map(e => {
    const person = e.kind === 'person'
    return <li key={e.id} className={person ? 'museum-timeline-person' : undefined}>
      <span className="museum-year">{timelineLabel(e) ?? 'Sin año'}</span>
      <div className="panel">
        {person && <p className="eyebrow">Persona destacada{e.category && MUSEUM_CATEGORIES[e.category] ? ` · ${MUSEUM_CATEGORIES[e.category]}` : ''}</p>}
        <h3>{e.title}</h3>
        {person && e.eventNote && <p><strong>{e.eventNote}</strong></p>}
        {person && lifeSpan(e) && <p className="eyebrow">{lifeSpan(e)}</p>}
        {e.summary && <p>{e.summary}</p>}
        <button type="button" className="secondary-action" onClick={() => onOpen(e)}>{person ? 'Ver biografía' : 'Ver detalle'}</button>
      </div>
    </li>
  })}</ol>
}

/** Línea de tiempo de la Logia: los hitos y las personas destacadas, juntos y por año. */
function LodgeHistory({ timeline, people, onOpen }: { timeline: MuseumEntry[]; people: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  return <section aria-label="Línea de tiempo"><Timeline items={[...timeline, ...people]} onOpen={onOpen} /></section>
}

/** Historia del Museo: una sola página de texto con fotos, escrita por quien administra el Museo. */
function MuseumHistory({ api, files, items }: { api: PmgmApiClient; files: MuseumFilesClient | null; items: MuseumEntry[] }) {
  const [entry, setEntry] = useState<MuseumEntry | null>(null)
  const [error, setError] = useState('')
  const id = items[0]?.id
  useEffect(() => {
    if (!id) return undefined
    let live = true
    void api.getMuseumEntry(id).then(e => { if (live) setEntry(e) }).catch(e => { if (live) setError(e instanceof Error ? e.message : 'No fue posible abrir la Historia del Museo.') })
    return () => { live = false }
  }, [api, id])
  if (!id) return <Empty text="Aún no se ha publicado la Historia del Museo para su grado." />
  if (error) return <p className="error-banner" role="alert">{error}</p>
  return entry ? <MuseumReader entry={entry} files={files} /> : <p className="muted" role="status">Cargando la Historia del Museo…</p>
}

export function MuseumReader({ entry, files, onBack }: { entry: MuseumEntry; files: MuseumFilesClient | null; onBack?: () => void }) {
  const [items, setItems] = useState<MuseumFile[]>([])
  const [error, setError] = useState('')
  useEffect(() => { if (files) void files.list(entry.id).then(setItems).catch(e => setError(e instanceof Error ? e.message : 'No fue posible cargar los archivos.')) }, [files, entry.id])
  const lead = files ? items.find(f => f.kind === 'image') : undefined
  const rest = lead ? items.filter(f => f.id !== lead.id) : items
  return <article className="panel museum-reader">
    {onBack && <button type="button" className="secondary-action" onClick={onBack}>Volver</button>}
    {error && <p className="error-banner" role="alert">{error}</p>}
    <MuseumArticle entry={entry} meeting={<NewsMeeting entry={entry} />} lead={files && lead ? <><MuseumImage files={files} file={lead} />{(lead.story || lead.credit) && <figcaption>{lead.story}{lead.credit && <span className="muted"> Crédito: {lead.credit}</span>}</figcaption>}</> : null}
      more={files ? <MuseumGallery files={files} items={rest} setError={setError} /> : null} />
  </article>
}
