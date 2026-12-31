import { useEffect, useState, type ReactNode } from 'react'
import type { MuseumEntry } from './api/pmgmApi'
import type { MuseumFile, MuseumFilesClient } from './api/museumFiles'

export const MUSEUM_CATEGORIES: Record<string, string> = {
  founder: 'Fundadores y fundadoras', grand_master: 'Grandes Maestros y Grandes Maestras', pioneer: 'Pioneros y pioneras', benefactor: 'Benefactores', other: 'Otras personas destacadas',
}
export const MUSEUM_AUDIENCES: Array<{ degree: number; label: string }> = [
  { degree: 1, label: 'Todos los Hermanos' }, { degree: 2, label: 'Desde Compañero' }, { degree: 3, label: 'Solo Maestros' },
]
export const KIND_LABEL: Record<string, string> = { news: 'Noticia', person: 'Persona destacada', milestone: 'Hitos Históricos Gran Logia Mixta', album: 'Galería', museum_history: 'Historia del Museo', order_news: 'Novedad' }

export const audienceName = (degree: number): string => MUSEUM_AUDIENCES.find(x => x.degree === degree)?.label ?? 'Todos los Hermanos'
export const lifeSpan = (e: Pick<MuseumEntry, 'birthYear' | 'deathYear'>): string =>
  e.birthYear && e.deathYear ? `${e.birthYear} – ${e.deathYear}` : e.birthYear ? `Desde ${e.birthYear}` : e.deathYear ? `Hasta ${e.deathYear}` : ''
export const formatDate = (iso: string | null): string => iso ? new Date(iso).toLocaleDateString('es-CL', { day: 'numeric', month: 'long', year: 'numeric' }) : ''


/** Imagen autenticada: se descarga con la sesión y se muestra desde un objeto local; nunca es una URL pública. */
export function MuseumImage({ files, file }: { files: MuseumFilesClient; file: MuseumFile }) {
  const [url, setUrl] = useState('')
  useEffect(() => {
    let live = true; let created = ''
    void files.download(file.id).then(blob => { if (live) { created = URL.createObjectURL(blob); setUrl(created) } }).catch(() => undefined)
    return () => { live = false; if (created) URL.revokeObjectURL(created) }
  }, [files, file.id])
  return url ? <img src={url} alt={file.title} loading="lazy" /> : <span className="muted" role="status">Cargando imagen…</span>
}

export async function openDocument(files: MuseumFilesClient, file: MuseumFile) {
  const blob = await files.download(file.id)
  const url = URL.createObjectURL(new Blob([blob], { type: 'application/pdf' }))
  window.open(url, '_blank', 'noopener')
  setTimeout(() => URL.revokeObjectURL(url), 60_000)
}


export type ImagePlacement = 'top' | 'left' | 'right'
export const IMAGE_PLACEMENTS: Array<{ code: ImagePlacement; label: string }> = [
  { code: 'top', label: 'Foto arriba, sobre el texto' }, { code: 'left', label: 'Foto a la izquierda' }, { code: 'right', label: 'Foto a la derecha' },
]
export const placementOf = (value?: string | null): ImagePlacement => value === 'left' || value === 'right' ? value : 'top'

type ArticleEntry = Pick<MuseumEntry, 'kind' | 'title' | 'summary' | 'body' | 'sources' | 'eventYear' | 'birthYear' | 'deathYear'> & { imagePlacement?: string | null }

/** Ficha del contenido tal como la lee un Hermano; la usan el lector y la vista previa de administración. */
export function MuseumArticle({ entry, lead, more, meeting }: { entry: ArticleEntry; lead: ReactNode; more?: ReactNode; meeting?: ReactNode }) {
  const placement = placementOf(entry.imagePlacement)
  return <div className={`museum-article ${lead ? `placement-${placement}` : ''}`}>
    {lead && <figure className="museum-lead-figure">{lead}</figure>}
    <div className="museum-article-text">
      <p className="eyebrow">{KIND_LABEL[entry.kind] ?? 'Museo'}{entry.eventYear ? ` · ${entry.eventYear}` : ''}{lifeSpan(entry) ? ` · ${lifeSpan(entry)}` : ''}</p>
      <h2>{entry.title || 'Sin título'}</h2>
      {entry.summary && <p className="museum-lead">{entry.summary}</p>}
      {meeting}
      {entry.body?.split(/\n{2,}/).map((p, i) => <p key={i}>{p}</p>)}
    </div>
    {more && <div className="museum-article-more">{more}</div>}
    {entry.sources && <div className="museum-article-more"><h3>Fuentes</h3><p className="muted">{entry.sources}</p></div>}
  </div>
}

export function useObjectUrl(blob: Blob | null): string {
  const [url, setUrl] = useState('')
  useEffect(() => {
    if (!blob) { setUrl(''); return undefined }
    const created = URL.createObjectURL(blob); setUrl(created)
    return () => URL.revokeObjectURL(created)
  }, [blob])
  return url
}
export type { MuseumFile, MuseumFilesClient }
