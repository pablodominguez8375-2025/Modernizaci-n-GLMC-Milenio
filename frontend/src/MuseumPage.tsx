import { useCallback, useEffect, useMemo, useState } from 'react'
import type { MuseumEntry, MuseumEntryInput, MuseumKind, PmgmApiClient } from './api/pmgmApi'
import type { DocumentApiClient } from './api/documentApi'
import type { MuseumFile, MuseumFilesClient } from './api/museumFiles'
import './museum.css'

export const MUSEUM_CATEGORIES: Record<string, string> = {
  founder: 'Fundadores y fundadoras', grand_master: 'Grandes Maestros y Grandes Maestras', pioneer: 'Pioneros y pioneras', benefactor: 'Benefactores', other: 'Otros personajes',
}
export const MUSEUM_AUDIENCES: Array<{ degree: number; label: string }> = [
  { degree: 1, label: 'Todos los Hermanos' }, { degree: 2, label: 'Desde Compañero' }, { degree: 3, label: 'Solo Maestros' },
]
const KIND_LABEL: Record<string, string> = { news: 'Noticia', person: 'Personaje histórico', milestone: 'Hito de la historia', album: 'Galería' }
type Tab = 'news' | 'person' | 'milestone' | 'album' | 'manage'

export const audienceName = (degree: number): string => MUSEUM_AUDIENCES.find(x => x.degree === degree)?.label ?? 'Todos los Hermanos'
export const lifeSpan = (e: Pick<MuseumEntry, 'birthYear' | 'deathYear'>): string =>
  e.birthYear && e.deathYear ? `${e.birthYear} – ${e.deathYear}` : e.birthYear ? `Desde ${e.birthYear}` : e.deathYear ? `Hasta ${e.deathYear}` : ''
export const formatDate = (iso: string | null): string => iso ? new Date(iso).toLocaleDateString('es-CL', { day: 'numeric', month: 'long', year: 'numeric' }) : ''

/** Museo de la Orden: solo lectura para los Hermanos (el servidor entrega lo publicado para su grado); administra «Administración de Museo». */
function useFilesClient(documentApi: DocumentApiClient): MuseumFilesClient | null {
  const [client, setClient] = useState<MuseumFilesClient | null>(null)
  useEffect(() => { let live = true; void documentApi.museumFiles().then(c => { if (live) setClient(c) }); return () => { live = false } }, [documentApi])
  return client
}

/** Imagen autenticada: se descarga con la sesión y se muestra desde un objeto local; nunca es una URL pública. */
function MuseumImage({ files, file }: { files: MuseumFilesClient; file: MuseumFile }) {
  const [url, setUrl] = useState('')
  useEffect(() => {
    let live = true; let created = ''
    void files.download(file.id).then(blob => { if (live) { created = URL.createObjectURL(blob); setUrl(created) } }).catch(() => undefined)
    return () => { live = false; if (created) URL.revokeObjectURL(created) }
  }, [files, file.id])
  return url ? <img src={url} alt={file.title} loading="lazy" /> : <span className="muted" role="status">Cargando imagen…</span>
}

async function openDocument(files: MuseumFilesClient, file: MuseumFile) {
  const blob = await files.download(file.id)
  const url = URL.createObjectURL(new Blob([blob], { type: 'application/pdf' }))
  window.open(url, '_blank', 'noopener')
  setTimeout(() => URL.revokeObjectURL(url), 60_000)
}

function MuseumGallery({ files, entryId }: { files: MuseumFilesClient; entryId: string }) {
  const [items, setItems] = useState<MuseumFile[]>([])
  const [error, setError] = useState('')
  useEffect(() => { void files.list(entryId).then(setItems).catch(e => setError(e instanceof Error ? e.message : 'No fue posible cargar los archivos.')) }, [files, entryId])
  if (error) return <p className="error-banner" role="alert">{error}</p>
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
  const tabs: Array<[Tab, string]> = [['news', 'Novedades'], ['person', 'Personajes históricos'], ['milestone', 'Línea de tiempo'], ['album', 'Galerías'], ...(canManage ? [['manage', 'Administrar'] as [Tab, string]] : [])]
  const byKind = (kind: MuseumKind) => items.filter(x => x.kind === kind)

  return <div className="museum-page">
    <section className="page-heading"><div><p className="eyebrow">Gran Logia Mixta de Chile</p><h1>Museo de la Orden</h1><p>La historia, los personajes y las noticias del Museo, publicados para usted según su grado.</p></div></section>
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
            : tab === 'person' ? <PeopleGallery items={byKind('person')} onOpen={show} />
              : <Timeline items={byKind('milestone')} onOpen={show} />}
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
  if (items.length === 0) return <Empty text="Aún no hay personajes históricos publicados para su grado." />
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

function MuseumReader({ entry, files, onBack }: { entry: MuseumEntry; files: MuseumFilesClient | null; onBack: () => void }) {
  return <article className="panel museum-reader">
    <button type="button" className="secondary-action" onClick={onBack}>Volver</button>
    <p className="eyebrow">{KIND_LABEL[entry.kind] ?? 'Museo'}{entry.eventYear ? ` · ${entry.eventYear}` : ''}{lifeSpan(entry) ? ` · ${lifeSpan(entry)}` : ''}</p>
    <h2>{entry.title}</h2>
    {entry.summary && <p className="museum-lead">{entry.summary}</p>}
    {entry.body?.split(/\n{2,}/).map((p, i) => <p key={i}>{p}</p>)}
    {files && <MuseumGallery files={files} entryId={entry.id} />}
    {entry.sources && <><h3>Fuentes</h3><p className="muted">{entry.sources}</p></>}
  </article>
}

const emptyDraft: MuseumEntryInput = { kind: 'news', title: '', summary: '', body: '', sources: '', category: 'other', birthYear: null, deathYear: null, eventYear: null, minimumDegree: 1 }
const numberOrNull = (v: string): number | null => v.trim() === '' ? null : Number(v)

/** Panel de «Administración de Museo»: crea, edita, publica (con aviso por grado opcional), despublica y elimina borradores. */
function MuseumAdmin({ api, files, onChanged }: { api: PmgmApiClient; files: MuseumFilesClient | null; onChanged: () => Promise<void> }) {
  const [filesFor, setFilesFor] = useState<string | null>(null)
  const [rows, setRows] = useState<MuseumEntry[]>([])
  const [draft, setDraft] = useState<MuseumEntryInput>(emptyDraft)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [notify, setNotify] = useState(true)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  const reload = useCallback(() => api.getMuseumManagement().then(setRows).catch(e => setError(e instanceof Error ? e.message : 'No fue posible cargar la administración.')), [api])
  useEffect(() => { void reload() }, [reload])

  const run = async (action: () => Promise<unknown>, done: string) => {
    setError(''); setMessage('')
    try { await action(); setMessage(done); await reload(); await onChanged() } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible completar la operación.') }
  }
  const set = (patch: Partial<MuseumEntryInput>) => setDraft(d => ({ ...d, ...patch }))
  const reset = () => { setDraft(emptyDraft); setEditingId(null) }
  const edit = (e: MuseumEntry) => { setEditingId(e.id); setDraft({ kind: e.kind, title: e.title, summary: e.summary ?? '', body: e.body ?? '', sources: e.sources ?? '', category: e.category, birthYear: e.birthYear, deathYear: e.deathYear, eventYear: e.eventYear, minimumDegree: e.minimumDegree }) }
  const save = () => run(async () => { if (editingId) await api.updateMuseumEntry(editingId, draft); else await api.createMuseumEntry(draft); reset() }, editingId ? 'Contenido actualizado.' : 'Contenido guardado como borrador.')

  return <div className="museum-admin">
    <section className="panel">
      <h2>{editingId ? 'Editar contenido' : 'Nuevo contenido'}</h2>
      <div className="museum-form">
        <label><span>Tipo</span><select value={draft.kind} disabled={!!editingId} onChange={e => set({ kind: e.target.value, category: e.target.value === 'person' ? 'other' : null, birthYear: null, deathYear: null, eventYear: null })}>
          <option value="news">Noticia</option><option value="person">Personaje histórico</option><option value="milestone">Hito de la línea de tiempo</option><option value="album">Galería de fotografías y documentos</option></select></label>
        <label><span>Título</span><input value={draft.title ?? ''} maxLength={200} onChange={e => set({ title: e.target.value })} /></label>
        <label><span>Resumen (hasta 500 caracteres)</span><textarea rows={2} maxLength={500} value={draft.summary ?? ''} onChange={e => set({ summary: e.target.value })} /></label>
        <label><span>Historia o texto completo</span><textarea rows={8} maxLength={20000} value={draft.body ?? ''} onChange={e => set({ body: e.target.value })} /></label>
        {draft.kind === 'person' && <>
          <label><span>Categoría</span><select value={draft.category ?? 'other'} onChange={e => set({ category: e.target.value })}>{Object.entries(MUSEUM_CATEGORIES).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
          <label><span>Año de nacimiento</span><input type="number" inputMode="numeric" value={draft.birthYear ?? ''} onChange={e => set({ birthYear: numberOrNull(e.target.value) })} /></label>
          <label><span>Año de fallecimiento (vacío si no aplica)</span><input type="number" inputMode="numeric" value={draft.deathYear ?? ''} onChange={e => set({ deathYear: numberOrNull(e.target.value) })} /></label>
        </>}
        {draft.kind === 'milestone' && <label><span>Año del hito</span><input type="number" inputMode="numeric" value={draft.eventYear ?? ''} onChange={e => set({ eventYear: numberOrNull(e.target.value) })} /></label>}
        <label><span>Fuentes</span><textarea rows={2} maxLength={2000} value={draft.sources ?? ''} onChange={e => set({ sources: e.target.value })} /></label>
        <fieldset className="museum-audience"><legend>¿Quiénes pueden verlo?</legend>
          {MUSEUM_AUDIENCES.map(a => <label key={a.degree}><input type="radio" name="museum-audience" checked={(draft.minimumDegree ?? 1) === a.degree} onChange={() => set({ minimumDegree: a.degree })} /> {a.label}</label>)}
        </fieldset>
        <p className="muted">Antes de publicar personas vivas o fotografías, confirme su autorización (Ley 21.719 y derechos de imagen) y cite siempre la fuente.</p>
      </div>
      <div className="button-row"><button type="button" className="primary-action" onClick={() => void save()}>{editingId ? 'Guardar cambios' : 'Guardar borrador'}</button>{editingId && <button type="button" className="secondary-action" onClick={reset}>Cancelar</button>}</div>
    </section>
    {(message || error) && <div className={error ? 'error-banner' : 'success-banner'} role={error ? 'alert' : 'status'}>{error || message}</div>}
    <section className="panel">
      <h2>Contenidos del Museo</h2>
      <label className="museum-notify"><input type="checkbox" checked={notify} onChange={e => setNotify(e.target.checked)} /> Avisar por la bandeja a los Hermanos que pueden verlo al publicar</label>
      {rows.length === 0 ? <p className="muted">Aún no hay contenidos.</p> : <ul className="museum-rows">{rows.map(e => <li key={e.id}>
        <div><strong>{e.title}</strong><span className="muted"> · {KIND_LABEL[e.kind] ?? e.kind} · {audienceName(e.minimumDegree)}</span>
          <span className={`museum-status ${e.status}`}>{e.status === 'published' ? 'Publicado' : e.status === 'unpublished' ? 'Despublicado' : 'Borrador'}</span></div>
        <div className="button-row">
          <button type="button" className="secondary-action" onClick={() => edit(e)}>Editar</button>
          {e.status !== 'published' && <button type="button" className="primary-action" onClick={() => void run(() => api.publishMuseumEntry(e.id, notify), 'Contenido publicado.')}>Publicar</button>}
          {e.status === 'published' && <button type="button" className="secondary-action" onClick={() => void run(() => api.unpublishMuseumEntry(e.id), 'Contenido despublicado.')}>Despublicar</button>}
          <button type="button" className="secondary-action" aria-expanded={filesFor === e.id} onClick={() => setFilesFor(filesFor === e.id ? null : e.id)}>Fotos y documentos</button>
          {e.status !== 'published' && <button type="button" className="secondary-action" onClick={() => void run(() => api.deleteMuseumEntry(e.id), 'Contenido eliminado.')}>Eliminar</button>}
        </div>
        {filesFor === e.id && files && <MuseumFilesAdmin files={files} entryId={e.id} />}
      </li>)}</ul>}
    </section>
  </div>
}

/** Sube, edita y elimina las fotografías y los PDF de un contenido; la historia de cada pieza la escribe quien administra. */
function MuseumFilesAdmin({ files, entryId }: { files: MuseumFilesClient; entryId: string }) {
  const [items, setItems] = useState<MuseumFile[]>([])
  const [title, setTitle] = useState(''); const [story, setStory] = useState(''); const [credit, setCredit] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const reload = useCallback(() => files.list(entryId).then(setItems).catch(e => setError(e instanceof Error ? e.message : 'No fue posible cargar los archivos.')), [files, entryId])
  useEffect(() => { void reload() }, [reload])
  const run = async (action: () => Promise<unknown>) => { setError(''); setBusy(true); try { await action(); await reload() } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible completar la operación.') } finally { setBusy(false) } }
  const upload = () => file ? run(async () => { await files.upload(entryId, file, { title, story, credit }); setTitle(''); setStory(''); setCredit(''); setFile(null) }) : setError('Elija una imagen PNG o JPG, o un PDF.')
  return <div className="museum-files-admin">
    <ul>{items.map(f => <li key={f.id}><span>{f.kind === 'image' ? 'Foto' : 'PDF'} · {f.title}</span>
      <button type="button" className="secondary-action" disabled={busy} onClick={() => { const next = window.prompt('Historia o comentario de esta pieza', f.story ?? ''); if (next !== null) void run(() => files.update(f, { title: f.title, story: next, credit: f.credit ?? '' })) }}>Historia</button>
      <button type="button" className="secondary-action" disabled={busy} onClick={() => void run(() => files.remove(f))}>Quitar</button></li>)}</ul>
    <div className="museum-form">
      <label><span>Archivo (PNG, JPG hasta 5 MB o PDF hasta 25 MB)</span><input type="file" accept="image/png,image/jpeg,application/pdf" onChange={e => setFile(e.target.files?.[0] ?? null)} /></label>
      <label><span>Título</span><input value={title} maxLength={200} onChange={e => setTitle(e.target.value)} /></label>
      <label><span>Historia o comentario</span><textarea rows={3} maxLength={4000} value={story} onChange={e => setStory(e.target.value)} /></label>
      <label><span>Crédito o fuente</span><input value={credit} maxLength={300} onChange={e => setCredit(e.target.value)} /></label>
    </div>
    {error && <p className="error-banner" role="alert">{error}</p>}
    <button type="button" className="primary-action" disabled={busy} onClick={() => void upload()}>Subir archivo</button>
  </div>
}
