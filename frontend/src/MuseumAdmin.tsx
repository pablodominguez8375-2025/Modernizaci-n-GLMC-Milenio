import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import type { MuseumEntry, MuseumEntryInput, MuseumManagementPage } from './api/pmgmApi'
import type { NewsRights, PublicationApi } from './api/orderNews'
import { NewsMeeting, meetingDraftOf, meetingInput, meetingProblem, noMeeting, type MeetingDraft } from './newsMeeting'
import { validateMuseumUpload, type MuseumFile, type MuseumFilesClient } from './api/museumFiles'
import { IMAGE_PLACEMENTS, KIND_LABEL, MUSEUM_AUDIENCES, MUSEUM_CATEGORIES, MuseumArticle, audienceName, placementOf, type ImagePlacement } from './museumShared'

const emptyDraft: MuseumEntryInput = { kind: 'news', title: '', summary: '', body: '', sources: '', category: null, birthYear: null, deathYear: null, eventYear: null, eventYearEnd: null, eventNote: null, minimumDegree: 1, imagePlacement: 'top' }
const numberOrNull = (v: string): number | null => v.trim() === '' ? null : Number(v)
const STATUS_LABEL: Record<string, string> = { published: 'Publicado', unpublished: 'Despublicado', draft: 'Borrador' }
const PAGE_SIZE = 10

/** Foto o documento de un contenido en edición: ya guardado (existing) o recién elegido y aún sin subir (file). */
interface Attachment { key: string; existing?: MuseumFile; file?: File; kind: 'image' | 'document'; title: string; story: string; credit: string; preview: string }

const FULL: NewsRights = { manage: true, actions: ['view', 'create', 'write', 'edit', 'delete'] }
const can = (rights: NewsRights, action: string) => rights.manage || rights.actions.includes(action)

type Section = 'new' | 'edit'
const errorText = (e: unknown, fallback: string) => e instanceof Error ? e.message : fallback

/** «Administración de Museo» y, con `orderNews`, administración de las Novedades de Comunicaciones (un solo tipo de contenido): dos tarjetas de menú, «Nuevo contenido» y «Editar contenido» (con filtros, búsqueda y páginas). */
export default function MuseumAdmin({ api, files, onChanged, orderNews = false, rights = FULL }: { rights?: NewsRights; api: PublicationApi; files: MuseumFilesClient | null; onChanged: () => Promise<void>; orderNews?: boolean }) {
  const [section, setSection] = useState<Section>(can(rights, 'create') ? 'new' : 'edit')
  const [editing, setEditing] = useState<MuseumEntry | null>(null)
  const [notice, setNotice] = useState('')
  const go = (next: Section) => { setSection(next); setEditing(null); setNotice('') }
  return <div className="museum-admin">
    <nav className="museum-admin-cards" aria-label={orderNews ? 'Administración de novedades' : 'Administración del Museo'}>
      {can(rights, 'create') && <button type="button" className={`museum-admin-card ${section === 'new' ? 'active' : ''}`} aria-pressed={section === 'new'} onClick={() => go('new')}>
        <strong>{orderNews ? 'Nueva novedad' : 'Nuevo contenido'}</strong><span>{orderNews ? 'Escribir una noticia con sus fotos y ver cómo quedará antes de publicarla.' : 'Escribir una noticia, una persona destacada, un hito histórico de la Gran Logia Mixta, una galería o la Historia del Museo, con sus fotos y documentos.'}</span></button>}
      <button type="button" className={`museum-admin-card ${section === 'edit' ? 'active' : ''}`} aria-pressed={section === 'edit'} onClick={() => go('edit')}>
        <strong>{orderNews ? 'Editar novedades' : 'Editar contenido'}</strong><span>Buscar, filtrar, corregir, publicar o despublicar lo que ya existe.</span></button>
    </nav>
    {notice && <div className="success-banner" role="status">{notice}</div>}
    {section === 'new' && <EntryEditor rights={rights} orderNews={orderNews} key="new" api={api} files={files} entry={null} onDone={async text => { setNotice(text); await onChanged() }} />}
    {section === 'edit' && (editing
      ? <EntryEditor rights={rights} orderNews={orderNews} key={editing.id} api={api} files={files} entry={editing} onCancel={() => setEditing(null)} onDone={async text => { setNotice(text); setEditing(null); await onChanged() }} />
      : <EntryBrowser rights={rights} orderNews={orderNews} api={api} onEdit={e => { setNotice(''); setEditing(e) }} onChanged={onChanged} />)}
  </div>
}

/** Listado de contenidos existentes con búsqueda, filtros por tipo, estado y público, y páginas de a 10. */
function EntryBrowser({ api, onEdit, onChanged, orderNews, rights }: { rights: NewsRights; orderNews: boolean; api: PublicationApi; onEdit: (e: MuseumEntry) => void; onChanged: () => Promise<void> }) {
  const [text, setText] = useState('')
  const [q, setQ] = useState('')
  const [kind, setKind] = useState('')
  const [status, setStatus] = useState('')
  const [degree, setDegree] = useState('')
  const [page, setPage] = useState(1)
  const [data, setData] = useState<MuseumManagementPage | null>(null)
  const [notify, setNotify] = useState(true)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)

  useEffect(() => { const t = setTimeout(() => { setQ(text); setPage(1) }, 300); return () => clearTimeout(t) }, [text])
  const reload = useCallback(async () => {
    setLoading(true)
    try { setData(await api.getMuseumManagement({ kind: kind || undefined, status: status || undefined, degree: degree ? Number(degree) : undefined, q, page, pageSize: PAGE_SIZE })); setError('') }
    catch (e) { setError(errorText(e, 'No fue posible cargar los contenidos.')) } finally { setLoading(false) }
  }, [api, kind, status, degree, q, page])
  useEffect(() => { void reload() }, [reload])

  const run = async (action: () => Promise<unknown>, done: string) => {
    setError(''); setMessage('')
    try { await action(); setMessage(done); await reload(); await onChanged() } catch (e) { setError(errorText(e, 'No fue posible completar la operación.')) }
  }
  const filtered = Boolean(q || kind || status || degree)
  const clear = () => { setText(''); setQ(''); setKind(''); setStatus(''); setDegree(''); setPage(1) }
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1
  const change = (set: (v: string) => void) => (e: { target: { value: string } }) => { set(e.target.value); setPage(1) }

  return <section className="panel" aria-label={orderNews ? 'Editar novedades' : 'Editar contenido'}>
    <h2>{orderNews ? 'Editar novedades' : 'Editar contenido'}</h2>
    <div className="museum-filters" role="search">
      <label className="museum-search"><span>Buscar por título o resumen</span><input type="search" value={text} onChange={e => setText(e.target.value)} placeholder="Escriba parte del título…" /></label>
      {!orderNews && <label><span>Tipo</span><select value={kind} onChange={change(setKind)}><option value="">Todos los tipos</option>{Object.entries(KIND_LABEL).filter(([k]) => k !== 'order_news').map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>}
      <label><span>Estado</span><select value={status} onChange={change(setStatus)}><option value="">Todos los estados</option>{Object.entries(STATUS_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
      <label><span>Quiénes lo ven</span><select value={degree} onChange={change(setDegree)}><option value="">Todos los públicos</option>{MUSEUM_AUDIENCES.map(a => <option key={a.degree} value={a.degree}>{a.label}</option>)}</select></label>
      {filtered && <button type="button" className="secondary-action" onClick={clear}>Limpiar filtros</button>}
    </div>
    {rights.manage && <label className="museum-notify"><input type="checkbox" checked={notify} onChange={e => setNotify(e.target.checked)} /> Avisar por la bandeja a los Hermanos que pueden verlo al publicar</label>}
    {(message || error) && <div className={error ? 'error-banner' : 'success-banner'} role={error ? 'alert' : 'status'}>{error || message}</div>}
    <p className="muted" role="status">{loading ? 'Buscando…' : data ? `${data.total} ${data.total === 1 ? 'contenido' : 'contenidos'}${filtered ? ' con estos filtros' : ''} · Página ${data.page} de ${pages}` : ''}</p>
    {data && data.items.length === 0 && !loading
      ? <p className="muted">{filtered ? 'Ningún contenido coincide con la búsqueda y los filtros.' : 'Aún no hay contenidos.'}</p>
      : <ul className="museum-rows">{data?.items.map(e => <li key={e.id}>
        <div><strong>{e.title}</strong><span className="muted"> · {orderNews ? '' : `${KIND_LABEL[e.kind] ?? e.kind} · `}{audienceName(e.minimumDegree)}</span>
          <span className={`museum-status ${e.status}`}>{STATUS_LABEL[e.status] ?? e.status}</span></div>
        <div className="button-row">
          {can(rights, 'edit') && (rights.manage || e.status !== 'published') && <button type="button" className="secondary-action" onClick={() => onEdit(e)}>Editar</button>}
          {rights.manage && e.status !== 'published' && <button type="button" className="primary-action" onClick={() => void run(() => api.publishMuseumEntry(e.id, notify), 'Contenido publicado.')}>Publicar</button>}
          {rights.manage && e.status === 'published' && <button type="button" className="secondary-action" onClick={() => void run(() => api.unpublishMuseumEntry(e.id), 'Contenido despublicado.')}>Despublicar</button>}
          {can(rights, 'delete') && e.status !== 'published' && <button type="button" className="secondary-action" onClick={() => void run(() => api.deleteMuseumEntry(e.id), 'Contenido eliminado.')}>Eliminar</button>}
        </div>
      </li>)}</ul>}
    {pages > 1 && <div className="museum-pager button-row">
      <button type="button" className="secondary-action" disabled={page <= 1 || loading} onClick={() => setPage(page - 1)}>Anterior</button>
      <button type="button" className="secondary-action" disabled={page >= pages || loading} onClick={() => setPage(page + 1)}>Siguiente</button>
    </div>}
  </section>
}

/** Formulario de un contenido (nuevo o existente) con fotos y documentos, ubicación de la foto y vista previa. Nada se envía hasta guardar. */
function EntryEditor({ api, files, entry, onDone, onCancel, orderNews, rights }: { rights: NewsRights; orderNews: boolean; api: PublicationApi; files: MuseumFilesClient | null; entry: MuseumEntry | null; onDone: (message: string) => Promise<void>; onCancel?: () => void }) {
  const [draft, setDraft] = useState<MuseumEntryInput>(() => entry
    ? { kind: entry.kind, title: entry.title, summary: entry.summary ?? '', body: entry.body ?? '', sources: entry.sources ?? '', category: entry.category, birthYear: entry.birthYear, deathYear: entry.deathYear, eventYear: entry.eventYear, eventYearEnd: entry.eventYearEnd ?? null, eventNote: entry.eventNote ?? null, minimumDegree: entry.minimumDegree, imagePlacement: placementOf(entry.imagePlacement) }
    : orderNews ? { ...emptyDraft, kind: 'order_news' } : emptyDraft)
  const [meeting, setMeeting] = useState<MeetingDraft>(() => entry ? meetingDraftOf(entry) : noMeeting)
  const [notify, setNotify] = useState(true)
  const [entryId, setEntryId] = useState<string | null>(entry?.id ?? null)
  const [items, setItems] = useState<Attachment[]>([])
  const [removed, setRemoved] = useState<MuseumFile[]>([])
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const urls = useRef<string[]>([])
  const set = (patch: Partial<MuseumEntryInput>) => setDraft(d => ({ ...d, ...patch }))
  const patchItem = (key: string, patch: Partial<Attachment>) => setItems(list => list.map(x => x.key === key ? { ...x, ...patch } : x))

  useEffect(() => () => { urls.current.forEach(u => URL.revokeObjectURL(u)) }, [])
  useEffect(() => {
    if (!entry || !files) return undefined
    let live = true
    void (async () => {
      try {
        const list = await files.list(entry.id)
        const loaded = await Promise.all(list.map(async f => {
          let preview = ''
          if (f.kind === 'image') { try { preview = URL.createObjectURL(await files.download(f.id)); urls.current.push(preview) } catch { preview = '' } }
          return { key: f.id, existing: f, kind: f.kind === 'image' ? 'image' : 'document', title: f.title, story: f.story ?? '', credit: f.credit ?? '', preview } as Attachment
        }))
        if (live) setItems(loaded)
      } catch (e) { if (live) setError(errorText(e, 'No fue posible cargar los archivos.')) }
    })()
    return () => { live = false }
  }, [entry, files])

  const [picked, setPicked] = useState<File | null>(null)
  const [pTitle, setPTitle] = useState(''); const [pStory, setPStory] = useState(''); const [pCredit, setPCredit] = useState('')
  const addPicked = () => {
    if (!picked) { setError('Elija una imagen PNG o JPG, o un PDF.'); return }
    const problem = validateMuseumUpload(picked, { title: pTitle, story: pStory, credit: pCredit })
    if (problem) { setError(problem); return }
    if (items.length >= 40) { setError('Un contenido admite hasta 40 archivos.'); return }
    const image = picked.type !== 'application/pdf'
    const preview = image ? URL.createObjectURL(picked) : ''
    if (preview) urls.current.push(preview)
    setItems(list => [...list, { key: `nuevo-${Date.now()}-${list.length}`, file: picked, kind: image ? 'image' : 'document', title: pTitle.trim(), story: pStory.trim(), credit: pCredit.trim(), preview }])
    setPicked(null); setPTitle(''); setPStory(''); setPCredit(''); setError('')
  }
  const removeItem = (it: Attachment) => { setItems(list => list.filter(x => x.key !== it.key)); if (it.existing) setRemoved(r => [...r, it.existing!]) }

  const lead = items.find(x => x.kind === 'image' && x.preview)
  const others = items.filter(x => x !== lead)

  const save = async (publish = false) => {
    const problem = orderNews ? meetingProblem(meeting) : null
    if (problem) { setError(problem); return }
    const input = orderNews ? { ...draft, ...meetingInput(meeting) } : draft
    if (!files) { setError('Espere un momento: los archivos aún se están preparando.'); return }
    setBusy(true); setError('')
    let id = entryId
    try {
      if (id) await api.updateMuseumEntry(id, input); else { id = (await api.createMuseumEntry(input)).id; setEntryId(id) }
    } catch (e) { setError(errorText(e, 'No fue posible guardar el contenido.')); setBusy(false); return }
    let pending: Attachment | null = null
    try {
      for (const r of removed) await files.remove(r)
      setRemoved([])
      for (const it of items) {
        pending = it
        if (it.file) { const saved = await files.upload(id, it.file, { title: it.title, story: it.story, credit: it.credit }); setItems(list => list.map(x => x.key === it.key ? { ...x, key: saved.id, existing: saved, file: undefined } : x)) }
        else if (it.existing && (it.title !== it.existing.title || it.story !== (it.existing.story ?? '') || it.credit !== (it.existing.credit ?? ''))) await files.update(it.existing, { title: it.title, story: it.story, credit: it.credit })
      }
    } catch (e) {
      setError(`El contenido se guardó, pero falló el archivo «${pending?.title ?? ''}»: ${errorText(e, 'no fue posible subirlo')}. Corrija y vuelva a guardar.`); setBusy(false); return
    }
    if (publish) {
      try { await api.publishMuseumEntry(id, notify) } catch (e) { setError(`La novedad se guardó, pero no fue posible publicarla: ${errorText(e, 'intente nuevamente')}.`); setBusy(false); return }
      setBusy(false)
      await onDone(notify ? 'Novedad publicada. Se avisó por la bandeja a los Hermanos que pueden verla.' : 'Novedad publicada.')
      return
    }
    setBusy(false)
    await onDone(entry || entryId ? 'Contenido actualizado.' : `Contenido guardado como borrador. ${rights.manage ? `Puede publicarlo desde «${orderNews ? 'Editar novedades' : 'Editar contenido'}».` : 'Lo publicará Comunicaciones.'}`)
  }

  const placement = placementOf(draft.imagePlacement)
  const canPublish = orderNews && rights.manage && entry?.status !== 'published'
  const heading = orderNews ? entry ? 'Editar novedad' : 'Nueva novedad' : entry ? 'Editar contenido' : 'Nuevo contenido'
  const previewEntry = useMemo(() => ({ kind: draft.kind ?? 'news', title: draft.title ?? '', summary: draft.summary ?? null, body: draft.body ?? null, sources: draft.sources ?? null, eventYear: draft.eventYear ?? null, eventYearEnd: draft.eventYearEnd ?? null, eventNote: draft.eventNote ?? null, birthYear: draft.birthYear ?? null, deathYear: draft.deathYear ?? null, imagePlacement: placement }), [draft, placement])

  return <section className="panel museum-editor" aria-label={heading}>
    <h2>{heading}</h2>
    <div className="museum-editor-grid">
      <div className="museum-form">
        {!orderNews && <label><span>Tipo</span><select value={draft.kind} disabled={!!entryId} onChange={e => set({ kind: e.target.value, category: e.target.value === 'person' ? 'other' : null, birthYear: null, deathYear: null, eventYear: null, eventYearEnd: null, eventNote: null })}>
          <option value="news">Noticia</option><option value="person">Persona destacada</option><option value="milestone">Hitos Históricos Gran Logia Mixta</option><option value="album">Galería de fotografías y documentos</option><option value="museum_history">Historia del Museo (una sola página)</option></select>{draft.kind === 'museum_history' && !entryId && <small>La Historia del Museo es una sola página. Si ya existe, edítela desde «Editar contenido».</small>}</label>}
        <label><span>Título</span><input value={draft.title ?? ''} maxLength={200} onChange={e => set({ title: e.target.value })} /></label>
        <label><span>Resumen (hasta 500 caracteres)</span><textarea rows={2} maxLength={500} value={draft.summary ?? ''} onChange={e => set({ summary: e.target.value })} /></label>
        <label><span>{orderNews ? 'Texto completo' : 'Historia o texto completo'}</span><textarea rows={8} maxLength={20000} value={draft.body ?? ''} onChange={e => set({ body: e.target.value })} /></label>
        {draft.kind === 'person' && <>
          <label><span>Categoría</span><select value={draft.category ?? 'other'} onChange={e => set({ category: e.target.value })}>{Object.entries(MUSEUM_CATEGORIES).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
          <label><span>Año en que comenzó su intervención (ubica a la persona en la Línea de tiempo)</span><input type="number" inputMode="numeric" value={draft.eventYear ?? ''} onChange={e => set({ eventYear: numberOrNull(e.target.value) })} /></label>
          <label><span>Año en que terminó (vacío si fue un solo año o sigue vigente)</span><input type="number" inputMode="numeric" value={draft.eventYearEnd ?? ''} onChange={e => set({ eventYearEnd: numberOrNull(e.target.value) })} /></label>
          <label><span>Intervención (por ejemplo, «Serenísimo Gran Maestro»)</span><input type="text" maxLength={200} value={draft.eventNote ?? ''} onChange={e => set({ eventNote: e.target.value })} /></label>
          <p className="muted">Los años de nacimiento y de fallecimiento se muestran solo como texto de la ficha; no ubican a la persona en la Línea de tiempo.</p>
          <label><span>Año de nacimiento</span><input type="number" inputMode="numeric" value={draft.birthYear ?? ''} onChange={e => set({ birthYear: numberOrNull(e.target.value) })} /></label>
          <label><span>Año de fallecimiento (vacío si no aplica)</span><input type="number" inputMode="numeric" value={draft.deathYear ?? ''} onChange={e => set({ deathYear: numberOrNull(e.target.value) })} /></label>
        </>}
        {draft.kind === 'milestone' && <label><span>Año del hito</span><input type="number" inputMode="numeric" value={draft.eventYear ?? ''} onChange={e => set({ eventYear: numberOrNull(e.target.value) })} /></label>}
        <label><span>Fuentes</span><textarea rows={2} maxLength={2000} value={draft.sources ?? ''} onChange={e => set({ sources: e.target.value })} /></label>
        <fieldset className="museum-audience"><legend>¿Quiénes pueden verlo?</legend>
          {MUSEUM_AUDIENCES.map(a => <label key={a.degree}><input type="radio" name={`museum-audience-${entry?.id ?? 'new'}`} checked={(draft.minimumDegree ?? 1) === a.degree} onChange={() => set({ minimumDegree: a.degree })} /> {a.label}</label>)}
        </fieldset>

        {orderNews && <fieldset className="museum-audience news-meeting-fields"><legend>Evento</legend>
          <label><input type="checkbox" checked={meeting.on} onChange={e => setMeeting({ ...meeting, on: e.target.checked })} /> Es un evento presencial</label>
          {meeting.on && <div className="news-meeting-grid">
            <label><span>Fecha (opcional)</span><input type="date" value={meeting.date} onChange={e => setMeeting({ ...meeting, date: e.target.value })} /></label>
            <label><span>Desde</span><input type="time" value={meeting.start} onChange={e => setMeeting({ ...meeting, start: e.target.value })} /></label>
            <label><span>Hasta</span><input type="time" value={meeting.end} onChange={e => setMeeting({ ...meeting, end: e.target.value })} /></label>
            <label className="wide"><span>Lugar</span><input value={meeting.place} maxLength={200} onChange={e => setMeeting({ ...meeting, place: e.target.value })} /></label>
            <small className="wide">Con fecha, al publicar aparece sola en la Agenda y los Hermanos pueden agregarla a su calendario. Sin fecha se muestra «Fecha por confirmar». Hora de Chile.</small>
          </div>}
        </fieldset>}

        <fieldset className="museum-attachments"><legend>Fotos y documentos</legend>
          {items.length > 0 && <ul>{items.map(it => <li key={it.key}>
            <div className="museum-attachment-head">
              {it.preview ? <img src={it.preview} alt="" /> : <span className="museum-doc-icon" aria-hidden="true">PDF</span>}
              <div className="museum-attachment-fields">
                <label><span>Título</span><input value={it.title} maxLength={200} onChange={e => patchItem(it.key, { title: e.target.value })} /></label>
                <label><span>Historia o comentario</span><textarea rows={2} maxLength={4000} value={it.story} onChange={e => patchItem(it.key, { story: e.target.value })} /></label>
                <label><span>Crédito o fuente</span><input value={it.credit} maxLength={300} onChange={e => patchItem(it.key, { credit: e.target.value })} /></label>
              </div>
            </div>
            <div className="museum-attachment-meta"><span className="muted">{it.kind === 'image' ? 'Foto' : 'Documento PDF'}{it.file ? ' · se subirá al guardar' : ''}{it === lead ? ' · foto principal' : ''}</span>
              <button type="button" className="secondary-action" onClick={() => removeItem(it)}>Quitar</button></div>
          </li>)}</ul>}
          {!can(rights, 'write') && <small>Comunicaciones no le delegó subir archivos.</small>}
          {can(rights, 'write') && <div className="museum-upload">
            <label><span>Subir foto o documento (PNG o JPG hasta 5 MB, PDF hasta 25 MB)</span><input type="file" accept="image/png,image/jpeg,application/pdf" onChange={e => setPicked(e.target.files?.[0] ?? null)} /></label>
            {picked && <>
              <label><span>Título</span><input value={pTitle} maxLength={200} onChange={e => setPTitle(e.target.value)} /></label>
              <label><span>Historia o comentario</span><textarea rows={2} maxLength={4000} value={pStory} onChange={e => setPStory(e.target.value)} /></label>
              <label><span>Crédito o fuente</span><input value={pCredit} maxLength={300} onChange={e => setPCredit(e.target.value)} /></label>
              <button type="button" className="secondary-action" onClick={addPicked}>Agregar a este contenido</button>
            </>}
          </div>}
          <fieldset className="museum-audience"><legend>Ubicación de la foto principal</legend>
            {IMAGE_PLACEMENTS.map(p => <label key={p.code}><input type="radio" name={`museum-placement-${entry?.id ?? 'new'}`} checked={placement === p.code} onChange={() => set({ imagePlacement: p.code as ImagePlacement })} /> {p.label}</label>)}
          </fieldset>
        </fieldset>
        <p className="muted">Antes de publicar personas vivas o fotografías, confirme su autorización (Ley 21.719 y derechos de imagen) y cite siempre la fuente.</p>
      </div>

      <aside className="museum-preview" aria-label="Vista previa">
        <h3>Así lo verá un Hermano</h3>
        <div className="museum-preview-frame">
          <MuseumArticle entry={previewEntry} meeting={orderNews && <NewsMeeting entry={{ id: entryId ?? 'vista-previa', title: draft.title ?? '', minimumDegree: draft.minimumDegree ?? 1, ...meetingInput(meeting) }} />}
            lead={lead ? <><img src={lead.preview} alt={lead.title} />{(lead.story || lead.credit) && <figcaption>{lead.story}{lead.credit && <span className="muted"> Crédito: {lead.credit}</span>}</figcaption>}</> : null}
            more={others.length > 0 ? <section><h3>Fotografías y documentos</h3><ul className="museum-files">{others.map(o => <li key={o.key}>
              {o.preview ? <img src={o.preview} alt={o.title} /> : <span className="secondary-action">Documento PDF</span>}<strong>{o.title || 'Sin título'}</strong>{o.story && <p>{o.story}</p>}{o.credit && <p className="muted">Crédito: {o.credit}</p>}</li>)}</ul></section> : null} />
        </div>
      </aside>
    </div>
    {error && <div className="error-banner" role="alert">{error}</div>}
    {canPublish && <label className="museum-notify"><input type="checkbox" checked={notify} onChange={e => setNotify(e.target.checked)} /> Al publicar, avisar por la bandeja a los Hermanos que pueden verla</label>}
    <div className="button-row">
      {canPublish && <button type="button" className="primary-action" disabled={busy} onClick={() => void save(true)}>Publicar ahora</button>}
      <button type="button" className={canPublish ? 'secondary-action' : 'primary-action'} disabled={busy} onClick={() => void save()}>{busy ? 'Guardando…' : entry || entryId ? 'Guardar cambios' : 'Guardar borrador'}</button>
      {onCancel && <button type="button" className="secondary-action" onClick={onCancel}>Volver al listado</button>}
    </div>
  </section>
}
