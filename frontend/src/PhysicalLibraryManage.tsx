import { useState } from 'react'
import { CONDITION_LABEL, DEGREE_LABEL, MAX_SHEET_ROWS, ORIGIN_LABEL, SHEET_HEADERS, WITHDRAWAL_LABEL, decodeSheet, parseSheet, type BookCondition, type BookCopy, type BookFields, type BookOrigin, type ImportResult, type LibraryPlace, type PhysicalBook, type PhysicalLibraryClient, type SheetRow, type WithdrawalKind } from './api/physicalLibrary'
import { ActionDrawer } from './actionKit'
import { deweyClassName, deweyClassOf } from './api/dewey'
import { CoverInputs, emptyCover, Field, FormDrawer, messageOf, today, type BookLabel, type CoverDraft } from './physicalLibraryShared'
import { COVER_IMAGE_MAX_BYTES, validateImage } from './api/moduleBanners'

const entries = <K extends string>(map: Record<K, string>) => Object.entries(map) as Array<[K, string]>
function DegreeSelect({ value, onChange }: { value: string; onChange: (v: string) => void }) {
  return <Field label="Grado que puede verlo" hint="Lo ven ese grado y los superiores."><select required value={value} onChange={e => onChange(e.target.value)}>
    <option value="">Elija el grado</option>{Object.entries(DEGREE_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></Field>
}
function PlaceSelect({ places, value, onChange }: { places: LibraryPlace[]; value: string; onChange: (v: string) => void }) {
  return <Field label="Ubicación (biblioteca física)"><select required value={value} onChange={e => onChange(e.target.value)}>
    <option value="">Elija la ubicación</option>{places.filter(p => p.active || p.id === value).map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select></Field>
}
function ConditionSelect({ value, onChange }: { value: BookCondition; onChange: (v: BookCondition) => void }) {
  return <Field label="Estado del libro"><select value={value} onChange={e => onChange(e.target.value as BookCondition)}>{entries(CONDITION_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></Field>
}

interface BookDraft { title: string; author: string; degree: string; description: string; isbn: string; dewey: string; publisher: string; year: string }
const bookDraft = (b?: PhysicalBook): BookDraft => ({ title: b?.title ?? '', author: b?.author ?? '', degree: b ? String(b.minimumDegree) : '', description: b?.description ?? '', isbn: b?.isbn ?? '', dewey: b?.deweyNumber ?? '', publisher: b?.publisher ?? '', year: b?.publicationYear ? String(b.publicationYear) : '' })
const toFields = (d: BookDraft): BookFields => ({ title: d.title, author: d.author, minimumDegree: Number(d.degree), description: d.description || null, isbn: d.isbn || null, deweyNumber: d.dewey || null, publisher: d.publisher || null, publicationYear: d.year ? Number(d.year) : null })
function BookInputs({ draft, set }: { draft: BookDraft; set: (d: BookDraft) => void }) {
  return <>
    <Field wide label="Título"><input required minLength={2} maxLength={200} value={draft.title} onChange={e => set({ ...draft, title: e.target.value })} /></Field>
    <Field wide label="Autor" hint="Si no se conoce, escriba «Sin autor»."><input required minLength={2} maxLength={200} value={draft.author} onChange={e => set({ ...draft, author: e.target.value })} /></Field>
    <DegreeSelect value={draft.degree} onChange={degree => set({ ...draft, degree })} />
  </>
}
function MoreInputs({ draft, set }: { draft: BookDraft; set: (d: BookDraft) => void }) {
  return <details className="wide book-more"><summary>Más datos (opcional)</summary><div className="book-form">
    <Field wide label="Descripción"><textarea rows={3} maxLength={1000} value={draft.description} onChange={e => set({ ...draft, description: e.target.value })} /></Field>
    <Field label="Editorial"><input maxLength={200} value={draft.publisher} onChange={e => set({ ...draft, publisher: e.target.value })} /></Field>
    <Field label="Año"><input type="number" min={1400} max={2100} value={draft.year} onChange={e => set({ ...draft, year: e.target.value })} /></Field>
    <Field label="ISBN"><input maxLength={20} value={draft.isbn} onChange={e => set({ ...draft, isbn: e.target.value })} /></Field>
    <Field label="Número Dewey (opcional)"><input maxLength={20} inputMode="decimal" placeholder="Por ejemplo 297.4" value={draft.dewey} onChange={e => set({ ...draft, dewey: e.target.value })} />{deweyClassOf(draft.dewey) && <small>Clase {deweyClassOf(draft.dewey)}: {deweyClassName(deweyClassOf(draft.dewey))}</small>}</Field>
  </div></details>
}

/** «Nuevo libro» y «Agregar ejemplar» (con `book`, los datos del libro ya vienen puestos). */
export function NewBookDrawer({ client, places, book, onDone }: { client: PhysicalLibraryClient; places: LibraryPlace[]; book?: PhysicalBook; onDone: (notice: string, labels: BookLabel[]) => void }) {
  const only = () => { const active = places.filter(p => p.active); return active.length === 1 ? active[0].id : '' }
  const blank = () => ({ placeId: only(), shelf: '', condition: 'good' as BookCondition, origin: 'donation' as BookOrigin, acquiredOn: today(), reference: '', quantity: '1' })
  const [draft, setDraft] = useState(bookDraft(book))
  const [copy, setCopy] = useState(blank)
  const [cover, setCover] = useState<CoverDraft>(emptyCover)
  const submit = async () => {
    const coverError = cover.file ? validateImage(cover.file, cover.alt, COVER_IMAGE_MAX_BYTES) : null
    if (coverError) throw new Error(coverError)
    const shelf = copy.shelf.trim() || null
    const result = await client.createBook({ ...toFields(draft), placeId: copy.placeId, shelf, condition: copy.condition, origin: copy.origin, acquiredOn: copy.origin === 'initial' ? null : copy.acquiredOn, originReference: copy.reference || null, quantity: Number(copy.quantity) })
    const place = places.find(p => p.id === copy.placeId)?.name ?? ''
    let coverNote = ''
    // El libro ya quedó registrado: si la portada falla, se avisa sin deshacer el alta.
    if (cover.file) { try { await client.uploadCover(result.id, cover.file, cover.alt) } catch (reason) { coverNote = ` La portada no se pudo guardar (${messageOf(reason)}); puede subirla desde «Editar libro».` } }
    onDone(`«${draft.title.trim()}» quedó registrado: ${result.labels.join(', ')}.${coverNote}`, result.labels.map(label => ({ label, title: draft.title.trim(), place, shelf })))
  }
  return <FormDrawer label={book ? 'Agregar ejemplar' : 'Nuevo libro'} tone={book ? 'secondary' : 'primary'} submitLabel="Guardar" onOpen={() => { setDraft(bookDraft(book)); setCopy(blank()); setCover(emptyCover()) }} onSubmit={submit}
    description={book ? `Otro ejemplar de «${book.title}».` : 'Al guardar recibe su número fijo y puede imprimir la etiqueta.'}>
    {!book && <BookInputs draft={draft} set={setDraft} />}
    <PlaceSelect places={places} value={copy.placeId} onChange={placeId => setCopy({ ...copy, placeId })} />
    <Field label="Estante"><input maxLength={60} placeholder="Ejemplo: A-2" value={copy.shelf} onChange={e => setCopy({ ...copy, shelf: e.target.value })} /></Field>
    <Field label="Cantidad de ejemplares"><input type="number" required min={1} max={50} value={copy.quantity} onChange={e => setCopy({ ...copy, quantity: e.target.value })} /></Field>
    <ConditionSelect value={copy.condition} onChange={condition => setCopy({ ...copy, condition })} />
    <Field label="Origen"><select value={copy.origin} onChange={e => setCopy({ ...copy, origin: e.target.value as BookOrigin })}>{entries(ORIGIN_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></Field>
    {copy.origin !== 'initial' && <Field label="Fecha de ingreso"><input type="date" required max={today()} value={copy.acquiredOn} onChange={e => setCopy({ ...copy, acquiredOn: e.target.value })} /></Field>}
    <Field wide label="Donante, proveedor o respaldo (opcional)" hint="Solo lo ve el Bibliotecario."><input maxLength={300} value={copy.reference} onChange={e => setCopy({ ...copy, reference: e.target.value })} /></Field>
    {!book && <CoverInputs value={cover} onChange={setCover} />}
    {!book && <MoreInputs draft={draft} set={setDraft} />}
  </FormDrawer>
}

export function EditBookDrawer({ client, book, onDone }: { client: PhysicalLibraryClient; book: PhysicalBook; onDone: (notice: string) => void }) {
  const [draft, setDraft] = useState(bookDraft(book))
  const [cover, setCover] = useState<CoverDraft>(emptyCover)
  const [removed, setRemoved] = useState(false)
  const has = book.hasCover === true && !removed
  return <FormDrawer label="Editar libro" submitLabel="Guardar cambios" onOpen={() => { setDraft(bookDraft(book)); setCover(emptyCover()); setRemoved(false) }} onSubmit={async () => {
    const coverError = cover.file ? validateImage(cover.file, cover.alt, COVER_IMAGE_MAX_BYTES) : null
    if (coverError) throw new Error(coverError)
    await client.updateBook(book.id, toFields(draft))
    if (removed && !cover.file) await client.removeCover(book.id)
    if (cover.file) await client.uploadCover(book.id, cover.file, cover.alt)
    onDone(`Se actualizó «${draft.title.trim()}».`)
  }}>
    <BookInputs draft={draft} set={setDraft} />
    <CoverInputs value={cover} onChange={setCover} current={{ has, alt: book.coverAlt, onRemove: () => setRemoved(true) }} />
    <MoreInputs draft={draft} set={setDraft} />
  </FormDrawer>
}

export function EditCopyDrawer({ client, places, copy, onDone }: { client: PhysicalLibraryClient; places: LibraryPlace[]; copy: BookCopy; onDone: (notice: string) => void }) {
  const start = () => ({ placeId: copy.placeId, shelf: copy.shelf ?? '', condition: copy.condition })
  const [draft, setDraft] = useState(start)
  return <FormDrawer label="Cambiar ubicación" title={`${copy.label} · ubicación y estado`} submitLabel="Guardar cambios" onOpen={() => setDraft(start())}
    onSubmit={async () => { await client.updateCopy(copy.id, { ...draft, shelf: draft.shelf.trim() || null }); onDone(`Se actualizó ${copy.label}.`) }}>
    <PlaceSelect places={places} value={draft.placeId} onChange={placeId => setDraft({ ...draft, placeId })} />
    <Field label="Estante"><input maxLength={60} value={draft.shelf} onChange={e => setDraft({ ...draft, shelf: e.target.value })} /></Field>
    <ConditionSelect value={draft.condition} onChange={condition => setDraft({ ...draft, condition })} />
  </FormDrawer>
}

export function WithdrawDrawer({ client, copy, title, onDone }: { client: PhysicalLibraryClient; copy: BookCopy; title: string; onDone: (notice: string) => void }) {
  const blank = () => ({ kind: 'damage' as WithdrawalKind, on: today(), note: '' })
  const [draft, setDraft] = useState(blank)
  return <FormDrawer label="Dar de baja" title={`Dar de baja ${copy.label}`} description={`«${title}» sale del catálogo. Su historia se conserva en el reporte «Dados de baja».`} submitLabel="Dar de baja"
    confirmMessage={`${copy.label} dejará de aparecer en la Biblioteca física. La baja no se puede deshacer.`} onOpen={() => setDraft(blank())}
    onSubmit={async () => { await client.withdrawCopy(copy.id, draft); onDone(`${copy.label} quedó dado de baja.`) }}>
    <Field label="Motivo"><select value={draft.kind} onChange={e => setDraft({ ...draft, kind: e.target.value as WithdrawalKind })}>{entries(WITHDRAWAL_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></Field>
    <Field label="Fecha de la baja"><input type="date" required max={today()} value={draft.on} onChange={e => setDraft({ ...draft, on: e.target.value })} /></Field>
    <Field wide label="Explicación"><textarea required minLength={3} maxLength={300} rows={3} value={draft.note} onChange={e => setDraft({ ...draft, note: e.target.value })} /></Field>
  </FormDrawer>
}

export function PlacesDrawer({ client, places, onDone }: { client: PhysicalLibraryClient; places: LibraryPlace[]; onDone: (notice: string) => void }) {
  const [name, setName] = useState('')
  const [names, setNames] = useState<Record<string, string>>({})
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const run = async (action: () => Promise<unknown>, notice: string) => {
    setBusy(true); setError('')
    try { await action(); setName(''); setNames({}); onDone(notice) } catch (reason) { setError(messageOf(reason)) } finally { setBusy(false) }
  }
  return <ActionDrawer label="Ubicaciones" tone="secondary" keepOpen description="Las bibliotecas físicas donde se guardan los libros.">
    <form className="book-form" onSubmit={e => { e.preventDefault(); void run(() => client.createPlace(name), `Se creó la ubicación «${name.trim()}».`) }}>
      <Field wide label="Nueva ubicación"><input required minLength={2} maxLength={80} placeholder="Ejemplo: Valparaíso" value={name} onChange={e => setName(e.target.value)} /></Field>
      <button type="submit" className="action-trigger primary wide" disabled={busy}>Agregar ubicación</button>
    </form>
    {error && <p className="error-banner" role="alert">{error}</p>}
    <ul className="book-places">{places.map(p => { const value = names[p.id] ?? p.name; return <li key={p.id}>
      <Field label={p.active ? 'Nombre' : 'Nombre (desactivada)'}><input maxLength={80} value={value} onChange={e => setNames({ ...names, [p.id]: e.target.value })} /></Field>
      <div>
        <button type="button" className="action-trigger secondary" disabled={busy || value.trim() === p.name} onClick={() => void run(() => client.updatePlace(p.id, { name: value, active: p.active }), 'Se cambió el nombre de la ubicación.')}>Guardar nombre</button>
        <button type="button" className="action-trigger secondary" disabled={busy} onClick={() => void run(() => client.updatePlace(p.id, { name: p.name, active: !p.active }), p.active ? `Se desactivó «${p.name}».` : `Se activó «${p.name}».`)}>{p.active ? 'Desactivar' : 'Activar'}</button>
      </div>
    </li> })}</ul>
  </ActionDrawer>
}

const SAMPLE = [SHEET_HEADERS, ['Título del libro', 'Nombre del autor', 'Aprendiz', 'Valparaíso', 'A-1', '1', 'Ya existía', ''], ['Otro libro', 'Sin autor', 'Maestro', 'Valparaíso', 'B-2', '2', 'Donación', '25-12-2026']]
function downloadTemplate() {
  const url = URL.createObjectURL(new Blob(['\uFEFF' + SAMPLE.map(r => r.join(';')).join('\r\n')], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a'); link.href = url; link.download = 'plantilla-biblioteca-fisica.csv'; document.body.appendChild(link); link.click(); link.remove()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}

export function ImportDrawer({ client, onDone }: { client: PhysicalLibraryClient; onDone: (notice: string) => void }) {
  const [text, setText] = useState('')
  const [review, setReview] = useState<{ rows: SheetRow[]; result: ImportResult } | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const change = (value: string) => { setText(value); setReview(null); setError('') }
  const send = async (rows: SheetRow[], apply: boolean) => {
    setBusy(true); setError('')
    try {
      if (rows.length === 0) throw new Error('La planilla no tiene libros.')
      if (rows.length > MAX_SHEET_ROWS) throw new Error(`La planilla admite hasta ${MAX_SHEET_ROWS} filas. Divídala en partes.`)
      const result = await client.importSheet(rows, apply)
      if (result.applied) { setText(''); setReview(null); onDone(`Se cargaron ${result.copies} ejemplares (${result.newBooks} libros nuevos).`) } else setReview({ rows, result })
    } catch (reason) { setError(messageOf(reason)) } finally { setBusy(false) }
  }
  const result = review?.result
  return <ActionDrawer label="Cargar planilla" tone="secondary" keepOpen wide description="Para registrar muchos libros de una vez. Primero se revisa; no se guarda nada hasta que usted confirme.">
    <ol className="book-steps"><li>Descargue la plantilla y complétela en Excel.</li><li>Copie las celdas en Excel y péguelas aquí, o elija el archivo guardado como CSV.</li><li>Pulse «Revisar» y luego «Cargar libros».</li></ol>
    <div className="book-actions"><button type="button" className="action-trigger secondary" onClick={downloadTemplate}>Descargar plantilla</button>
      <label className="action-trigger secondary book-file">Elegir archivo CSV<input type="file" accept=".csv,.txt,text/csv,text/plain" onChange={e => { const file = e.target.files?.[0]; e.target.value = ''; if (!file) return; if (file.size > 1024 * 1024) { setError('El archivo excede 1 MB.'); return } void file.arrayBuffer().then(b => change(decodeSheet(b))).catch(r => setError(messageOf(r))) }} /></label></div>
    <Field wide label="Libros (pegados desde Excel)" hint={`Columnas: ${SHEET_HEADERS.join(', ')}.`}><textarea rows={8} value={text} onChange={e => change(e.target.value)} /></Field>
    {error && <p className="error-banner" role="alert">{error}</p>}
    {result && <div role="status" className="book-review">
      {result.errors.length === 0 ? <p><strong>Todo correcto.</strong> Se agregarán {result.copies} ejemplares; {result.newBooks} libros son nuevos.</p>
        : <><p><strong>Hay {result.errors.length} {result.errors.length === 1 ? 'fila' : 'filas'} por corregir.</strong> No se guardó nada.</p>
          <ul>{result.errors.slice(0, 50).map(x => <li key={x.row}><strong>Libro {x.row}{x.title ? ` («${x.title}»)` : ''}:</strong> {x.message}</li>)}</ul></>}
    </div>}
    <div className="book-actions">
      <button type="button" className={`action-trigger ${result?.errors.length === 0 ? 'secondary' : 'primary'}`} disabled={busy || !text.trim()} onClick={() => void send(parseSheet(text), false)}>Revisar</button>
      {review && result?.errors.length === 0 && <button type="button" className="action-trigger primary" disabled={busy} onClick={() => void send(review.rows, true)}>Cargar libros</button>}
    </div>
  </ActionDrawer>
}
