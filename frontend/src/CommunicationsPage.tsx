import { useState } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'
import type { DocumentApiClient } from './api/documentApi'
import AreaCollaboratorsSection from './AreaCollaborators'
import LibraryPage from './LibraryPage'
import ModuleHeading from './ModuleHeading'
import OrderNewsPage from './OrderNewsPage'

type Category = 'news' | 'magazine' | 'bulletin' | 'collaborators'
const readerCategories: Array<{ value: Category; label: string }> = [
  { value: 'news', label: 'Novedades' },
  { value: 'magazine', label: 'Revista Corporativa' },
  { value: 'bulletin', label: 'Boletines' },
]

/** Comunicaciones: un solo menú, con categorías adentro como la Biblioteca y encabezado editable. Lo gestiona solo
    el perfil Comunicaciones, que nombra a sus colaboradores; el Bibliotecario administra sus bibliotecas y aquí es un lector más. */
export default function CommunicationsPage({ api, documentApi, canManage, demoProfileKey, openNewsId = null }: {
  api: PmgmApiClient; documentApi: DocumentApiClient; canManage: boolean; demoProfileKey?: string; openNewsId?: string | null
}) {
  const categories = canManage ? [...readerCategories, { value: 'collaborators' as const, label: 'Colaboradores' }] : readerCategories
  const [category, setCategory] = useState<Category>('news')
  return <div className="library-page communications-page">
    <ModuleHeading api={api} refreshKey={demoProfileKey} module="comunicaciones" eyebrow="Gran Logia Mixta de Chile" title="Comunicaciones"
      fallbackText="Las Novedades de nuestra Orden, la Revista Corporativa y los Boletines mensuales." />
    <label className="library-category-select document-field"><span>Categoría</span>
      <select value={category} onChange={event => setCategory(event.target.value as Category)}>{categories.map(c => <option key={c.value} value={c.value}>{c.label}</option>)}</select></label>
    <nav className="library-category-rail" aria-label="Categorías de Comunicaciones">
      {categories.map(c => <button key={c.value} type="button" className={category === c.value ? 'active' : ''} aria-pressed={category === c.value} onClick={() => setCategory(c.value)}>{c.label}</button>)}
    </nav>
    {category === 'news'
      ? <OrderNewsPage api={api} openId={openNewsId} />
      : category === 'collaborators' ? <AreaCollaboratorsSection documentApi={documentApi} area="communications" title="Colaboradores de Comunicaciones" />
      : <LibraryPage key={category} editorial={category} api={api} documentApi={documentApi} editorRole={canManage ? 'communications' : null} demoProfileKey={demoProfileKey} />}
  </div>
}
