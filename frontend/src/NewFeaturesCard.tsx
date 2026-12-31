import { useState } from 'react'
import type { HelpAccess, HelpGuide, HelpTarget } from './help/helpGuides'
import { noveltiesFor, readSeen, writeSeen } from './help/novelties'
import { chileCivilDate } from './admissionDates'

const dateLabel = (iso: string) => new Date(`${iso}T12:00:00Z`).toLocaleDateString('es-CL', { day: 'numeric', month: 'long', timeZone: 'UTC' })

/** «Funciones nuevas» (antes «Novedades», nombre que ahora usa el menú Comunicaciones): funciones nuevas según los menús de la persona (no correcciones). Se marcan como vistas en este navegador. */
export default function NewFeaturesCard({ access, seeAll, canOpen, onOpenView, onOpenHelp }: { access: HelpAccess; seeAll: boolean; canOpen: (t: HelpTarget) => boolean; onOpenView: (t: HelpTarget) => void; onOpenHelp: () => void }) {
  const [seen, setSeen] = useState<Set<string>>(readSeen)
  const items: HelpGuide[] = noveltiesFor(access, seeAll, seen, chileCivilDate(new Date()))
  if (items.length === 0) return null
  const mark = (ids: string[]) => { const next = new Set(seen); ids.forEach(id => next.add(id)); writeSeen(next); setSeen(next) }
  return <section className="privacy-card" aria-labelledby="novedades-titulo">
    <h3 id="novedades-titulo">Funciones nuevas <span className="count-badge">{items.length}</span></h3>
    <p>Lo último que se agregó a la plataforma y puede usar con su cargo.</p>
    {items.map(g => <article key={g.id}>
      <h4>{g.title}</h4>
      <p>{g.summary} <small>Disponible desde el {dateLabel(g.novelty!)}.</small></p>
      <div className="action-bar">
        {g.target && canOpen(g.target.view) && <button type="button" onClick={() => onOpenView(g.target!.view)}>{g.target.label}</button>}
        <button type="button" className="secondary" onClick={onOpenHelp}>Ver cómo se usa</button>
        <button type="button" className="secondary" onClick={() => mark([g.id])}>Marcar como ya visto</button>
      </div>
    </article>)}
    {items.length > 1 && <button type="button" className="secondary" onClick={() => mark(items.map(g => g.id))}>Marcar todo como ya visto</button>}
  </section>
}
