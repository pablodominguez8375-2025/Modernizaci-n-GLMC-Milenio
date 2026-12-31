import ModuleHeading from './ModuleHeading'
import { DEWEY_CLASSES, deweyClassOf, deweyLabel } from './api/dewey'
import type { PmgmApiClient } from './api/pmgmApi'
import { useEffect, useMemo, useRef, useState } from 'react'
import InstitutionalIcon from './InstitutionalIcon'
import { libraryCoverMaxBytes, type DocumentApiClient, type EditorialType, type LibraryCatalogItem, type WorkPaperReview, type ManagedPublication, type LibraryFacetItem, type LibraryFacetsResponse } from './api/documentApi'
import './documents.css'
import './library-ppt-enhancement.css'
import LibraryMagazineEditorial from './LibraryMagazineEditorial'
import AreaCollaboratorsSection from './AreaCollaborators'
import LibraryManagedUpload from './LibraryManagedUpload'
import { demoCoverIds } from './api/libraryDemoMedia'
import { LibraryCardCover, PdfViewerDialog } from './LibraryCardParts'
import LibraryManagement, { type LibraryCategory, type LibrarySubmission } from './LibraryManagement'
import { DEMO_PROFILE_ROLES } from './libraryAudience'
import { childrenOf, countWithChildren, flattenTree, topLevel, topLevelOf } from './libraryCategoryTree'

const pageSizeDesktop = 12
const pageSizeMobile = 6
const narrowQuery = '(max-width: 40em)'
function useIsNarrow() {
  const [narrow, setNarrow] = useState(() => typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia(narrowQuery).matches)
  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return
    const query = window.matchMedia(narrowQuery)
    const onChange = () => setNarrow(query.matches)
    query.addEventListener('change', onChange)
    return () => query.removeEventListener('change', onChange)
  }, [])
  return narrow
}
const emptyFacets: LibraryFacetsResponse = { collections: [], documentTypes: [], degrees: [], topics: [], officialDocumentTypes: [] }
// Categorías que no se administran desde la tabla del Bibliotecario: documentos oficiales y videos (futuro).
const fixedCategories: LibraryCategory[] = [
  { value: 'official_document', label: 'Documentos Oficiales', base: true, active: true },
  { value: 'video', label: 'Videos', base: true, active: true, future: true },
]
const initialCategories: LibraryCategory[] = [
  { value: 'work_paper', label: 'Planchas de Trabajo', base: true, active: true },
  { value: 'book', label: 'Libros', base: true, active: true },
  { value: 'magazine', label: 'Revistas', base: true, active: true },
  { value: 'bulletin', label: 'Boletines', base: true, active: true },
  ...fixedCategories,
]

const builtInCategoryCodes = ['work_paper', 'book', 'magazine', 'bulletin', 'official_document', 'video']

/** Lo que publica Comunicaciones tiene su propio menú: la Revista Corporativa y los Boletines salen de la Biblioteca Virtual. */
const editorialSections: Record<EditorialType, { section: 'revista' | 'boletin'; title: string; text: string; search: string }> = {
  magazine: { section: 'revista', title: 'Revista Corporativa', text: 'La revista de nuestra Orden, Horizonte Masónico, en PDF y para todos los grados.', search: 'Título, tema, edición o descripción' },
  bulletin: { section: 'boletin', title: 'Boletines', text: 'El Boletín mensual con las actividades de nuestra Orden, en PDF y para todos los grados.', search: 'Título, mes o descripción' },
}

export type LibraryEditorRole = 'librarian' | 'communications' | null

/** Catálogo de publicaciones. Sin `editorial` es la Biblioteca Virtual; con `editorial` es la Revista Corporativa o los Boletines del menú Comunicaciones. */
export default function LibraryPage({ documentApi, editorRole = null, demoProfileKey, api, editorial }: { editorial?: EditorialType; documentApi: DocumentApiClient; editorRole?: LibraryEditorRole; demoProfileKey?: string; api?: PmgmApiClient }) {
  const editorialView = editorial ? editorialSections[editorial] : null
  const section = editorialView?.section ?? 'biblioteca'
  const viewerRoles = demoProfileKey ? DEMO_PROFILE_ROLES[demoProfileKey] ?? [] : []
  const pageSize = useIsNarrow() ? pageSizeMobile : pageSizeDesktop
  const [items, setItems] = useState<LibraryCatalogItem[]>([])
  const [facets, setFacets] = useState<LibraryFacetsResponse>(emptyFacets)
  const [query, setQuery] = useState('')
  const [documentType, setDocumentType] = useState('')
  const [degree, setDegree] = useState('')
  const [topic, setTopic] = useState('')
  const [deweyClass, setDeweyClass] = useState('')
  const [officialDocumentType, setOfficialDocumentType] = useState('')
  const [page, setPage] = useState(1)
  const [total, setTotal] = useState(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [downloadingId, setDownloadingId] = useState<string | null>(null)
  const [viewer, setViewer] = useState<{ item: LibraryCatalogItem; url: string } | null>(null)
  const [viewingId, setViewingId] = useState<string | null>(null)
  // Portadas cambiadas en esta sesión: `has` pisa lo que dijo el catálogo y `revision` fuerza a pedirla de nuevo.
  const [covers, setCovers] = useState<Record<string, { has: boolean; revision: number }>>({})
  const [categories, setCategories] = useState<LibraryCategory[]>(initialCategories)
  const [addedItems, setAddedItems] = useState<LibraryCatalogItem[]>([])
  const [submissions, setSubmissions] = useState<LibrarySubmission[]>([])
  const [notice, setNotice] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [reviews, setReviews] = useState<WorkPaperReview[]>([])
  const [reviewKey, setReviewKey] = useState(0)
  // Conteo de todo el catálogo: al administrar categorías, el Bibliotecario ve también cuántas revistas y boletines hay.
  const [allTypes, setAllTypes] = useState<LibraryFacetItem[]>([])
  const [managed, setManaged] = useState<ManagedPublication[]>([])
  const submissionsTouched = useRef(false)

  // Demostración: la misma regla de audiencia por cargo que aplica el servidor (en el sistema real se toma de la sesión).
  const viewerKey = viewerRoles.join(',')
  if (documentApi.useMocks) documentApi.setMockLibraryViewer(viewerRoles, editorRole === 'librarian')

  useEffect(() => {
    let active = true
    documentApi.listLibraryCategories()
      .then(response => { if (active) setCategories([...response.items.map(c => ({ value: c.value, label: c.label, parent: c.parent ?? null, audience: c.audience ?? null, base: c.base, active: c.active })), ...fixedCategories]) })
      .catch(() => { /* se conservan las categorías base si el servidor no responde */ })
    return () => { active = false }
  }, [documentApi, reloadKey, viewerKey, editorRole])

  async function categoryAction(run: () => Promise<unknown>, okMessage?: string) {
    try { await run(); setReloadKey(key => key + 1); if (okMessage) setNotice(okMessage) }
    catch (reason) { setNotice(toMessage(reason)) }
  }
  const categoryActions = {
    create: (label: string, parent?: string, audience?: string[]) => categoryAction(() => documentApi.createLibraryCategory(label, parent, audience), parent ? `Subcategoría «${label}» creada. Ya puede recibir documentos.` : `Categoría «${label}» creada. Ya puede recibir documentos.`),
    patch: (code: string, patch: { label?: string; active?: boolean; audience?: string[] }) => categoryAction(() => documentApi.updateLibraryCategory(code, patch), patch.audience ? 'Audiencia actualizada y registrada en auditoría.' : 'Categoría actualizada y registrada en auditoría.'),
    reorder: (codes: string[]) => categoryAction(() => documentApi.reorderLibraryCategories(codes)),
  }

  useEffect(() => {
    if (editorRole !== 'librarian' || editorial) { setReviews([]); return }
    let active = true
    documentApi.listWorkPaperReviews().then(list => { if (active) setReviews(list) }).catch(() => { if (active) setReviews([]) })
    return () => { active = false }
  }, [documentApi, editorRole, editorial, reviewKey])

  useEffect(() => {
    if (editorRole !== 'librarian' || editorial) { setManaged([]); return }
    let active = true
    documentApi.getLibraryFacets().then(all => { if (active) setAllTypes(all.documentTypes) }).catch(() => { if (active) setAllTypes([]) })
    documentApi.listManagedPublications().then(list => { if (active) setManaged(list) }).catch(() => { if (active) setManaged([]) })
    return () => { active = false }
  }, [documentApi, editorRole, editorial, reloadKey])

  const reviewActions = {
    approve: async (review: WorkPaperReview) => {
      try {
        await documentApi.approveWorkPaper(review.id)
        if (documentApi.useMocks) setAddedItems(current => [{ id: review.id, collectionId: demoCollectionId, title: review.title, documentType: 'work_paper', collectionName: 'Biblioteca Virtual', versionNumber: 1, contentType: 'application/pdf', sizeBytes: review.sizeBytes, publishedAtUtc: new Date().toISOString(), minimumDegreeRequired: review.degree, authorName: review.authorName, authorLodgeName: review.lodge, shortDescription: review.description }, ...current])
        setNotice(`«${review.title}» aprobada y publicada. Quedó registrado quién la aprobó.`); setReviewKey(k => k + 1); setReloadKey(k => k + 1)
      } catch (reason) { setNotice(toMessage(reason)) }
    },
    returnWith: async (review: WorkPaperReview, reason: string) => {
      try { await documentApi.returnWorkPaper(review.id, reason); setNotice(`«${review.title}» devuelta al Taller con el motivo indicado.`); setReviewKey(k => k + 1) }
      catch (failure) { setNotice(toMessage(failure)) }
    },
    download: async (review: WorkPaperReview) => {
      try {
        const blob = await documentApi.downloadWorkPaperForReview(review.id)
        const url = URL.createObjectURL(blob); const a = document.createElement('a'); a.href = url; a.download = review.fileName; a.rel = 'noopener'; document.body.appendChild(a); a.click(); a.remove(); URL.revokeObjectURL(url)
      } catch (reason) { setNotice(toMessage(reason)) }
    },
  }

  useEffect(() => {
    let active = true
    documentApi.getLibraryFacets(section)
      .then(response => { if (active) setFacets(response) })
      .catch(reason => { if (active) setError(toMessage(reason)) })
    return () => { active = false }
  }, [documentApi, reloadKey, section])

  useEffect(() => {
    let active = true
    const timer = window.setTimeout(() => {
      setLoading(true)
      setError(null)
      documentApi.searchLibrary({
        section,
        q: query || undefined,
        documentType: documentType || undefined,
        degree: degree ? Number(degree) : undefined,
        topic: topic || undefined,
        deweyClass: deweyClass || undefined,
        officialDocumentType: officialDocumentType || undefined,
        page,
        pageSize,
      })
        .then(response => {
          if (!active) return
          setItems(response.items)
          setTotal(response.total)
        })
        .catch(reason => { if (active) setError(toMessage(reason)) })
        .finally(() => { if (active) setLoading(false) })
    }, query ? 250 : 0)

    return () => { active = false; window.clearTimeout(timer) }
  }, [degree, deweyClass, documentApi, documentType, officialDocumentType, page, pageSize, query, reloadKey, section, topic])

  const demoCollectionId = facets.collections[0]?.value ?? items[0]?.collectionId ?? 'demo-library'
  const baseDemoCatalog = useMemo(() => documentApi.useMocks ? createDemoShowcaseCatalog(demoCollectionId) : [], [demoCollectionId, documentApi.useMocks])
  // Demostración: las publicaciones de una categoría que el perfil no puede ver (audiencia por cargo) no aparecen ni cuentan.
  const fullDemoCatalog = useMemo(() => [...addedItems, ...baseDemoCatalog].filter(item => {
    if (!documentApi.useMocks) return true
    const kind = canonicalCatalogType(item.documentType)
    return builtInCategoryCodes.includes(kind) || categories.some(c => c.value === kind)
  }), [addedItems, baseDemoCatalog, categories, documentApi.useMocks])
  const sectionOf = (code: string) => { const top = canonicalCatalogType(topLevelOf(categories, code)); return top === 'magazine' ? 'revista' : top === 'bulletin' ? 'boletin' : 'biblioteca' }
  const demoCatalog = fullDemoCatalog.filter(item => sectionOf(canonicalCatalogType(item.documentType)) === section)
  const submissionsSeed = useMemo(() => documentApi.useMocks ? createDemoSubmissions(demoCollectionId) : [], [demoCollectionId, documentApi.useMocks])
  const allSubmissions = submissions.length || submissionsTouched.current ? submissions : submissionsSeed
  const visibleItems = documentApi.useMocks
    ? filterDemoCatalog(demoCatalog, { deweyClass, query, documentType, documentTypes: documentType ? [documentType, ...childrenOf(categories, documentType).map(c => c.value)] : [], degree, topic, officialDocumentType })
    : items
  const visibleTotal = documentApi.useMocks ? visibleItems.length : total
  const categoryTotal = documentApi.useMocks ? demoCatalog.length : (facets.documentTypes.reduce((sum, item) => sum + item.count, 0) || total)
  const categoryCounts = documentApi.useMocks ? buildCategoryCounts(demoCatalog) : buildCategoryCountsFromFacets(facets.documentTypes)
  const topicFacets = documentApi.useMocks ? buildTopicFacets(demoCatalog) : facets.topics
  const officialTypeFacets = documentApi.useMocks ? buildOfficialTypeFacets(demoCatalog) : facets.officialDocumentTypes
  const pageCount = Math.max(1, Math.ceil(visibleTotal / pageSize))
  // En la demostración el catálogo viene completo: se corta en páginas igual que con el servidor real.
  const pageItems = documentApi.useMocks ? visibleItems.slice((page - 1) * pageSize, page * pageSize) : visibleItems
  const activeCategories = categories.filter(category => sectionOf(category.value) === section && category.active && (!category.parent || categories.some(parent => parent.value === category.parent && parent.active)))
  const railCategories = topLevel(activeCategories)
  const managementCounts = editorial ? categoryCounts : documentApi.useMocks ? buildCategoryCounts(fullDemoCatalog) : buildCategoryCountsFromFacets(allTypes)
  const selectedTop = editorial ?? (documentType ? topLevelOf(activeCategories, documentType) : '')
  const subcategories = selectedTop ? childrenOf(activeCategories, selectedTop) : []
  const countOf = (code: string) => countWithChildren(activeCategories, categoryCounts, code)
  const showingFutureVideos = documentType === 'video' && (categoryCounts.video ?? 0) === 0

  async function download(item: LibraryCatalogItem) {
    setDownloadingId(item.id)
    setError(null)
    try {
      const blob = await documentApi.downloadLibraryDocument(item.id)
      const objectUrl = URL.createObjectURL(blob)
      const anchor = document.createElement('a')
      anchor.href = objectUrl
      anchor.download = downloadName(item)
      anchor.rel = 'noopener'
      document.body.appendChild(anchor)
      anchor.click()
      anchor.remove()
      URL.revokeObjectURL(objectUrl)
    } catch (reason) {
      setError(toMessage(reason))
    } finally {
      setDownloadingId(null)
    }
  }

  async function view(item: LibraryCatalogItem) {
    setViewingId(item.id)
    setError(null)
    try {
      const blob = await documentApi.viewLibraryDocument(item.id)
      setViewer(current => { if (current) URL.revokeObjectURL(current.url); return { item, url: URL.createObjectURL(blob) } })
    } catch (reason) {
      setError(toMessage(reason))
    } finally {
      setViewingId(null)
    }
  }

  function closeViewer() { setViewer(current => { if (current) URL.revokeObjectURL(current.url); return null }) }

  async function changeCover(item: LibraryCatalogItem, file: File | null) {
    if (!file) return
    setError(null)
    if (file.type !== 'image/png' && file.type !== 'image/jpeg') { setError('La portada debe ser una imagen PNG o JPG.'); return }
    if (file.size > libraryCoverMaxBytes) { setError('La portada no puede superar 2 MB.'); return }
    try {
      await documentApi.setLibraryCover(item.id, file)
      setCovers(current => ({ ...current, [item.id]: { has: true, revision: (current[item.id]?.revision ?? 0) + 1 } }))
      setNotice(`Portada de «${item.title}» actualizada.`)
    } catch (reason) { setError(toMessage(reason)) }
  }

  async function removeCover(item: LibraryCatalogItem) {
    setError(null)
    try {
      await documentApi.removeLibraryCover(item.id)
      setCovers(current => ({ ...current, [item.id]: { has: false, revision: (current[item.id]?.revision ?? 0) + 1 } }))
      setNotice(`Portada de «${item.title}» quitada.`)
    } catch (reason) { setError(toMessage(reason)) }
  }

  function selectCategory(value: string) {
    setDocumentType(value)
    setOfficialDocumentType('')
    setPage(1)
  }

  return <div className="library-page">
    {editorialView ? <section className="page-heading"><div><p className="eyebrow">Comunicaciones</p><h1>{editorialView.title}</h1><p>{editorialView.text}</p></div>
      <span className="count-badge">{loading && !documentApi.useMocks ? 'cargando…' : publicationCountLabel(visibleTotal)}</span></section>
    : <ModuleHeading api={api} refreshKey={demoProfileKey} module="biblioteca-virtual" eyebrow="Conocimiento institucional" title="Biblioteca Virtual"
      fallbackText="Planchas de Trabajo, libros y documentos oficiales catalogados para encontrar el material autorizado con mayor precisión."
      badge={<span className="count-badge">{loading && !documentApi.useMocks ? 'cargando…' : publicationCountLabel(visibleTotal)}</span>} />}

    {error && <div className="error-banner" role="alert"><strong>No fue posible completar la consulta.</strong><span>{error}</span></div>}

    {editorRole === 'librarian' && !editorial && <AreaCollaboratorsSection documentApi={documentApi} area="library" title="Colaboradores de Biblioteca" />}
    {editorRole === 'communications' && editorial && <AreaCollaboratorsSection documentApi={documentApi} area="communications" title="Colaboradores de Comunicaciones" />}
    {editorial && <LibraryMagazineEditorial only={editorial} key={editorial} documentApi={documentApi} editorRole={editorRole} onChanged={() => setReloadKey(value => value + 1)} />}
    {editorRole && (editorial ? documentApi.useMocks : editorRole === 'librarian') && <>
      {notice && <p className="library-admin-notice" role="status">{notice}</p>}
      <LibraryManagement mode={editorial ? 'communications' : 'librarian'} only={editorial} categories={categories} categoryActions={categoryActions} counts={managementCounts} submissions={allSubmissions} collectionId={demoCollectionId} notify={setNotice}
        reviews={reviews} reviewActions={reviewActions} uploadEnabled={documentApi.useMocks && Boolean(editorial)}
        extraActions={!editorial ? <LibraryManagedUpload api={documentApi} categories={categories.filter(c => sectionOf(c.value) === 'biblioteca')} drafts={managed} notify={setNotice} onChanged={() => setReloadKey(k => k + 1)} onPublished={item => { if (documentApi.useMocks) setAddedItems(current => [{ id: item.id, collectionId: demoCollectionId, title: item.title, documentType: item.categoryCode, collectionName: 'Biblioteca Virtual', versionNumber: 1, contentType: 'application/pdf', sizeBytes: 1_200_000, publishedAtUtc: new Date().toISOString(), minimumDegreeRequired: item.degree, authorName: item.author, topic: item.topic, edition: item.edition, abstractText: item.description, shortDescription: item.description }, ...current]) }} /> : undefined}
        onSubmission={next => { submissionsTouched.current = true; setSubmissions(next) }}
        onPublish={item => setAddedItems(current => [item, ...current])} />
    </>}

    <section className="panel library-panel">
      {!editorial && <><label className="library-category-select document-field">
        <span>Categoría</span>
        <select value={documentType} onChange={event => selectCategory(event.target.value)}>
          <option value="">Todos ({categoryTotal})</option>
          {flattenTree(activeCategories).map(category => <option key={category.value} value={category.value}>{category.parent ? '— ' : ''}{category.label}{category.future ? ' · futuro' : ''} ({category.parent ? (categoryCounts[category.value] ?? 0) : countOf(category.value)})</option>)}
        </select>
      </label>
      <nav className="library-category-rail" aria-label="Categorías de Biblioteca Virtual">
        <button type="button" className={documentType === '' ? 'active' : ''} aria-pressed={documentType === ''} onClick={() => selectCategory('')}>Todos <span>{categoryTotal}</span></button>
        {railCategories.map(category => <button key={category.value} type="button" className={`${selectedTop === category.value ? 'active' : ''} ${category.future ? 'future' : ''}`} aria-pressed={selectedTop === category.value} onClick={() => selectCategory(category.value)}>
          {category.label}{category.future ? ' · futuro' : ''} <span>{countOf(category.value)}</span>
        </button>)}
      </nav></>}
      {subcategories.length > 0 && <nav className="library-category-rail library-subcategory-rail" aria-label={`Subcategorías de ${activeCategories.find(c => c.value === selectedTop)?.label ?? ''}`}>
        <button type="button" className={documentType === (editorial ? '' : selectedTop) ? 'active' : ''} aria-pressed={documentType === (editorial ? '' : selectedTop)} onClick={() => selectCategory(editorial ? '' : selectedTop)}>Todas <span>{countOf(selectedTop)}</span></button>
        {subcategories.map(category => <button key={category.value} type="button" className={documentType === category.value ? 'active' : ''} aria-pressed={documentType === category.value} onClick={() => selectCategory(category.value)}>{category.label} <span>{categoryCounts[category.value] ?? 0}</span></button>)}
      </nav>}

      {!editorial && <div className="library-access-band">
        <span className="library-access-band-icon" aria-hidden="true"><InstitutionalIcon name="shield" size={20} /></span>
        <div><strong>Catálogo protegido por grado</strong><span>Primero se aplica su grado institucional: 1° ve 1°; 2° ve 1° y 2°; 3° ve 1°, 2° y 3°. El contenido General autorizado también puede estar disponible.</span></div>
      </div>}

      <div className="library-toolbar">
        <label className="search-field">
          <span>{editorialView ? `Buscar en ${editorialView.title}` : 'Buscar en Biblioteca'}</span>
          <input type="search" value={query} onChange={event => { setQuery(event.target.value); setPage(1) }} placeholder={editorialView?.search ?? 'Título, autor, Taller, tema, descripción o tipo documental'} />
        </label>
        <div className="library-filters library-catalog-filters">
          {!editorial && <label className="document-field"><span>Grado</span><select value={degree} onChange={event => { setDegree(event.target.value); setPage(1) }}><option value="">Todos los habilitados</option><option value="1">1° grado</option><option value="2">2° grado</option><option value="3">3° grado</option></select></label>}
          {editorial !== 'bulletin' && <label className="document-field"><span>{editorial === 'magazine' ? 'Tema de la edición' : 'Tema del libro'}</span><select value={topic} onChange={event => { setTopic(event.target.value); setPage(1) }}><option value="">Todos</option>{topicFacets.map(item => <option key={item.value} value={item.value}>{item.label} ({item.count})</option>)}</select></label>}
          {!editorial && (documentType === 'book' || documentType === '') && <label className="document-field"><span>Clase Dewey</span><select value={deweyClass} onChange={event => { setDeweyClass(event.target.value); setPage(1) }}><option value="">Todas las clases</option>{DEWEY_CLASSES.map(c => <option key={c.code} value={c.code}>{c.code} · {c.name}</option>)}</select></label>}
          {documentType === 'official_document' && <label className="document-field"><span>Tipo oficial</span><select value={officialDocumentType} onChange={event => { setOfficialDocumentType(event.target.value); setPage(1) }}><option value="">Todos</option>{officialTypeFacets.map(item => <option key={item.value} value={item.value}>{item.label} ({item.count})</option>)}</select></label>}
        </div>
      </div>

      {showingFutureVideos ? <div className="library-future-state">
        <span className="library-future-icon" aria-hidden="true"><InstitutionalIcon name="library" size={26} /></span>
        <div><strong>Videos · preparado para una versión futura</strong><p>La categoría y el modelo de catálogo quedan previstos, pero este candidato no habilita todavía reproducción ni publicaciones audiovisuales.</p></div>
      </div> : loading && !documentApi.useMocks ? <div className="loading-rows"><span /><span /><span /></div> : visibleItems.length === 0 ? <div className="empty-state"><strong>No hay publicaciones visibles.</strong><p>{editorial ? 'Cuando se publique un número nuevo aparecerá aquí.' : 'Pruebe otros filtros. La Biblioteca solo muestra material publicado y autorizado para su cuenta y grado.'}</p></div> : <div className="document-library-grid">{pageItems.map(item => <LibraryCard key={item.id} item={item} api={documentApi} downloading={downloadingId === item.id} viewing={viewingId === item.id} hasCover={covers[item.id]?.has ?? (item.hasCover === true || (documentApi.useMocks && demoCoverIds.has(item.id)))} coverRevision={covers[item.id]?.revision ?? 0} canEditCover={canEditCoverFor(editorRole, item)} onDownload={() => download(item)} onView={() => view(item)} onCover={file => changeCover(item, file)} onRemoveCover={() => removeCover(item)} />)}</div>}

      {!loading && visibleTotal > pageSize && <nav className="library-pagination" aria-label={editorialView ? `Páginas de ${editorialView.title}` : 'Paginación de Biblioteca'}>
        <button className="document-secondary" type="button" disabled={page <= 1} onClick={() => setPage(value => Math.max(1, value - 1))}>Anterior</button>
        <span>Página {page} de {pageCount}</span>
        <button className="document-secondary" type="button" disabled={page >= pageCount} onClick={() => setPage(value => Math.min(pageCount, value + 1))}>Siguiente</button>
      </nav>}
    </section>

    {viewer && <PdfViewerDialog title={viewer.item.title} url={viewer.url} onClose={closeViewer} onDownload={() => download(viewer.item)} />}
    {!editorial && <section className="document-info-strip"><strong>Acceso controlado</strong><span>La búsqueda consulta sólo publicaciones autorizadas. Las planchas usan descripción corta; los libros usan abstract; las descargas quedan registradas.</span></section>}
  </div>
}

function canEditCoverFor(editorRole: LibraryEditorRole, item: LibraryCatalogItem) {
  if (editorRole === 'librarian') return true
  const kind = canonicalCatalogType(item.documentType)
  return editorRole === 'communications' && (kind === 'magazine' || kind === 'bulletin')
}

function LibraryCard({ item, api, downloading, viewing, hasCover, coverRevision, canEditCover, onDownload, onView, onCover, onRemoveCover }: {
  item: LibraryCatalogItem; api: DocumentApiClient; downloading: boolean; viewing: boolean; hasCover: boolean; coverRevision: number; canEditCover: boolean
  onDownload: () => void; onView: () => void; onCover: (file: File | null) => void; onRemoveCover: () => void
}) {
  const kind = canonicalCatalogType(item.documentType)
  const label = typeLabel(kind)
  return <article className={`library-card library-card-${typeTone(kind)}`}>
    <LibraryCardCover api={api} documentId={item.id} hasCover={hasCover} revision={coverRevision}><div className="library-icon"><InstitutionalIcon name="library" size={24} /></div><small>{label}</small></LibraryCardCover>
    <div className="library-card-title"><span className="document-chip">{label}</span><h3>{item.title}</h3></div>

    {kind === 'work_paper' && <>
      <dl className="library-catalog-meta">
        <Meta label="Hermano autor" value={item.authorName} />
        <Meta label="Taller" value={item.authorLodgeName} />
        <Meta label="Fecha" value={formatCatalogDate(item.documentDate)} />
        <Meta label="Grado" value={degreeLabel(item.minimumDegreeRequired)} />
      </dl>
      <CatalogText label="Descripción corta" value={item.shortDescription} />
    </>}

    {kind === 'book' && <>
      <dl className="library-catalog-meta">
        <Meta label="Autor" value={item.authorName} />
        <Meta label="Tema" value={item.topic} />
        <Meta label="Edición" value={item.edition} />
        <Meta label="Clasificación Dewey" value={deweyLabel(item.deweyNumber) || null} />
        <Meta label="Grado" value={degreeLabel(item.minimumDegreeRequired)} />
      </dl>
      <CatalogText label="Abstract" value={item.abstractText} />
    </>}

    {kind === 'magazine' && <>
      <dl className="library-catalog-meta">
        <Meta label="Edición" value={item.edition} />
        <Meta label="Fecha" value={formatCatalogDate(item.documentDate)} />
        <Meta label="Tema principal" value={item.topic} />
        <Meta label="Grado" value={degreeLabel(item.minimumDegreeRequired)} />
      </dl>
      <CatalogText label="En este número" value={item.abstractText} />
    </>}

    {kind === 'bulletin' && <>
      <dl className="library-catalog-meta">
        <Meta label="Mes" value={formatCatalogPeriod(item.documentDate)} />
        <Meta label="Grado" value={degreeLabel(item.minimumDegreeRequired)} />
      </dl>
      <CatalogText label={`Resumen del mes · ${item.authorName ?? 'Comunicaciones'}`} value={item.shortDescription ?? item.abstractText} />
    </>}

    {kind === 'official_document' && <dl className="library-catalog-meta">
      <Meta label="Tipo documental" value={item.officialDocumentType ?? 'Documento oficial'} />
      <Meta label="Grado" value={degreeLabel(item.minimumDegreeRequired)} />
      <Meta label="Fecha" value={formatCatalogDate(item.documentDate)} />
      <Meta label="Versión" value={`v${item.versionNumber}`} />
    </dl>}

    {!['work_paper', 'book', 'magazine', 'bulletin', 'official_document'].includes(kind) && <dl className="library-catalog-meta"><Meta label="Colección" value={item.collectionName} /><Meta label="Grado" value={degreeLabel(item.minimumDegreeRequired)} /></dl>}

    <div className="library-file-meta"><span>{contentTypeLabel(item.contentType)}</span><span>{formatBytes(item.sizeBytes)}</span><span>Publicado {formatChile(item.publishedAtUtc)}</span></div>
    <div className="library-card-action">
      {item.contentType === 'application/pdf' && <button type="button" className="document-secondary compact" disabled={viewing} onClick={onView}>{viewing ? 'Abriendo…' : 'Ver'}</button>}
      <button type="button" className="document-primary compact" disabled={downloading} onClick={onDownload}>{downloading ? 'Preparando…' : 'Descargar'}</button>
    </div>
    {canEditCover && <div className="library-card-editor">
      <label className="document-secondary compact" style={{ cursor: 'pointer' }}>{hasCover ? 'Cambiar portada' : 'Elegir portada'}
        <input type="file" accept="image/png,image/jpeg" aria-label={`Elegir portada de ${item.title}`} onChange={event => { onCover(event.target.files?.[0] ?? null); event.target.value = '' }} />
      </label>
      {hasCover && <button type="button" className="document-secondary compact" onClick={onRemoveCover}>Quitar portada</button>}
    </div>}
  </article>
}

function Meta({ label, value }: { label: string; value?: string | null }) {
  return <div><dt>{label}</dt><dd>{value || '—'}</dd></div>
}

function CatalogText({ label, value }: { label: string; value?: string | null }) {
  return <div className="library-catalog-text"><strong>{label}</strong><p>{value || 'Sin información catalogada.'}</p></div>
}

const documentTypeLabels: Record<string, string> = {
  work_paper: 'Plancha de Trabajo',
  book: 'Libro',
  magazine: 'Revista',
  bulletin: 'Boletín',
  official_document: 'Documento Oficial',
  video: 'Video',
}

function typeLabel(value: string) { return documentTypeLabels[canonicalCatalogType(value)] ?? value.replaceAll('_', ' ').replace(/\b\w/g, letter => letter.toUpperCase()) }
function typeTone(value: string) {
  const kind = canonicalCatalogType(value)
  if (kind === 'work_paper') return 'work'
  if (kind === 'book') return 'books'
  if (kind === 'magazine' || kind === 'bulletin') return 'magazine'
  if (kind === 'official_document') return 'official'
  if (kind === 'video') return 'video'
  return 'general'
}

function canonicalCatalogType(value: string) {
  const normalized = normalizeSearch(value).replace(/\s+/g, '_')
  if (['work_paper', 'working_paper', 'plancha', 'plancha_de_trabajo'].includes(normalized)) return 'work_paper'
  if (['book', 'books', 'libro', 'libros'].includes(normalized)) return 'book'
  if (['official_document', 'documento_oficial', 'regulation', 'reglamento', 'constitution', 'constitucion', 'ritual'].includes(normalized)) return 'official_document'
  if (['magazine', 'magazines', 'revista', 'revistas'].includes(normalized)) return 'magazine'
  if (['bulletin', 'bulletins', 'boletin', 'boletines'].includes(normalized)) return 'bulletin'
  if (['video', 'videos'].includes(normalized)) return 'video'
  return normalized
}

function createDemoShowcaseCatalog(collectionId: string): LibraryCatalogItem[] {
  const collectionName = 'Biblioteca Virtual'
  return [
    { id: 'demo-work-1', collectionId, title: 'La piedra bruta y el trabajo interior', documentType: 'work_paper', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 366000, publishedAtUtc: '2026-09-10T15:00:00Z', minimumDegreeRequired: 1, authorName: 'Hno. Andrés Pérez', authorLodgeName: 'R∴L∴S∴ Aurora N° 12', documentDate: '2026-08-21', shortDescription: 'Reflexión breve sobre el trabajo interior del Aprendiz y el simbolismo de la piedra bruta.' },
    { id: 'demo-work-2', collectionId, title: 'Las herramientas del Compañero', documentType: 'work_paper', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 418000, publishedAtUtc: '2026-09-09T15:00:00Z', minimumDegreeRequired: 2, authorName: 'Hno. Martín Silva', authorLodgeName: 'R∴L∴S∴ Libertad N° 23', documentDate: '2026-07-18', shortDescription: 'Síntesis sobre las herramientas simbólicas y su aplicación al progreso del Compañero.' },
    { id: 'demo-work-3', collectionId, title: 'La responsabilidad del Maestro', documentType: 'work_paper', collectionName, versionNumber: 2, contentType: 'application/pdf', sizeBytes: 501000, publishedAtUtc: '2026-09-08T15:00:00Z', minimumDegreeRequired: 3, authorName: 'Hno. Felipe Rojas', authorLodgeName: 'R∴L∴S∴ Igualdad N° 31', documentDate: '2026-06-12', shortDescription: 'Consideraciones sobre liderazgo, transmisión y responsabilidad masónica en el Tercer Grado.' },
    { id: 'demo-book-1', collectionId, title: 'Historia de la masonería simbólica en Chile', documentType: 'book', collectionName, versionNumber: 2, contentType: 'application/pdf', sizeBytes: 2485000, publishedAtUtc: '2026-09-07T15:00:00Z', minimumDegreeRequired: 1, authorName: 'Autor demostrativo', topic: 'Historia masónica', edition: '2ª edición', deweyNumber: '366.1', abstractText: 'Síntesis histórica demostrativa sobre el desarrollo de la masonería simbólica, sus instituciones y principales procesos en Chile.' },
    { id: 'demo-book-2', collectionId, title: 'Símbolos y alegorías del oficio', documentType: 'book', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 1812000, publishedAtUtc: '2026-09-06T15:00:00Z', minimumDegreeRequired: 2, authorName: 'Autora demostrativa', topic: 'Simbolismo', edition: '1ª edición', deweyNumber: '366.12', abstractText: 'Estudio introductorio demostrativo sobre símbolos, alegorías y herramientas presentes en la formación masónica.' },
    { id: 'demo-book-3', collectionId, title: 'Ética, virtud y construcción personal', documentType: 'book', collectionName, versionNumber: 3, contentType: 'application/pdf', sizeBytes: 1940000, publishedAtUtc: '2026-09-05T15:00:00Z', minimumDegreeRequired: null, authorName: 'Autor demostrativo', topic: 'Filosofía y ética', edition: '3ª edición', deweyNumber: '170', abstractText: 'Texto demostrativo orientado al estudio de la virtud, la ética y el perfeccionamiento personal desde una perspectiva humanista.' },
    { id: 'demo-magazine-1', collectionId, title: 'Horizonte Masónico · N° 3', documentType: 'magazine', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 5210000, publishedAtUtc: '2026-09-10T15:00:00Z', minimumDegreeRequired: null, documentDate: '2026-09-01', topic: 'Septiembre 2026', edition: 'N° 3', abstractText: 'Crónica de las actividades del mes, entrevistas a Talleres y artículo central de la edición.' },
    { id: 'demo-magazine-2', collectionId, title: 'Horizonte Masónico · N° 2', documentType: 'magazine', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 4870000, publishedAtUtc: '2026-08-10T15:00:00Z', minimumDegreeRequired: null, documentDate: '2026-08-01', topic: 'Agosto 2026', edition: 'N° 2', abstractText: 'Reportaje sobre la labor solidaria de los Talleres y columna de opinión de la Gran Maestra.' },
    { id: 'demo-magazine-3', collectionId, title: 'Horizonte Masónico · N° 1', documentType: 'magazine', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 4390000, publishedAtUtc: '2026-07-10T15:00:00Z', minimumDegreeRequired: null, documentDate: '2026-07-01', topic: 'Julio 2026', edition: 'N° 1', abstractText: 'Primera edición de la revista interna: presentación, historia breve de la Gran Logia y agenda del semestre.' },
    { id: 'demo-bulletin-2', collectionId, title: 'Boletín de la Orden · Septiembre 2026', documentType: 'bulletin', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 640000, publishedAtUtc: '2026-10-03T15:00:00Z', minimumDegreeRequired: null, authorName: 'Comunicaciones', documentDate: '2026-09-01', shortDescription: 'Resumen de las actividades de la Orden en septiembre: tenidas magnas, iniciaciones y labor solidaria de los Talleres.' },
    { id: 'demo-bulletin-1', collectionId, title: 'Boletín de la Orden · Agosto 2026', documentType: 'bulletin', collectionName, versionNumber: 1, contentType: 'application/pdf', sizeBytes: 590000, publishedAtUtc: '2026-09-03T15:00:00Z', minimumDegreeRequired: null, authorName: 'Comunicaciones', documentDate: '2026-08-01', shortDescription: 'Resumen de agosto: agenda institucional, visitas de la Gran Maestra y actividades culturales.' },
    { id: 'demo-official-1', collectionId, title: 'Constitución de la Gran Logia Mixta', documentType: 'official_document', collectionName, versionNumber: 4, contentType: 'application/pdf', sizeBytes: 920000, publishedAtUtc: '2026-09-04T15:00:00Z', minimumDegreeRequired: null, documentDate: '2026-01-01', officialDocumentType: 'Constitución' },
    { id: 'demo-official-2', collectionId, title: 'Reglamento General', documentType: 'official_document', collectionName, versionNumber: 5, contentType: 'application/pdf', sizeBytes: 780000, publishedAtUtc: '2026-09-03T15:00:00Z', minimumDegreeRequired: 1, documentDate: '2026-02-10', officialDocumentType: 'Reglamento' },
    { id: 'demo-official-3', collectionId, title: 'Ritual de Segundo Grado', documentType: 'official_document', collectionName, versionNumber: 3, contentType: 'application/pdf', sizeBytes: 1120000, publishedAtUtc: '2026-09-02T15:00:00Z', minimumDegreeRequired: 2, documentDate: '2026-03-15', officialDocumentType: 'Ritual' },
  ]
}

function createDemoSubmissions(_collectionId: string): LibrarySubmission[] {
  // Las planchas de los Talleres ya no son un borrador local: vienen del servidor (revisión del Bibliotecario).
  return []
}

function filterDemoCatalog(items: LibraryCatalogItem[], filters: { deweyClass: string; query: string; documentType: string; documentTypes: string[]; degree: string; topic: string; officialDocumentType: string }) {
  const normalizedQuery = normalizeSearch(filters.query)
  return items.filter(item => {
    if (filters.documentType && !filters.documentTypes.some(code => canonicalCatalogType(item.documentType) === canonicalCatalogType(code))) return false
    if (filters.degree && item.minimumDegreeRequired !== Number(filters.degree)) return false
    if (filters.topic && normalizeSearch(item.topic ?? '') !== normalizeSearch(filters.topic)) return false
    if (filters.deweyClass && deweyClassOf(item.deweyNumber) !== filters.deweyClass) return false
    if (filters.officialDocumentType && normalizeSearch(item.officialDocumentType ?? '') !== normalizeSearch(filters.officialDocumentType)) return false
    if (!normalizedQuery) return true
    const searchable = [item.title, item.authorName, item.authorLodgeName, item.topic, item.edition, item.shortDescription, item.abstractText, item.officialDocumentType, item.collectionName].filter(Boolean).join(' ')
    return normalizeSearch(searchable).includes(normalizedQuery)
  })
}

function buildCategoryCounts(items: LibraryCatalogItem[]) {
  const result: Record<string, number> = { work_paper: 0, book: 0, magazine: 0, bulletin: 0, official_document: 0, video: 0 }
  for (const item of items) {
    const kind = canonicalCatalogType(item.documentType)
    result[kind] = (result[kind] ?? 0) + 1
  }
  return result
}

function buildCategoryCountsFromFacets(items: LibraryFacetItem[]) {
  const result: Record<string, number> = { work_paper: 0, book: 0, magazine: 0, bulletin: 0, official_document: 0, video: 0 }
  for (const item of items) {
    const kind = canonicalCatalogType(item.value)
    result[kind] = (result[kind] ?? 0) + item.count
  }
  return result
}

function buildTopicFacets(items: LibraryCatalogItem[]): LibraryFacetItem[] { return buildStringFacet(items.map(item => item.topic)) }
function buildOfficialTypeFacets(items: LibraryCatalogItem[]): LibraryFacetItem[] { return buildStringFacet(items.map(item => item.officialDocumentType)) }
function buildStringFacet(values: Array<string | null | undefined>): LibraryFacetItem[] {
  const counts = new Map<string, number>()
  for (const value of values) if (value) counts.set(value, (counts.get(value) ?? 0) + 1)
  return [...counts.entries()].map(([value, count]) => ({ value, label: value, count })).sort((a, b) => a.label.localeCompare(b.label, 'es'))
}

function normalizeSearch(value: string) { return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim() }
function degreeLabel(value?: number | null) { return value ? `${value}° grado` : 'General' }
function formatCatalogPeriod(value?: string | null) {
  if (!value) return '—'
  const date = new Date(`${value}T12:00:00-03:00`)
  const month = new Intl.DateTimeFormat('es-CL', { month: 'short', timeZone: 'America/Santiago' }).format(date).replace('.', '')
  return `${month.charAt(0).toUpperCase()}${month.slice(1)} ${date.getFullYear()}`
}
function formatCatalogDate(value?: string | null) { if (!value) return '—'; return new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: 'America/Santiago' }).format(new Date(`${value}T12:00:00-03:00`)) }
function publicationCountLabel(total: number) { return `${total} ${total === 1 ? 'publicación' : 'publicaciones'}` }
function contentTypeLabel(value: string) { return value === 'application/pdf' ? 'PDF' : value.includes('wordprocessingml') ? 'Word' : value.includes('spreadsheetml') ? 'Excel' : value.includes('presentationml') ? 'PowerPoint' : value.split('/').at(-1)?.toUpperCase() ?? value }
function formatBytes(value: number) { if (value < 1024) return `${value} B`; if (value < 1024 * 1024) return `${(value / 1024).toFixed(1)} KB`; return `${(value / 1024 / 1024).toFixed(1)} MB` }
function formatChile(value: string) { return new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: 'America/Santiago' }).format(new Date(value)) }
function downloadName(item: LibraryCatalogItem) { const base = item.title.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-zA-Z0-9._ -]+/g, '').trim().replace(/\s+/g, '-').slice(0, 90) || 'documento'; return `${base}.${extensionFor(item.contentType)}` }
function extensionFor(contentType: string) { if (contentType === 'application/pdf') return 'pdf'; if (contentType === 'image/png') return 'png'; if (contentType === 'image/jpeg') return 'jpg'; if (contentType.includes('wordprocessingml')) return 'docx'; if (contentType.includes('spreadsheetml')) return 'xlsx'; if (contentType.includes('presentationml')) return 'pptx'; if (contentType === 'text/csv') return 'csv'; if (contentType === 'text/markdown') return 'md'; return 'txt' }
function toMessage(reason: unknown) { return reason instanceof Error ? reason.message : 'No fue posible completar la operación.' }
