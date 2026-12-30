import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'
import { BANNER_IMAGE_MAX_BYTES, BANNER_PARAGRAPH_MAX, IMAGE_ALT_MAX, validateImage, type BannerModule, type ModuleBanner, type ModuleBannersClient } from './api/moduleBanners'
import './module-heading.css'

const message = (reason: unknown) => reason instanceof Error ? reason.message : 'No fue posible completar la operación.'

/** Carga el encabezado del módulo y su imagen; el administrador del módulo puede cambiarlos. Sin personalización muestra el texto original. */
function useModuleBanner(api: PmgmApiClient | undefined, module: BannerModule, refreshKey?: string) {
  const [client, setClient] = useState<ModuleBannersClient | null>(null)
  const [banner, setBanner] = useState<ModuleBanner | null>(null)
  const [imageUrl, setImageUrl] = useState<string | null>(null)
  const current = useRef<string | null>(null)

  const show = useCallback(async (c: ModuleBannersClient, next: ModuleBanner) => {
    setBanner(next)
    const url = next.hasImage ? await c.imageUrl(module).catch(() => null) : null
    if (current.current) URL.revokeObjectURL(current.current)
    current.current = url
    setImageUrl(url)
  }, [module])

  useEffect(() => {
    let live = true
    if (!api) return undefined
    void api.moduleBanners().then(async c => { const next = await c.get(module); if (live) { setClient(c); await show(c, next) } }).catch(() => undefined)
    return () => { live = false }
  }, [api, module, show, refreshKey])
  useEffect(() => () => { if (current.current) URL.revokeObjectURL(current.current) }, [])
  return { client, banner, imageUrl, show }
}

function Editor({ module, client, banner, onChanged, onClose }: { module: BannerModule; client: ModuleBannersClient; banner: ModuleBanner; onChanged: (next: ModuleBanner) => void; onClose: () => void }) {
  const [paragraph, setParagraph] = useState(banner.paragraph ?? '')
  const [alt, setAlt] = useState(banner.imageAlt ?? '')
  const [file, setFile] = useState<File | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const run = async (work: () => Promise<ModuleBanner>, done: string) => {
    setBusy(true); setError(''); setNotice('')
    try { onChanged(await work()); setNotice(done) } catch (reason) { setError(message(reason)) } finally { setBusy(false) }
  }
  const imageError = file ? validateImage(file, alt, BANNER_IMAGE_MAX_BYTES) : null
  return <section className="panel module-heading-editor" aria-label="Editar el encabezado del módulo">
    <h2>Editar el encabezado</h2>
    <p className="module-heading-hint">El título no cambia. Usted puede escribir el párrafo que lo acompaña y elegir una imagen de fondo. Si no define alguno, se mantiene el texto original o el azul institucional.</p>
    <label className="module-heading-field"><span>Párrafo bajo el título</span>
      <textarea rows={3} maxLength={BANNER_PARAGRAPH_MAX} value={paragraph} onChange={event => setParagraph(event.target.value)} />
      <small>{paragraph.length} de {BANNER_PARAGRAPH_MAX} caracteres. Déjelo vacío para volver al texto original.</small></label>
    <button className="module-heading-action" type="button" disabled={busy} onClick={() => void run(() => client.saveParagraph(module, paragraph), 'Párrafo guardado.')}>Guardar párrafo</button>
    <hr />
    <label className="module-heading-field"><span>Imagen de fondo (PNG o JPG, hasta {BANNER_IMAGE_MAX_BYTES / (1024 * 1024)} MB)</span>
      <input type="file" accept="image/png,image/jpeg" onChange={event => setFile(event.target.files?.[0] ?? null)} /></label>
    <label className="module-heading-field"><span>Descripción de la imagen, para quienes no pueden verla</span>
      <input type="text" maxLength={IMAGE_ALT_MAX} value={alt} onChange={event => setAlt(event.target.value)} /></label>
    {file && imageError && <p className="module-heading-problem" role="alert">{imageError}</p>}
    <div className="module-heading-actions">
      <button className="module-heading-action" type="button" disabled={busy || !file || imageError !== null} onClick={() => file && void run(() => client.uploadImage(module, file, alt), 'Imagen guardada.')}>Subir imagen</button>
      {banner.hasImage && <button className="module-heading-secondary" type="button" disabled={busy} onClick={() => void run(() => client.removeImage(module), 'Imagen quitada.')}>Quitar imagen</button>}
      <button className="module-heading-secondary" type="button" onClick={onClose}>Cerrar</button>
    </div>
    {error && <p className="module-heading-problem" role="alert">{error}</p>}
    {notice && <p className="module-heading-ok" role="status">{notice}</p>}
  </section>
}

/** Encabezado homologado de los módulos de conocimiento: título, párrafo, contador opcional e imagen de fondo editable por su administrador. */
export default function ModuleHeading({ api, module, eyebrow, title, fallbackText, badge, className = '', refreshKey }: { api?: PmgmApiClient; refreshKey?: string; module: BannerModule; eyebrow: string; title: string; fallbackText: string; badge?: ReactNode; className?: string }) {
  const { client, banner, imageUrl, show } = useModuleBanner(api, module, refreshKey)
  const [editing, setEditing] = useState(false)
  const text = banner?.paragraph?.trim() || fallbackText
  const canEdit = banner?.canEdit === true && client !== null
  return <>
    <section className={`page-heading module-heading ${className}${imageUrl ? ' has-image' : ''}`}>
      {imageUrl && <div className="module-heading-bg" role="img" aria-label={banner?.imageAlt ?? 'Imagen del módulo'} style={{ backgroundImage: `url("${imageUrl}")` }} />}
      <div className="module-heading-text"><p className="eyebrow">{eyebrow}</p><h1>{title}</h1><p>{text}</p></div>
      <div className="module-heading-side">
        {badge}
        {canEdit && <button className="module-heading-edit" type="button" aria-expanded={editing} onClick={() => setEditing(value => !value)}>Editar encabezado</button>}
      </div>
    </section>
    {editing && canEdit && banner && client && <Editor module={module} client={client} banner={banner} onChanged={next => void show(client, next)} onClose={() => setEditing(false)} />}
  </>
}
