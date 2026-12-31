import ModuleHeading from './ModuleHeading'
import { useCallback, useEffect, useState } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'
import { DEWEY_CLASSES, deweyLabel } from './api/dewey'
import { CONDITION_LABEL, DEGREE_LABEL, type BookCatalog, type BookCopy, type PhysicalBook, type PhysicalLibraryClient } from './api/physicalLibrary'
import { EditBookDrawer, EditCopyDrawer, ImportDrawer, NewBookDrawer, PlacesDrawer, WithdrawDrawer } from './PhysicalLibraryManage'
import { LabelSheet, loanedText, longDate, today, messageOf, useCoverUrl, usePhysicalLibrary, usePrintSheet, type BookLabel } from './physicalLibraryShared'
import './physicalLibrary.css'

const SPINES = ['#06148E', '#7A4B12', '#28785A', '#6B2440', '#3E4C6D', '#4A3B7C']
function Cover({ book, client, large = false }: { book: PhysicalBook; client: PhysicalLibraryClient | null; large?: boolean }) {
  const image = useCoverUrl(client, book.id, book.hasCover, book.coverVersion)
  if (image) return <img className={large ? 'book-cover large has-image' : 'book-cover has-image'} src={image} alt={book.coverAlt ?? `Portada de «${book.title}»`} loading="lazy" />
  const tone = [...book.title].reduce((n, c) => n + c.charCodeAt(0), 0) % SPINES.length
  return <span className={large ? 'book-cover large' : 'book-cover'} style={{ background: SPINES[tone] }} aria-hidden="true" />
}
const placesOf = (book: PhysicalBook) => { const names = [...new Set(book.copies.map(c => c.place))]; return names.length > 1 ? `${names.slice(0, -1).join(', ')} y ${names.at(-1)}` : names[0] ?? '' }

const available = (c: BookCopy): [string, string] => c.availability === 'available' ? ['Disponible', 'ok'] : c.availability === 'held' ? ['Apartado', 'wait'] : [loanedText(c.dueOn), 'wait']
/** Cuántos quedan: «1 disponible» o, con varios ejemplares, «2 de 3 disponibles». */
const freeText = (copies: BookCopy[]) => { const free = copies.filter(c => c.availability === 'available').length; return `${copies.length > 1 ? `${free} de ${copies.length}` : free} ${free === 1 ? 'disponible' : 'disponibles'}` }
/** Si no queda ninguno: «Vuelve el…» o, con varios ejemplares, «El más próximo vuelve el…». Con todos los plazos vencidos dice «Debía volver el…»: esa fecha ya pasó. */
function returnText(copies: BookCopy[]): string | null {
  if (copies.some(c => c.availability === 'available')) return null
  const dates = copies.map(c => c.dueOn).filter((d): d is string => Boolean(d)).sort()
  const next = dates.find(d => d >= today())
  if (next) return copies.length > 1 ? `El más próximo vuelve el ${longDate(next)}` : `Vuelve el ${longDate(next)}`
  return dates.length > 0 ? `Debía volver el ${longDate(dates[0])}` : 'Apartado para un hermano'
}
const byPlace = (book: PhysicalBook) => { const groups = new Map<string, BookCopy[]>(); for (const c of book.copies) groups.set(c.placeId, [...groups.get(c.placeId) ?? [], c]); return [...groups.values()] }
function Status({ book }: { book: PhysicalBook }) {
  const back = returnText(book.copies)
  return <><span className={`book-state ${back ? 'wait' : 'ok'}`}>{freeText(book.copies)}</span>{back && <span className="book-state wait">{back}</span>}</>
}

/** Biblioteca física (#1323): el Hermano busca los libros de su grado y ve dónde están; el Bibliotecario los administra. */
export default function PhysicalLibraryPage({ api, onMyBooks }: { api: PmgmApiClient; onMyBooks?: () => void }) {
  const client = usePhysicalLibrary(api)
  const [text, setText] = useState('')
  const [q, setQ] = useState('')
  const [placeId, setPlaceId] = useState('')
  const [degree, setDegree] = useState(0)
  const [deweyClass, setDeweyClass] = useState('')
  const [page, setPage] = useState(1)
  const [data, setData] = useState<BookCatalog | null>(null)
  const [openId, setOpenId] = useState<string | null>(null)
  const [revision, setRevision] = useState(0)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [labels, setLabels] = useState<BookLabel[]>([])
  const [print, sheet] = usePrintSheet()

  useEffect(() => { const timer = window.setTimeout(() => { setQ(text); setPage(1) }, 300); return () => window.clearTimeout(timer) }, [text])
  useEffect(() => {
    if (!client) return undefined
    let live = true
    client.list({ q, placeId, degree, deweyClass: deweyClass || undefined, page }).then(r => { if (live) { setData(r); setError('') } }).catch(reason => { if (live) setError(messageOf(reason)) })
    return () => { live = false }
  }, [client, q, placeId, degree, deweyClass, page, revision])
  const done = useCallback((message: string, created: BookLabel[] = []) => { setNotice(message); setLabels(created); setRevision(n => n + 1) }, [])

  const book = openId ? data?.items.find(x => x.id === openId) ?? null : null
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1
  const filtered = Boolean(q.trim() || placeId || degree || deweyClass)
  const degrees = [1, 2, 3].filter(d => d <= (data?.degree ?? 0))
  const hasPlaces = data?.places.some(p => p.active) ?? false

  return <div className="physical-library">
    <ModuleHeading api={api} module="biblioteca-fisica" eyebrow="Biblioteca y documentos" title="Biblioteca física"
      fallbackText="Libros de papel de nuestra Orden: busque un libro, vea en qué biblioteca está y pídalo."
      badge={data ? <span className="count-badge">{data.total === 1 ? '1 libro' : `${data.total} libros`}</span> : undefined} />
    {error && <div className="error-banner" role="alert"><strong>Biblioteca física</strong><span>{error}</span></div>}
    {notice && <div className="panel book-notice" role="status"><strong>{notice}</strong>
      {labels.length > 0 && <button type="button" className="action-trigger primary" onClick={() => print(<LabelSheet labels={labels} />)}>{labels.length === 1 ? 'Imprimir etiqueta' : `Imprimir ${labels.length} etiquetas`}</button>}</div>}
    {book && client && data ? <BookDetail book={book} data={data} client={client} onBack={() => setOpenId(null)} onMyBooks={onMyBooks} onDone={done} onPrint={items => print(<LabelSheet labels={items} />)} /> : <>
      {data?.canManage && client && <section className="panel book-actions" aria-label="Administrar libros">
        {hasPlaces && <NewBookDrawer client={client} places={data.places} onDone={done} />}
        {hasPlaces && <ImportDrawer client={client} onDone={done} />}
        <PlacesDrawer client={client} places={data.places} onDone={done} />
        {!hasPlaces && <p>Para comenzar, cree la primera ubicación (por ejemplo, Valparaíso).</p>}
      </section>}
      <section className="panel book-filters" aria-label="Buscar libros">
        <label className="book-field grow"><span>Buscar libro</span><input type="search" placeholder={data?.canManage ? 'Título, autor o número LIB' : 'Título o autor'} value={text} onChange={e => setText(e.target.value)} /></label>
        <label className="book-field"><span>Ubicación</span><select value={placeId} onChange={e => { setPlaceId(e.target.value); setPage(1) }}><option value="">Todas las bibliotecas</option>{data?.places.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select></label>
        <label className="book-field"><span>Clase Dewey</span><select value={deweyClass} onChange={e => { setDeweyClass(e.target.value); setPage(1) }}><option value="">Todas las clases</option>{DEWEY_CLASSES.map(c => <option key={c.code} value={c.code}>{c.code} · {c.name}</option>)}</select></label>
        {degrees.length > 1 && <div className="book-degrees" role="group" aria-label="Grado">{[0, ...degrees].map(d => <button key={d} type="button" aria-pressed={degree === d} onClick={() => { setDegree(d); setPage(1) }}>{d === 0 ? 'Todos' : DEGREE_LABEL[d]}</button>)}</div>}
      </section>
      {!data ? !error && <p className="muted" role="status">Cargando los libros…</p>
        : data.items.length === 0 ? <section className="panel"><p>{filtered ? 'No hay libros con esa búsqueda. Pruebe con otra ubicación o grado.' : 'Aún no hay libros registrados para su grado.'}</p></section>
          : <><p className="book-count" aria-live="polite">{data.total === 1 ? '1 libro' : `${data.total} libros`}</p>
            <ul className="book-grid">{data.items.map(b => <li key={b.id}><button type="button" className="book-card" onClick={() => { setOpenId(b.id); setNotice(''); setLabels([]); window.scrollTo({ top: 0 }) }}>
              <Cover book={b} client={client} /><span className="book-card-text"><strong>{b.title}</strong><span>{b.author}</span><span>Grado: {DEGREE_LABEL[b.minimumDegree]}</span><span className="book-place">Está en: {placesOf(b)}</span><Status book={b} /></span>
            </button></li>)}</ul>
            {pages > 1 && <nav className="book-pages" aria-label="Páginas"><button type="button" className="action-trigger secondary" disabled={data.page <= 1} onClick={() => setPage(data.page - 1)}>Anterior</button><span>Página {data.page} de {pages}</span><button type="button" className="action-trigger secondary" disabled={data.page >= pages} onClick={() => setPage(data.page + 1)}>Siguiente</button></nav>}</>}
    </>}
    {sheet}
  </div>
}

function BookDetail({ book, data, client, onBack, onMyBooks, onDone, onPrint }: { onMyBooks?: () => void; book: PhysicalBook; data: BookCatalog; client: PhysicalLibraryClient; onBack: () => void; onDone: (notice: string, labels?: BookLabel[]) => void; onPrint: (labels: BookLabel[]) => void }) {
  const meta = [book.publisher, book.publicationYear, book.isbn && `ISBN ${book.isbn}`, deweyLabel(book.deweyNumber)].filter(Boolean).join(' · ')
  return <>
    <button type="button" className="secondary-action book-back" onClick={onBack}>← Volver a Biblioteca física</button>
    <article className="book-detail">
      <div className="panel book-detail-main"><Cover book={book} client={client} large /><div><h2>{book.title}</h2><p>{book.author}</p><p className="book-degree">Grado: {DEGREE_LABEL[book.minimumDegree]}</p>{book.description && <p>{book.description}</p>}{meta && <p className="muted">{meta}</p>}
        {data.canManage && <div className="book-actions"><EditBookDrawer client={client} book={book} onDone={onDone} /><NewBookDrawer client={client} places={data.places} book={book} onDone={onDone} /></div>}</div></div>
      <section className="panel" aria-label="Dónde está"><h2>¿Dónde está?</h2>
        {book.copies.length > 1 && <ul className="book-summary" aria-label="Ejemplares por biblioteca">{byPlace(book).map(g => <li key={g[0].placeId}><strong>{g[0].place}:</strong> {freeText(g)}{returnText(g) && `. ${returnText(g)}`}</li>)}</ul>}
        <ul className="book-copies">{byPlace(book).flat().map(c => <li key={c.id}>
          <div><strong>{c.place}</strong><span>{c.shelf ? `Estante ${c.shelf} · ` : ''}{c.label}{data.canManage || c.condition !== 'good' ? ` · Estado: ${CONDITION_LABEL[c.condition].toLowerCase()}` : ''}</span><span className={`book-state ${available(c)[1]}`}>{available(c)[0]}</span></div>
          {data.canManage && <div className="book-actions">
            <EditCopyDrawer client={client} places={data.places} copy={c} onDone={onDone} />
            <button type="button" className="action-trigger secondary" onClick={() => onPrint([{ label: c.label, title: book.title, place: c.place, shelf: c.shelf }])}>Imprimir etiqueta</button>
            {c.availability === 'available' && <WithdrawDrawer client={client} copy={c} title={book.title} onDone={onDone} />}</div>}
        </li>)}</ul>
        {!data.canManage && <RequestBook book={book} client={client} onMyBooks={onMyBooks} />}
      </section>
    </article>
  </>
}

function RequestBook({ book, client, onMyBooks }: { book: PhysicalBook; client: PhysicalLibraryClient; onMyBooks?: () => void }) {
  const places = [...new Map(book.copies.map(c => [c.placeId, c.place])).entries()]
  const free = (id: string) => book.copies.some(c => c.placeId === id && c.availability === 'available')
  const [placeId, setPlaceId] = useState(places.find(([id]) => free(id))?.[0] ?? places[0]?.[0] ?? '')
  const [sent, setSent] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const send = async () => { setBusy(true); setError(''); try { await client.requestBook(book.id, placeId); setSent(true) } catch (reason) { setError(messageOf(reason)) } finally { setBusy(false) } }
  if (sent) return <div className="book-request" role="status"><p><strong>Pedido enviado.</strong> Recibirá un aviso cuando el libro esté listo para retirar en {places.find(([id]) => id === placeId)?.[1]}.</p>{onMyBooks && <button type="button" className="action-trigger secondary" onClick={onMyBooks}>Ver «Mis libros»</button>}</div>
  return <div className="book-request">
    {places.length > 1 && <label className="book-field"><span>¿Dónde desea retirarlo?</span><select value={placeId} onChange={e => setPlaceId(e.target.value)}>{places.map(([id, name]) => <option key={id} value={id}>{name} ({freeText(book.copies.filter(c => c.placeId === id))})</option>)}</select></label>}
    {!free(placeId) && <p>Por ahora no hay un ejemplar disponible. Puede pedirlo y quedará en espera.</p>}
    {error && <p className="error-banner" role="alert">{error}</p>}
    <button type="button" className="action-trigger primary" disabled={busy} onClick={() => void send()}>{busy ? 'Enviando…' : 'Pedir este libro'}</button>
  </div>
}
