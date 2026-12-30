import ModuleHeading from './ModuleHeading'
import { useCallback, useEffect, useMemo, useState } from 'react'
import type { MuseumEntry, MuseumKind, PmgmApiClient } from './api/pmgmApi'
import type { DocumentApiClient } from './api/documentApi'
import type { MuseumFile, MuseumFilesClient } from './api/museumFiles'
import './museum.css'
import MuseumAdmin from './MuseumAdmin'
import { MUSEUM_CATEGORIES, lifeSpan, formatDate, MuseumImage, openDocument, MuseumArticle } from './museumShared'
export { MUSEUM_CATEGORIES, MUSEUM_AUDIENCES, audienceName, lifeSpan, formatDate } from './museumShared'
type Tab = 'news' | 'lodge' | 'museumHistory' | 'album' | 'manage'
type LodgePart = 'timeline' | 'people'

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
  const [part, setPart] = useState<LodgePart>('timeline')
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
  const tabs: Array<[Tab, string]> = [['news', 'Novedades'], ['lodge', 'Historia de la Logia'], ['museumHistory', 'Historia del Museo'], ['album', 'Galerías'], ...(canManage ? [['manage', 'Administrar'] as [Tab, string]] : [])]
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
              : <LodgeHistory part={part} onPart={setPart} timeline={byKind('milestone')} people={byKind('person')} onOpen={show} />}
  </div>
}

function Empty({ text }: { text: string }) { return <section className="panel museum-empty"><p>{text}</p></section> }

function NewsList({ items, onOpen }: { items: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  if (items.length === 0) return <Empty text="Aún no hay novedades publicadas para su grado." />
  return <ul className="museum-list">{items.map(e => <li key={e.id} className="panel">
    <p className="eyebrow">{formatDate(e.publishedAtUtc)}</p><h2>{e.title}</h2>{e.summary && <p>{e.summary}</p>}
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

function PeopleGallery({ items, onOpen }: { items: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  const groups = useMemo(() => Object.keys(MUSEUM_CATEGORIES).map(code => [code, items.filter(x => x.category === code)] as const).filter(([, list]) => list.length > 0), [items])
  if (items.length === 0) return <Empty text="Aún no hay personas destacadas publicadas para su grado." />
  return <>{groups.map(([code, list]) => <section key={code} aria-label={MUSEUM_CATEGORIES[code]}>
    <h2 className="museum-group">{MUSEUM_CATEGORIES[code]}</h2>
    <ul className="museum-cards">{list.map(e => <li key={e.id} className="panel">
      <h3>{e.title}</h3>{lifeSpan(e) && <p className="eyebrow">{lifeSpan(e)}</p>}{e.summary && <p>{e.summary}</p>}
      <button type="button" className="secondary-action" onClick={() => onOpen(e)}>Ver biografía</button>
    </li>)}</ul>
  </section>)}</>
}

function Timeline({ items, onOpen }: { items: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  if (items.length === 0) return <Empty text="Aún no hay hitos publicados para su grado." />
  const sorted = [...items].sort((a, b) => (a.eventYear ?? 0) - (b.eventYear ?? 0))
  return <ol className="museum-timeline">{sorted.map(e => <li key={e.id}>
    <span className="museum-year">{e.eventYear}</span>
    <div className="panel"><h3>{e.title}</h3>{e.summary && <p>{e.summary}</p>}<button type="button" className="secondary-action" onClick={() => onOpen(e)}>Ver detalle</button></div>
  </li>)}</ol>
}

/** Historia de la Logia: la línea de tiempo y las personas destacadas, en una misma sección. */
function LodgeHistory({ part, onPart, timeline, people, onOpen }: { part: LodgePart; onPart: (p: LodgePart) => void; timeline: MuseumEntry[]; people: MuseumEntry[]; onOpen: (e: MuseumEntry) => void }) {
  const parts: Array<[LodgePart, string]> = [['timeline', 'Línea de tiempo'], ['people', 'Personas destacadas']]
  return <section aria-label="Historia de la Logia">
    <div className="museum-subtabs" role="tablist" aria-label="Partes de la Historia de la Logia">
      {parts.map(([key, label]) => <button key={key} type="button" role="tab" aria-selected={part === key} className={part === key ? 'active' : ''} onClick={() => onPart(key)}>{label}</button>)}
    </div>
    {part === 'timeline' ? <Timeline items={timeline} onOpen={onOpen} /> : <PeopleGallery items={people} onOpen={onOpen} />}
  </section>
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

function MuseumReader({ entry, files, onBack }: { entry: MuseumEntry; files: MuseumFilesClient | null; onBack?: () => void }) {
  const [items, setItems] = useState<MuseumFile[]>([])
  const [error, setError] = useState('')
  useEffect(() => { if (files) void files.list(entry.id).then(setItems).catch(e => setError(e instanceof Error ? e.message : 'No fue posible cargar los archivos.')) }, [files, entry.id])
  const lead = files ? items.find(f => f.kind === 'image') : undefined
  const rest = lead ? items.filter(f => f.id !== lead.id) : items
  return <article className="panel museum-reader">
    {onBack && <button type="button" className="secondary-action" onClick={onBack}>Volver</button>}
    {error && <p className="error-banner" role="alert">{error}</p>}
    <MuseumArticle entry={entry} lead={files && lead ? <><MuseumImage files={files} file={lead} />{(lead.story || lead.credit) && <figcaption>{lead.story}{lead.credit && <span className="muted"> Crédito: {lead.credit}</span>}</figcaption>}</> : null}
      more={files ? <MuseumGallery files={files} items={rest} setError={setError} /> : null} />
  </article>
}
