import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { ActionDrawer } from './actionKit'
import type { PmgmApiClient } from './api/pmgmApi'
import type { PhysicalLibraryClient } from './api/physicalLibrary'
import { code128Path } from './code128'

export const messageOf = (reason: unknown) => reason instanceof Error ? reason.message : 'No fue posible completar la operación.'
export const longDate = (iso: string | null) => iso ? new Intl.DateTimeFormat('es-CL', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' }).format(new Date(`${iso}T00:00:00Z`)) : ''
export const today = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date())

export function usePhysicalLibrary(api: PmgmApiClient): PhysicalLibraryClient | null {
  const [client, setClient] = useState<PhysicalLibraryClient | null>(null)
  useEffect(() => { let live = true; void api.physicalLibrary().then(c => { if (live) setClient(() => c) }); return () => { live = false } }, [api])
  return client
}

export function Field({ label, wide = false, hint, children }: { label: string; wide?: boolean; hint?: string; children: ReactNode }) {
  return <label className={wide ? 'book-field wide' : 'book-field'}><span>{label}</span>{children}{hint && <small>{hint}</small>}</label>
}

/** Formulario en panel lateral: si el servidor lo rechaza, el panel sigue abierto con lo escrito y muestra el motivo. */
export function FormDrawer({ label, title, description, tone = 'secondary', submitLabel, confirmMessage, onOpen, onSubmit, children }: {
  label: string; title?: string; description?: string; tone?: 'primary' | 'secondary'; submitLabel: string; confirmMessage?: string
  onOpen?: () => void; onSubmit: () => Promise<void>; children: ReactNode
}) {
  const [open, setOpen] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const change = (value: boolean) => { setOpen(value); setError(''); if (value) onOpen?.() }
  const submit = async (event: FormEvent) => {
    event.preventDefault(); setBusy(true); setError('')
    try { await onSubmit(); setOpen(false) } catch (reason) { setError(messageOf(reason)) } finally { setBusy(false) }
  }
  return <ActionDrawer label={label} title={title} description={description} tone={tone} keepOpen confirmMessage={confirmMessage} open={open} onOpenChange={change}>
    {open && <form className="book-form" onSubmit={submit}>
      {children}
      {error && <p className="error-banner wide" role="alert">{error}</p>}
      <button type="submit" className="action-trigger primary wide" disabled={busy}>{busy ? 'Guardando…' : submitLabel}</button>
    </form>}
  </ActionDrawer>
}

export interface BookLabel { label: string; title: string; place: string; shelf: string | null }

export function Barcode({ value }: { value: string }) {
  const { path, width } = code128Path(value)
  return <svg className="book-barcode" viewBox={`0 0 ${width} 40`} preserveAspectRatio="none" role="img" aria-label={`Código de barras ${value}`} shapeRendering="crispEdges"><path d={path} /></svg>
}

/** Imprime solo la hoja pedida (etiquetas o reporte); la hoja se retira al terminar. */
export function usePrintSheet(): [(sheet: ReactNode) => void, ReactNode] {
  const [sheet, setSheet] = useState<ReactNode>(null)
  const pending = useRef(false)
  const print = useCallback((content: ReactNode) => { pending.current = true; setSheet(content) }, [])
  useEffect(() => {
    if (!sheet || !pending.current) return undefined
    pending.current = false
    const done = () => setSheet(null)
    window.addEventListener('afterprint', done, { once: true })
    const timer = window.setTimeout(() => window.print(), 50)
    return () => { window.clearTimeout(timer); window.removeEventListener('afterprint', done) }
  }, [sheet])
  return [print, sheet ? createPortal(<div className="debt-print-sheet" aria-hidden="true">{sheet}</div>, document.body) : null]
}

export function LabelSheet({ labels }: { labels: BookLabel[] }) {
  return <div className="book-labels">{labels.map(x => <div key={x.label} className="book-label">
    <strong>{x.title}</strong><Barcode value={x.label} /><b>{x.label}</b><span>{x.place}{x.shelf ? ` · Estante ${x.shelf}` : ''}</span>
  </div>)}</div>
}

/** Un plazo vencido no se anuncia como fecha de vuelta: ya pasó y confundiría a quien espera el libro. */
export const loanedText = (dueOn: string | null) => dueOn ? `Prestado, ${dueOn >= today() ? 'vuelve' : 'debía volver'} el ${longDate(dueOn)}` : 'Prestado'

/** Portada opcional del libro (PNG o JPG hasta 1 MB) y su descripción para quienes no pueden verla. */
export interface CoverDraft { file: File | null; alt: string }
export const emptyCover = (): CoverDraft => ({ file: null, alt: '' })
export function CoverInputs({ value, onChange, current }: { value: CoverDraft; onChange: (next: CoverDraft) => void; current?: { has: boolean; alt?: string | null; onRemove?: () => void } }) {
  return <>
    <Field wide label="Portada (opcional)" hint="Imagen PNG o JPG de hasta 1 MB. Se muestra como icono del libro en el listado.">
      <input type="file" accept="image/png,image/jpeg" onChange={e => onChange({ ...value, file: e.target.files?.[0] ?? null })} /></Field>
    {(value.file || current?.has) && <Field wide label="Descripción de la portada" hint="Para quienes no pueden verla, por ejemplo: «Tapa azul con el título en dorado».">
      <input maxLength={200} required={value.file !== null} value={value.alt} placeholder={current?.alt ?? ''} onChange={e => onChange({ ...value, alt: e.target.value })} /></Field>}
    {current?.has && current.onRemove && <button type="button" className="action-trigger secondary wide" onClick={current.onRemove}>Quitar portada actual</button>}
  </>
}

/** Portada del libro en el listado: la imagen si el Bibliotecario la subió; si no, el icono de siempre. */
export function useCoverUrl(client: PhysicalLibraryClient | null, bookId: string, has: boolean | undefined, version: number | undefined): string | null {
  const [url, setUrl] = useState<string | null>(null)
  useEffect(() => {
    if (!client || !has) { setUrl(null); return undefined }
    let live = true; let made: string | null = null
    void client.coverUrl(bookId).then(next => { if (live) { made = next; setUrl(next) } else if (next) URL.revokeObjectURL(next) }).catch(() => { if (live) setUrl(null) })
    return () => { live = false; if (made) URL.revokeObjectURL(made) }
  }, [client, bookId, has, version])
  return url
}
