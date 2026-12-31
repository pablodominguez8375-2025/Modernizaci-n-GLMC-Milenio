import { useState } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'
import type { DocumentApiClient } from './api/documentApi'
import LibraryPage, { type LibraryEditorRole } from './LibraryPage'
import ModuleHeading from './ModuleHeading'
import OrderNewsPage from './OrderNewsPage'

type Category = 'magazine' | 'bulletin' | 'news'
const categories: Array<{ value: Category; label: string }> = [
  { value: 'magazine', label: 'Revista Corporativa' },
  { value: 'bulletin', label: 'Boletines' },
  { value: 'news', label: 'Novedades' },
]

/** Comunicaciones: un solo menú, con categorías adentro como la Biblioteca y encabezado editable por el perfil Comunicaciones. */
export default function CommunicationsPage({ api, documentApi, editorRole, canManageNews, demoProfileKey, openNewsId = null }: {
  api: PmgmApiClient; documentApi: DocumentApiClient; editorRole: LibraryEditorRole; canManageNews: boolean; demoProfileKey?: string; openNewsId?: string | null
}) {
  const [category, setCategory] = useState<Category>(openNewsId ? 'news' : 'magazine')
  return <div className="library-page communications-page">
    <ModuleHeading api={api} refreshKey={demoProfileKey} module="comunicaciones" eyebrow="Gran Logia Mixta de Chile" title="Comunicaciones"
      fallbackText="La Revista Corporativa, los Boletines mensuales y las Novedades de nuestra Orden." />
    <label className="library-category-select document-field"><span>Categoría</span>
      <select value={category} onChange={event => setCategory(event.target.value as Category)}>{categories.map(c => <option key={c.value} value={c.value}>{c.label}</option>)}</select></label>
    <nav className="library-category-rail" aria-label="Categorías de Comunicaciones">
      {categories.map(c => <button key={c.value} type="button" className={category === c.value ? 'active' : ''} aria-pressed={category === c.value} onClick={() => setCategory(c.value)}>{c.label}</button>)}
    </nav>
    {category === 'news'
      ? <OrderNewsPage api={api} canManage={canManageNews} openId={openNewsId} />
      : <LibraryPage key={category} editorial={category} api={api} documentApi={documentApi} editorRole={editorRole} demoProfileKey={demoProfileKey} />}
  </div>
}
