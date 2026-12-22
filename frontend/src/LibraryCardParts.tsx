import { useEffect, useRef, useState, type ReactNode } from 'react'
import type { DocumentApiClient } from './api/documentApi'

/**
 * Portada de la tarjeta de Biblioteca. Si el documento tiene portada personalizada la pide al servidor (con los
 * mismos permisos del documento, por eso va con token y no como URL pública) y la muestra; si no hay o falla,
 * se queda el ícono de la categoría que se pasa como contenido.
 */
export function LibraryCardCover({ api, documentId, hasCover, revision, children }: {
  api: DocumentApiClient; documentId: string; hasCover: boolean; revision: number; children: ReactNode
}) {
  const [url, setUrl] = useState<string | null>(null)
  useEffect(() => {
    if (!hasCover) return
    let active = true
    let objectUrl: string | null = null
    api.downloadLibraryCover(documentId)
      .then(blob => { if (!active) return; if (blob) { objectUrl = URL.createObjectURL(blob); setUrl(objectUrl) } else setUrl(null) })
      .catch(() => { if (active) setUrl(null) })
    return () => { active = false; if (objectUrl) URL.revokeObjectURL(objectUrl) }
  }, [api, documentId, hasCover, revision])
  const showing = hasCover && url !== null
  return <div className={`library-card-cover${showing ? ' has-image' : ''}`} aria-hidden="true">
    {showing && <img src={url} alt="" loading="lazy" decoding="async" />}
    {children}
  </div>
}

/** Visor de PDF dentro de la plataforma: el archivo se pide por el mismo canal que «Descargar» y no se guarda. */
export function PdfViewerDialog({ title, url, onClose, onDownload }: { title: string; url: string; onClose: () => void; onDownload: () => void }) {
  const closeRef = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    closeRef.current?.focus()
    const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') onClose() }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])
  return <div className="library-viewer-layer">
    <button type="button" className="library-viewer-backdrop" aria-label="Cerrar visor" tabIndex={-1} onClick={onClose} />
    <section className="library-viewer" role="dialog" aria-modal="true" aria-label={`Visor: ${title}`}>
      <header>
        <h2>{title}</h2>
        <button type="button" className="document-secondary compact" onClick={onDownload}>Descargar</button>
        <a className="document-secondary compact" href={url} target="_blank" rel="noopener noreferrer">Abrir en otra pestaña</a>
        <button type="button" ref={closeRef} className="document-primary compact" onClick={onClose}>Cerrar</button>
      </header>
      <iframe title={title} src={url} />
      <p className="library-viewer-hint">Si tu navegador no muestra el documento aquí (por ejemplo en algunos celulares), usa «Abrir en otra pestaña» o «Descargar».</p>
    </section>
  </div>
}
