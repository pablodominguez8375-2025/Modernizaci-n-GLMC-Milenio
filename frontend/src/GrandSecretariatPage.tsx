import { type FormEvent, useEffect, useMemo, useState } from 'react'
import {
  type GrandSecretariatCeremonyQueueItem,
  type GrandSecretariatTenidaItem,
  type InstitutionalSpace,
  type OrganizationOption,
  type PmgmApiClient,
  type SecretariatDocument,
  type SpaceAvailabilityResponse,
} from './api/pmgmApi'
import './secretariat.css'
import { GrandSpaceRequests, GrandSpaceReservations } from './SpaceRequestPanels'
import { ceremonyTypeLabel } from './ceremonyTypes'
import { countLabel, organizationDisplayName } from './displayFormat'
import { ActionBar, ActionDrawer, HelpNote, RowMenu, WorkspaceTabs, type WorkspaceTab } from './actionKit'

const SANTIAGO = 'America/Santiago'

type GrandSecretariatTab = 'bandeja' | 'templos' | 'documentos'

export default function GrandSecretariatPage({ api }: { api: PmgmApiClient }) {
  const initial = useMemo(() => defaultWindow(), [])
  const [fromLocal, setFromLocal] = useState(initial.from)
  const [toLocal, setToLocal] = useState(initial.to)
  const [organizations, setOrganizations] = useState<OrganizationOption[]>([])
  const [availability, setAvailability] = useState<SpaceAvailabilityResponse | null>(null)
  const [documents, setDocuments] = useState<SecretariatDocument[]>([])
  const [ceremonies, setCeremonies] = useState<GrandSecretariatCeremonyQueueItem[]>([])
  const [submittedTenidas, setSubmittedTenidas] = useState<GrandSecretariatTenidaItem[]>([])
  const [loading, setLoading] = useState(true)
  const [working, setWorking] = useState(false)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const refreshAvailability = async () => {
    const fromUtc = santiagoLocalToIso(fromLocal)
    const toUtc = santiagoLocalToIso(toLocal)
    if (new Date(toUtc) <= new Date(fromUtc)) throw new Error('El término debe ser posterior al inicio.')
    setAvailability(await api.getSecretariatAvailability(fromUtc, toUtc))
  }
  const refreshDocuments = async () => { const response = await api.getSecretariatDocuments(); setDocuments(response.items) }
  const refreshCeremonies = async () => { const response = await api.getSecretariatCeremonyQueue(); setCeremonies(response.items) }
  const refreshSubmittedTenidas = async () => { const response = await api.getSubmittedTenidas(); setSubmittedTenidas(response.items) }

  useEffect(() => {
    let active = true
    Promise.all([
      api.getOrganizationOptions(),
      api.getSecretariatDocuments(),
      api.getSecretariatCeremonyQueue(),
      api.getSubmittedTenidas(),
      api.getSecretariatAvailability(santiagoLocalToIso(initial.from), santiagoLocalToIso(initial.to)),
    ]).then(([orgs, docs, queue, tenidas, spaces]) => {
      if (!active) return
      setOrganizations(orgs.items); setDocuments(docs.items); setCeremonies(queue.items); setSubmittedTenidas(tenidas.items); setAvailability(spaces)
    }).catch(reason => { if (active) setError(toMessage(reason)) }).finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [api, initial])

  const execute = async (action: () => Promise<void>, success: string) => {
    setWorking(true); setError(null); setMessage(null)
    try { await action(); setMessage(success) }
    catch (reason) { setError(toMessage(reason)) }
    finally { setWorking(false) }
  }

  const pendingAuthorizations = ceremonies.filter(item => !item.formalAuthorizationIssued).length
  const pendingExtracts = submittedTenidas.filter(item => item.submissionStatus !== 'received').length
  const [tab, setTab] = useState<GrandSecretariatTab>('bandeja')
  const tabs: WorkspaceTab<GrandSecretariatTab>[] = [
    { id: 'bandeja', label: 'Bandeja de trabajo', badge: pendingAuthorizations + pendingExtracts, icon: 'tasks' },
    { id: 'templos', label: 'Templos y salas', icon: 'lodge' },
    { id: 'documentos', label: 'Documentos emitidos', icon: 'documents' },
  ]

  return (
    <>
      <section className="page-heading">
        <div>
          <p className="eyebrow">Operación institucional</p>
          <h1>Gran Secretaría</h1>
          <p>Planchas formales, Decretos, espacios institucionales y recepción de extractos de Tenidas, con acceso mínimo y trazable.</p>
        </div>
        <span className="count-badge">{loading ? 'cargando…' : `${pendingAuthorizations} autorizaciones pendientes`}</span>
      </section>

      {error && <div className="error-banner" role="alert"><strong>Operación no completada.</strong><span>{error}</span></div>}
      {message && <div className="success-banner" role="status">{message}</div>}

      <WorkspaceTabs label="Secciones de Gran Secretaría" tabs={tabs} active={tab} onChange={setTab} hub={{ title: 'Gran Secretaría', hints: { bandeja: 'Autorizaciones y extractos por atender', documentos: 'Planchas y Decretos emitidos' } }} />

      <section className="secretariat-grid workspace-panel" hidden={tab !== 'bandeja'}>
        <div className="secretariat-wide"><HelpNote><p>Aquí llegan las ceremonias autorizadas que necesitan su Plancha y los extractos de Tenidas que envían los Talleres.</p><p>Revise cada fila y use su botón principal. Las demás opciones están en el botón «⋯».</p></HelpNote></div>
        <CeremonyAuthorizationPanel api={api} items={ceremonies} working={working} execute={execute} refreshDocuments={refreshDocuments} refreshCeremonies={refreshCeremonies} />
        <SubmittedTenidasPanel api={api} items={submittedTenidas} working={working} execute={execute} refresh={refreshSubmittedTenidas} />
      </section>

      <section className="secretariat-grid workspace-panel" hidden={tab !== 'templos'}>
        <GrandSpaceRequests api={api} organizations={organizations} onChanged={refreshAvailability} />
        <GrandSpaceReservations api={api} organizations={organizations} refreshKey={availability} />
        <article className="panel secretariat-wide">
          <div className="panel-heading">
            <div><p className="eyebrow">Calendario</p><h2>Disponibilidad de templos y salas</h2></div>
            <span className="count-badge">{availability ? `${availability.available}/${availability.total} disponibles` : '—'}</span>
          </div>
          <ActionBar>
            <ActionDrawer label="Reservar espacio" description="Reserva un templo o sala para el período consultado." confirmMessage="La reserva quedará registrada y auditada para el período consultado.">
              <ReservationPanel api={api} organizations={organizations} ceremonies={ceremonies} availability={availability} working={working} execute={execute} refreshAvailability={refreshAvailability} refreshCeremonies={refreshCeremonies} fromLocal={fromLocal} toLocal={toLocal} />
            </ActionDrawer>
            <ActionDrawer label="Nuevo templo o sala" tone="secondary" description="Agrega un espacio al catálogo institucional.">
              <SpacePanel api={api} working={working} execute={execute} refreshAvailability={refreshAvailability} />
            </ActionDrawer>
          </ActionBar>
          <form className="inline-form" onSubmit={(event) => { event.preventDefault(); void execute(refreshAvailability, 'Disponibilidad actualizada.') }}>
            <Field label="Desde · hora Chile"><input type="datetime-local" required value={fromLocal} onChange={e => setFromLocal(e.target.value)} /></Field>
            <Field label="Hasta · hora Chile"><input type="datetime-local" required value={toLocal} onChange={e => setToLocal(e.target.value)} /></Field>
            <button className="primary-action" type="submit" disabled={working}>Consultar</button>
          </form>
          <div className="space-list">
            {loading ? <p>Cargando espacios…</p> : availability?.items.length ? availability.items.map(space => <SpaceRow key={space.id} space={space} />) : <p className="muted">No hay espacios institucionales activos.</p>}
          </div>
        </article>
      </section>

      <section className="secretariat-grid workspace-panel" hidden={tab !== 'documentos'}>
        <article className="panel secretariat-wide">
          <div className="panel-heading"><div><p className="eyebrow">Registro oficial</p><h2>Documentos recientes</h2></div><span className="count-badge">{documents.length} registros</span></div>
          <ActionBar>
            <ActionDrawer label="Emitir documento oficial" description="Plancha de comunicado formal o Decreto." confirmMessage="El documento se emitirá con número oficial y quedará auditado. No se puede deshacer.">
              <DocumentPanel api={api} organizations={organizations} working={working} execute={execute} refreshDocuments={refreshDocuments} />
            </ActionDrawer>
          </ActionBar>
          {documents.length === 0 ? <p className="muted">Aún no hay documentos emitidos.</p> : (
            <div className="document-list">{documents.slice(0, 12).map(document => <div key={document.id}><strong>{document.documentCode}</strong><span>{document.title}</span><small>{documentTypeLabel(document)} · {formatChile(document.issuedAtUtc)}</small></div>)}</div>
          )}
        </article>
      </section>
    </>
  )
}

function CeremonyAuthorizationPanel({ api, items, working, execute, refreshDocuments, refreshCeremonies }: {
  api: PmgmApiClient; items: GrandSecretariatCeremonyQueueItem[]; working: boolean
  execute: (action: () => Promise<void>, success: string) => Promise<void>; refreshDocuments: () => Promise<void>; refreshCeremonies: () => Promise<void>
}) {
  const issueSigned = (item: GrandSecretariatCeremonyQueueItem, file: File | undefined) => {
    if (!file) return
    if (file.type !== 'application/pdf' && !file.name.toLowerCase().endsWith('.pdf')) { void execute(async () => { throw new Error('Suba el PDF firmado de la Plancha de Autorización.') }, ''); return }
    void execute(async () => {
      await api.issueSignedSecretariatCeremonyAuthorization(item.id, file, item.spaceReservationId)
      await Promise.all([refreshDocuments(), refreshCeremonies()])
    }, 'Plancha de Autorización firmada subida. El Taller de la ceremonia ya puede descargarla y vincularla a su Tenida.')
  }

  return <article className="panel secretariat-wide"><div className="panel-heading"><div><p className="eyebrow">Ceremonias autorizadas</p><h2>Plancha de Autorización de Ceremonia</h2></div><span className="count-badge">{countLabel(items.filter(item => !item.formalAuthorizationIssued).length, 'pendiente')}</span></div>
    <p className="form-note">Esta bandeja no expone nombres de hermanos o insinuados. La Plancha de Autorización es el PDF firmado por Gran Secretaría: súbalo aquí (hasta 15 MB). Sólo lo ven Gran Secretaría y la Secretaría del Taller de la ceremonia.</p>
    {items.length === 0 ? <p className="muted">No hay ceremonias autorizadas pendientes de gestión documental.</p> : <div className="ceremony-queue">{items.map(item => <div className="ceremony-row" key={item.id}>
      <div className="ceremony-main"><div className="ceremony-title"><strong>{ceremonyTypeLabel(item.ceremonyType)}</strong><span className={item.formalAuthorizationIssued ? 'status-pill complete' : 'status-pill active'}>{item.formalAuthorizationIssued ? 'Plancha emitida' : 'Pendiente de Plancha'}</span></div><span>{organizationDisplayName(item.organizationName, item.organizationNumber)}</span><small>{item.proposedDate ? `Fecha propuesta: ${formatDateOnly(item.proposedDate)}` : 'Fecha por confirmar'}</small>{item.spaceReservationId ? <small className="reservation-evidence">Reserva: {item.spaceName ?? 'Espacio institucional'} · {formatChileRange(item.reservationStartsAtUtc, item.reservationEndsAtUtc)}</small> : <small className="reservation-warning">Sin reserva de templo o sala asociada.</small>}</div>
      {!item.formalAuthorizationIssued && <label className="button primary file-button">Subir Plancha firmada (PDF)<input type="file" accept="application/pdf,.pdf" hidden disabled={working} aria-label={`Subir Plancha de Autorización firmada de ${ceremonyTypeLabel(item.ceremonyType)}`} onChange={e => { const file = e.target.files?.[0]; e.target.value = ''; issueSigned(item, file) }} /></label>}
    </div>)}</div>}
  </article>
}

function SubmittedTenidasPanel({ api, items, working, execute, refresh }: {
  api: PmgmApiClient
  items: GrandSecretariatTenidaItem[]
  working: boolean
  execute: (action: () => Promise<void>, success: string) => Promise<void>
  refresh: () => Promise<void>
}) {
  const download = async (item: GrandSecretariatTenidaItem) => {
    const blob = await api.downloadSubmittedTenidaExtract(item.recordId)
    const url = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = url
    anchor.download = `Extracto-Tenida-${item.lodge.number ?? item.lodge.name}-${item.meetingDate}.pdf`
    anchor.click()
    URL.revokeObjectURL(url)
  }

  const observe = (item: GrandSecretariatTenidaItem) => {
    const notes = window.prompt('Indique la observación institucional sobre el extracto:')
    if (!notes?.trim()) return
    void execute(async () => {
      await api.reviewSubmittedTenida(item.recordId, 'observed', notes.trim())
      await refresh()
    }, 'Extracto observado y devuelto a Secretaría del Taller.')
  }

  return <article className="panel secretariat-wide">
    <div className="panel-heading"><div><p className="eyebrow">Tenidas remitidas</p><h2>Extractos recibidos de los Talleres</h2></div><span className="count-badge">{items.length} registros</span></div>
    <p className="form-note">Gran Secretaría ve únicamente datos básicos de la Tenida y su Extracto PDF. Plancha de trabajo, acta completa, asistencia, votaciones, Reuniones y Consejos permanecen privados del Taller.</p>
    {items.length === 0 ? <p className="muted">No hay extractos de Tenidas remitidos.</p> : <div className="ceremony-queue">
      {items.map(item => <div className="ceremony-row" key={item.recordId}>
        <div className="ceremony-main">
          <div className="ceremony-title"><strong>{item.title || 'Tenida'}</strong><span className={item.submissionStatus === 'received' ? 'status-pill complete' : 'status-pill active'}>{submissionLabel(item.submissionStatus)}</span></div>
          <span>{organizationDisplayName(item.lodge.name, item.lodge.number)}</span>
          <small>{formatDateOnly(item.meetingDate)} · {meetingTypeLabel(item.meetingType)} · {degreeLabel(item.grade)} · {item.modality === 'virtual' ? 'Virtual' : 'Presencial'}</small>
          {item.ceremonyType && <small>Ceremonia: {ceremonyTypeLabel(item.ceremonyType)}</small>}
          {item.reviewNotes && <small className="reservation-warning">Observación: {item.reviewNotes}</small>}
        </div>
        <div className="secretariat-actions">
          {item.submissionStatus !== 'received' && <button className="primary-action" type="button" disabled={working} onClick={() => void execute(async () => { await api.reviewSubmittedTenida(item.recordId, 'received'); await refresh() }, 'Extracto recibido por Gran Secretaría.')}>Marcar recibido</button>}
          <RowMenu label="Más acciones del extracto" items={[
            { label: 'Descargar extracto PDF', disabled: working, onSelect: () => void execute(() => download(item), 'Extracto PDF descargado.') },
            { label: 'Observar y devolver al Taller', disabled: working, onSelect: () => observe(item) },
          ]} />
        </div>
      </div>)}
    </div>}
  </article>
}

function ReservationPanel({ api, organizations, ceremonies, availability, working, execute, refreshAvailability, refreshCeremonies, fromLocal, toLocal }: {
  api: PmgmApiClient; organizations: OrganizationOption[]; ceremonies: GrandSecretariatCeremonyQueueItem[]; availability: SpaceAvailabilityResponse | null; working: boolean
  execute: (action: () => Promise<void>, success: string) => Promise<void>; refreshAvailability: () => Promise<void>; refreshCeremonies: () => Promise<void>; fromLocal: string; toLocal: string
}) {
  const availableSpaces = availability?.items.filter(x => x.isAvailable) ?? []
  const reservableCeremonies = ceremonies.filter(item => !item.formalAuthorizationIssued && !item.spaceReservationId)
  const [organizationId, setOrganizationId] = useState('')
  const [ceremonyId, setCeremonyId] = useState('')
  const [spaceId, setSpaceId] = useState('')
  const [purpose, setPurpose] = useState('')
  const selectedCeremony = reservableCeremonies.find(item => item.id === ceremonyId)
  const effectiveOrganizationId = selectedCeremony?.organizationId ?? organizationId
  useEffect(() => { if (!organizationId && organizations[0]) setOrganizationId(organizations[0].id) }, [organizations, organizationId])
  useEffect(() => { if (!availableSpaces.some(x => x.id === spaceId)) setSpaceId(availableSpaces[0]?.id ?? '') }, [availableSpaces, spaceId])
  useEffect(() => { if (ceremonyId && !reservableCeremonies.some(item => item.id === ceremonyId)) setCeremonyId('') }, [ceremonyId, reservableCeremonies])

  const submit = (event: FormEvent) => {
    event.preventDefault()
    void execute(async () => {
      await api.createSecretariatReservation({
        spaceId, organizationId: effectiveOrganizationId, ceremonyRequestId: ceremonyId || null, purpose,
        startsAtUtc: santiagoLocalToIso(fromLocal), endsAtUtc: santiagoLocalToIso(toLocal),
      })
      setPurpose(''); setCeremonyId('')
      await Promise.all([refreshAvailability(), refreshCeremonies()])
    }, ceremonyId ? 'Reserva vinculada a la ceremonia autorizada y auditada.' : 'Reserva institucional registrada y auditada.')
  }

  return <article className="panel"><p className="eyebrow">Reserva</p><h2>Asignar espacio</h2><form className="stack-form" onSubmit={submit}>
    <Field label="Ceremonia autorizada · opcional"><select value={ceremonyId} onChange={e => setCeremonyId(e.target.value)}><option value="">Reserva general, sin ceremonia</option>{reservableCeremonies.map(item => <option key={item.id} value={item.id}>{ceremonyTypeLabel(item.ceremonyType)} · {item.organizationName}{item.proposedDate ? ` · ${formatDateOnly(item.proposedDate)}` : ''}</option>)}</select></Field>
    <Field label="Taller / organización"><select required disabled={!!selectedCeremony} value={effectiveOrganizationId} onChange={e => setOrganizationId(e.target.value)}><option value="">Seleccione…</option>{organizations.map(o => <option key={o.id} value={o.id}>{organizationLabel(o)}</option>)}</select></Field>
    <Field label="Templo o sala disponible"><select required value={spaceId} onChange={e => setSpaceId(e.target.value)}><option value="">Seleccione…</option>{availableSpaces.map(s => <option key={s.id} value={s.id}>{s.name} · {spaceTypeLabel(s.spaceType)}</option>)}</select></Field>
    <Field label="Propósito"><input required maxLength={300} value={purpose} onChange={e => setPurpose(e.target.value)} placeholder={selectedCeremony ? `Ej.: ${ceremonyTypeLabel(selectedCeremony.ceremonyType)}` : 'Ej.: Tenida especial'} /></Field>
    <small className="form-note">Usa el período consultado arriba. Si selecciona una ceremonia, el Taller queda fijado por la solicitud autorizada y la reserva se vincula automáticamente.</small>
    <button className="primary-action" disabled={working || !spaceId || !effectiveOrganizationId}>Reservar</button>
  </form></article>
}

function SpacePanel({ api, working, execute, refreshAvailability }: { api: PmgmApiClient; working: boolean; execute: (action: () => Promise<void>, success: string) => Promise<void>; refreshAvailability: () => Promise<void> }) {
  const [code, setCode] = useState(''); const [name, setName] = useState(''); const [type, setType] = useState<'temple' | 'secretariat_room'>('temple'); const [location, setLocation] = useState(''); const [city, setCity] = useState(''); const [capacity, setCapacity] = useState('')
  const submit = (event: FormEvent) => { event.preventDefault(); void execute(async () => {
    await api.createSecretariatSpace({ code, name, spaceType: type, location: location || null, city: city.trim() || null, capacity: capacity ? Number(capacity) : null })
    setCode(''); setName(''); setLocation(''); setCity(''); setCapacity(''); await refreshAvailability()
  }, 'Espacio institucional creado.') }
  return <article className="panel"><p className="eyebrow">Catálogo</p><h2>Nuevo templo o sala</h2><form className="stack-form" onSubmit={submit}>
    <div className="form-grid"><Field label="Código"><input required maxLength={40} value={code} onChange={e => setCode(e.target.value)} placeholder="TEMP-02" /></Field><Field label="Tipo"><select value={type} onChange={e => setType(e.target.value as typeof type)}><option value="temple">Templo</option><option value="secretariat_room">Sala de Secretaría</option></select></Field></div>
    <Field label="Nombre"><input required maxLength={200} value={name} onChange={e => setName(e.target.value)} /></Field>
    <div className="form-grid"><Field label="Ciudad"><input maxLength={120} value={city} onChange={e => setCity(e.target.value)} placeholder="Ej.: Santiago, Valparaíso" /></Field><Field label="Capacidad"><input type="number" min="1" value={capacity} onChange={e => setCapacity(e.target.value)} /></Field></div>
    <Field label="Ubicación"><input value={location} onChange={e => setLocation(e.target.value)} placeholder="Dirección o referencia" /></Field>
    <button className="primary-action" disabled={working}>Crear espacio</button>
  </form></article>
}

function DocumentPanel({ api, organizations, working, execute, refreshDocuments }: { api: PmgmApiClient; organizations: OrganizationOption[]; working: boolean; execute: (action: () => Promise<void>, success: string) => Promise<void>; refreshDocuments: () => Promise<void> }) {
  const [type, setType] = useState<'decree' | 'plancha'>('plancha'); const [title, setTitle] = useState(''); const [content, setContent] = useState(''); const [organizationId, setOrganizationId] = useState('')
  const submit = (event: FormEvent) => { event.preventDefault(); void execute(async () => {
    await api.issueSecretariatDocument({ documentType: type, planchaKind: type === 'plancha' ? 'formal_communication' : null, title, content, organizationId: organizationId || null })
    setTitle(''); setContent(''); await refreshDocuments()
  }, type === 'decree' ? 'Decreto emitido y auditado.' : 'Plancha de comunicado formal emitida y auditada.') }
  return <article className="panel"><p className="eyebrow">Documentos</p><h2>Emitir documento oficial</h2><form className="stack-form" onSubmit={submit}>
    <div className="form-grid"><Field label="Tipo"><select value={type} onChange={e => setType(e.target.value as typeof type)}><option value="plancha">Plancha · comunicado formal</option><option value="decree">Decreto</option></select></Field><Field label="Destinatario institucional"><select value={organizationId} onChange={e => setOrganizationId(e.target.value)}><option value="">Toda la Orden / general</option>{organizations.map(o => <option key={o.id} value={o.id}>{organizationLabel(o)}</option>)}</select></Field></div>
    <Field label="Título"><input required maxLength={240} value={title} onChange={e => setTitle(e.target.value)} /></Field>
    <Field label="Contenido"><textarea required rows={5} maxLength={4000} value={content} onChange={e => setContent(e.target.value)} /></Field>
    <button className="primary-action" disabled={working}>Emitir</button>
  </form></article>
}

function Field({ label, children }: { label: string; children: React.ReactNode }) { return <label className="field"><span>{label}</span>{children}</label> }
function SpaceRow({ space }: { space: InstitutionalSpace }) { return <div className="space-row"><div><strong>{space.name}</strong><small>{space.code} · {spaceTypeLabel(space.spaceType)}{space.city ? ` · ${space.city}` : ''}{space.capacity ? ` · ${space.capacity} personas` : ''}</small></div><span className={space.isAvailable ? 'status-pill complete' : 'status-pill active'}>{space.isAvailable ? 'Disponible' : 'Ocupado'}</span></div> }
function organizationLabel(o: OrganizationOption) { return `${organizationDisplayName(o.name, o.number)}` }
function spaceTypeLabel(type: InstitutionalSpace['spaceType']) { return type === 'temple' ? 'Templo' : 'Sala de Secretaría' }
function documentTypeLabel(document: SecretariatDocument) { if (document.documentType === 'decree') return 'Decreto'; if (document.planchaKind === 'ceremony_authorization' || document.documentType === 'ceremony_authorization' || document.documentType === 'ceremony_authorization_plancha') return 'Plancha · autorización formal'; return 'Plancha · comunicado formal' }
function submissionLabel(value: GrandSecretariatTenidaItem['submissionStatus']) { return value === 'received' ? 'Recibido' : value === 'observed' ? 'Observado' : 'Pendiente de recepción' }
function meetingTypeLabel(value: string) { return value === 'regular' ? 'Regular' : value === 'solemn' ? 'Solemne' : value === 'instruction' ? 'Instrucción' : value === 'anniversary' ? 'Aniversario' : value === 'funeral' ? 'Fúnebre' : value }
function degreeLabel(value: string) { return value === 'apprentice' ? 'Aprendiz' : value === 'fellowcraft' ? 'Compañero' : value === 'master' ? 'Maestro' : value === 'all' ? 'Todos los grados' : value }
function formatChile(value: string) { return new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeStyle: 'short', timeZone: SANTIAGO }).format(new Date(value)) }
function formatChileRange(from: string | null, to: string | null) { if (!from || !to) return 'horario no disponible'; const date = new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: SANTIAGO }).format(new Date(from)); const time = new Intl.DateTimeFormat('es-CL', { hour: '2-digit', minute: '2-digit', timeZone: SANTIAGO }); return `${date} · ${time.format(new Date(from))}–${time.format(new Date(to))}` }
function formatDateOnly(value: string) { return new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: 'UTC' }).format(new Date(`${value}T00:00:00Z`)) }
function toMessage(reason: unknown) { return reason instanceof Error ? reason.message : 'No fue posible completar la operación.' }

function defaultWindow() {
  const now = new Date(); const from = new Date(now.getTime() + 60 * 60 * 1000); from.setUTCMinutes(0, 0, 0); const to = new Date(from.getTime() + 2 * 60 * 60 * 1000)
  return { from: toSantiagoInput(from), to: toSantiagoInput(to) }
}
function toSantiagoInput(date: Date) {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: SANTIAGO, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).formatToParts(date)
  const get = (type: Intl.DateTimeFormatPartTypes) => parts.find(p => p.type === type)?.value ?? ''
  return `${get('year')}-${get('month')}-${get('day')}T${get('hour')}:${get('minute')}`
}
function santiagoLocalToIso(value: string) {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})$/.exec(value)
  if (!match) throw new Error('Fecha u hora inválida.')
  const [, y, m, d, hh, mm] = match
  const wall = Date.UTC(Number(y), Number(m) - 1, Number(d), Number(hh), Number(mm), 0)
  let guess = new Date(wall)
  for (let i = 0; i < 2; i++) guess = new Date(wall - zoneOffsetMs(guess, SANTIAGO))
  return guess.toISOString()
}
function zoneOffsetMs(date: Date, timeZone: string) {
  const parts = new Intl.DateTimeFormat('en-US', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' }).formatToParts(date)
  const values = Object.fromEntries(parts.filter(p => p.type !== 'literal').map(p => [p.type, Number(p.value)]))
  return Date.UTC(values.year, values.month - 1, values.day, values.hour, values.minute, values.second) - date.getTime()
}
