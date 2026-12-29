import { useCallback, useEffect, useMemo, useState } from 'react'
import type { MuseumEntry, MuseumEntryInput, MuseumKind, PmgmApiClient } from './api/pmgmApi'
import './museum.css'

export const MUSEUM_CATEGORIES: Record<string, string> = {
  founder: 'Fundadores y fundadoras', grand_master: 'Grandes Maestros y Grandes Maestras', pioneer: 'Pioneros y pioneras', benefactor: 'Benefactores', other: 'Otros personajes',
}
export const MUSEUM_AUDIENCES: Array<{ degree: number; label: string }> = [
  { degree: 1, label: 'Todos los Hermanos' }, { degree: 2, label: 'Desde Compañero' }, { degree: 3, label: 'Solo Maestros' },
]
const KIND_LABEL: Record<string, string> = { news: 'Noticia', person: 'Personaje histórico', milestone: 'Hito de la historia' }
type Tab = 'news' | 'person' | 'milestone' | 'manage'

export const audienceName = (degree: number): string => MUSEUM_AUDIENCES.find(x => x.degree === degree)?.label ?? 'Todos los Hermanos'
export const lifeSpan = (e: Pick<MuseumEntry, 'birthYear' | 'deathYear'>): string =>
  e.birthYear && e.deathYear ? `${e.birthYear} – ${e.deathYear}` : e.birthYear ? `Desde ${e.birthYear}` : e.deathYear ? `Hasta ${e.deathYear}` : ''
export const formatDate = (iso: string | null): string => iso ? new Date(iso).toLocaleDateString('es-CL', { day: 'numeric', month: 'long', year: 'numeric' }) : ''

/** Museo de la Orden: solo lectura para los Hermanos (el servidor entrega lo publicado para su grado); administra «Administración de Museo». */
export default function MuseumPage({ api, canManage }: { api: PmgmApiClient; canManage: boolean }) {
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
  const tabs: Array<[Tab, string]> = [['news', 'Novedades'], ['person', 'Personajes históricos'], ['milestone', 'Línea de tiempo'], ...(canManage ? [['manage', 'Administrar'] as [Tab, string]] : [])]
  const byKind = (kind: MuseumKind) => items.filter(x => x.kind === kind)

  return <div className="museum-page">
    <section className="page-heading"><div><p className="eyebrow">Gran Logia Mixta de Chile</p><h1>Museo de la Orden</h1><p>La historia, los personajes y las noticias del Museo, publicados para usted según su grado.</p></div></section>
    <div className="museum-tabs" role="tablist" aria-label="Secciones del Museo">
      {tabs.map(([key, label]) => <button key={key} type="button" role="tab" aria-selected={tab === key} className={tab === key ? 'active' : ''} onClick={() => { setTab(key); setOpen(null) }}>{label}</button>)}
    </div>
    {error && <div className="error-banner" role="alert"><strong>Museo</strong><span>{error}</span></div>}
    {tab === 'manage' && canManage
      ? <MuseumAdmin api={api} onChanged={load} />
      : open ? <MuseumReader entry={open} onBack={() => setOpen(null)} />
        : loading ? <p className="muted" role="status">Cargando el Museo…</p>
          : tab === 'news' ? <NewsList items={byKind('news')} onOpen={show} />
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

function MuseumReader({ entry, onBack }: { entry: MuseumEntry; onBack: () => void }) {
  return <article className="panel museum-reader">
    <button type="button" className="secondary-action" onClick={onBack}>Volver</button>
    <p className="eyebrow">{KIND_LABEL[entry.kind] ?? 'Museo'}{entry.eventYear ? ` · ${entry.eventYear}` : ''}{lifeSpan(entry) ? ` · ${lifeSpan(entry)}` : ''}</p>
    <h2>{entry.title}</h2>
    {entry.summary && <p className="museum-lead">{entry.summary}</p>}
    {entry.body?.split(/\n{2,}/).map((p, i) => <p key={i}>{p}</p>)}
    {entry.sources && <><h3>Fuentes</h3><p className="muted">{entry.sources}</p></>}
  </article>
}

const emptyDraft: MuseumEntryInput = { kind: 'news', title: '', summary: '', body: '', sources: '', category: 'other', birthYear: null, deathYear: null, eventYear: null, minimumDegree: 1 }
const numberOrNull = (v: string): number | null => v.trim() === '' ? null : Number(v)

/** Panel de «Administración de Museo»: crea, edita, publica (con aviso por grado opcional), despublica y elimina borradores. */
function MuseumAdmin({ api, onChanged }: { api: PmgmApiClient; onChanged: () => Promise<void> }) {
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
          <option value="news">Noticia</option><option value="person">Personaje histórico</option><option value="milestone">Hito de la línea de tiempo</option></select></label>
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
          {e.status !== 'published' && <button type="button" className="secondary-action" onClick={() => void run(() => api.deleteMuseumEntry(e.id), 'Contenido eliminado.')}>Eliminar</button>}
        </div>
      </li>)}</ul>}
    </section>
  </div>
}
