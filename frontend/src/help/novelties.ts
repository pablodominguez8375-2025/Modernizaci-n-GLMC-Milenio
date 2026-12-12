import { helpGuides, visibleGuides, type HelpAccess, type HelpGuide } from './helpGuides'

/** Novedades = funciones nuevas (nunca correcciones). Cada persona ve las de los menús que puede usar; administradores, Máster y superusuarios ven todas. */
export const NOVELTY_WINDOW_DAYS = 60

export function noveltiesFor(access: HelpAccess, seeAll: boolean, seen: ReadonlySet<string>, today: string, guides: HelpGuide[] = helpGuides): HelpGuide[] {
  const limit = new Date(`${today}T00:00:00Z`); limit.setUTCDate(limit.getUTCDate() - NOVELTY_WINDOW_DAYS)
  const from = limit.toISOString().slice(0, 10)
  const pool = guides.filter(g => g.novelty)
  const allowed = seeAll ? pool : visibleGuides(access, pool)
  return allowed.filter(g => !seen.has(g.id) && g.novelty! >= from && g.novelty! <= today).sort((a, b) => b.novelty!.localeCompare(a.novelty!))
}

const KEY = 'pmgm-novedades-vistas'
export function readSeen(): Set<string> {
  try { const raw = window.localStorage.getItem(KEY); const list = raw ? JSON.parse(raw) as unknown : []; return new Set(Array.isArray(list) ? list.filter((x): x is string => typeof x === 'string') : []) } catch { return new Set() }
}
export function writeSeen(seen: ReadonlySet<string>): void {
  try { window.localStorage.setItem(KEY, JSON.stringify([...seen])) } catch { /* sin almacenamiento: se vuelve a mostrar */ }
}
