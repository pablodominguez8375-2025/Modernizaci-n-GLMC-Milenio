import type { SearchEntry } from './GlobalSearch'
import { visibleGuides, type HelpAccess } from './help/helpGuides'

/**
 * Buscador de funciones: convierte en resultados del buscador de arriba las guías paso a paso
 * que esta persona puede usar según su cargo (la misma regla de `visibleGuides`, sin mostrar nada de más).
 */
export function guideSearchEntries(access: HelpAccess, openGuide: (guideId: string) => void): SearchEntry[] {
  return visibleGuides(access).map(guide => ({
    id: `guide:${guide.id}`,
    label: guide.title,
    section: `Ayuda · ${guide.topic}`,
    icon: 'help' as const,
    keywords: `${guide.keywords ?? ''} ${guide.summary}`,
    onSelect: () => openGuide(guide.id),
  }))
}
