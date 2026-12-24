import { SectionIndex } from './listing'
import { ActionDrawer } from './actionKit'
import { type MembershipApiClient } from './api/membershipApi'
import { useEffect, useMemo, useState } from 'react'
import { type CandidateIntakeApiClient, type CandidateIntakeProfile, type CandidateIntakeUpsertPayload, type CandidateWorkshopQueueItem, type CandidateWorkshopOrganization, type CandidateEligibleSponsor } from './api/candidateIntakeApi'
import CandidateWorkflowPanel from './CandidateWorkflowPanel'
import CandidateFormCapturePanel from './CandidateFormCapturePanel'
import CandidateFormPrintSheet from './CandidateFormPrintSheet'
import IntakeCollapsible from './IntakeCollapsible'
import { intakeProgress, type IntakeSectionId } from './candidateIntakeProgress'
import './CandidateWorkshopIntakePage.css'
import { organizationDisplayName } from './displayFormat'
import { parseChileanRut } from './chileanRut'

interface CandidateWorkshopIntakePageProps {
  api: CandidateIntakeApiClient
  /** Directorio de hermanos para elegir al recomendante (modo real). */
  membershipApi?: MembershipApiClient
  onBack?: () => void
}

const emptyForm = (item?: CandidateWorkshopQueueItem): CandidateIntakeUpsertPayload => ({
  firstNames: item?.firstNames ?? '',
  paternalSurname: item?.lastNames.split(/\s+/)[0] ?? '',
  maternalSurname: item?.lastNames.split(/\s+/).slice(1).join(' ') || null,
  rutOrInstitutionalId: item?.rutOrInstitutionalId ?? null,
  birthDate: null,
  nationality: null,
  civilStatus: null,
  occupation: null,
  employerName: null,
  workAddress: null,
  workPosition: null,
  workPhone: null,
  phone: null,
  email: null,
  address: null,
  city: null,
  orient: null,
  presenters: [],
  insinuationDate: chileToday(),
  firstDegreePresentationDate: null,
  responsibleSecretaryName: null,
  interviewSummary: null,
  internalObservations: null,
})

const demoRecommenders = [
  { id: 'rec-1', name: 'Hermano Ejemplo Uno · Maestro' },
  { id: 'rec-2', name: 'Hermana Ejemplo Dos · Compañera' },
  { id: 'rec-3', name: 'Hermano Ejemplo Tres · Maestro' },
  { id: 'rec-4', name: 'Hermana Ejemplo Cuatro · Maestra' },
]
type CandidateOrigin = { kind: '' | 'brother' | 'internet' | 'social_media' | 'other'; recommenderId: string; other: string }
const emptyOrigin: CandidateOrigin = { kind: '', recommenderId: '', other: '' }
/** Procedencia ilustrativa de la demo (el backend la guarda de forma separada). */
const demoOrigins = new Map<string, CandidateOrigin>()
function originLabel(origin?: CandidateOrigin, recommenders: { id: string; name: string }[] = demoRecommenders) {
  if (!origin || !origin.kind) return 'Sin registrar'
  if (origin.kind === 'internet') return 'Página web / Internet'
  if (origin.kind === 'social_media') return 'Redes sociales'
  if (origin.kind === 'brother') return `Recomendado por ${recommenders.find(item => item.id === origin.recommenderId)?.name ?? 'un hermano'}`
  return `Otro: ${origin.other}`
}

export default function CandidateWorkshopIntakePage({ api, onBack }: CandidateWorkshopIntakePageProps) {
  const [queue, setQueue] = useState<CandidateWorkshopQueueItem[]>([])
  const [organizations, setOrganizations] = useState<CandidateWorkshopOrganization[]>([])
  const [createOpen, setCreateOpen] = useState(false)
  const [creating, setCreating] = useState(false)
  const [newCandidate, setNewCandidate] = useState({
    organizationId: '', firstNames: '', lastNames: '', rutOrInstitutionalId: '',
    identityType: 'chilean_rut' as 'chilean_rut' | 'other',
    rejectionCausesRemedied: false, rePresentationSourceReference: '',
  })
  const [origin, setOrigin] = useState<CandidateOrigin>(emptyOrigin)
  const [recommenders, setRecommenders] = useState<{ id: string; name: string }[]>([])
  const [recommenderError, setRecommenderError] = useState<string | null>(null)
  const [recommenderSearch, setRecommenderSearch] = useState('')
  const [correction, setCorrection] = useState<CandidateOrigin & { reason: string }>({ ...emptyOrigin, reason: '' })
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [profile, setProfile] = useState<CandidateIntakeProfile | null>(null)
  const [form, setForm] = useState<CandidateIntakeUpsertPayload>(() => emptyForm())
  const [presentersText, setPresentersText] = useState('')
  const [eligibleSponsors, setEligibleSponsors] = useState<CandidateEligibleSponsor[]>([])
  const [sponsorSearch, setSponsorSearch] = useState('')
  const [sponsorChoiceId, setSponsorChoiceId] = useState('')
  const [sponsorConfirmedId, setSponsorConfirmedId] = useState<string | null>(null)
  const [sponsorLoading, setSponsorLoading] = useState(false)
  const [sponsorBusy, setSponsorBusy] = useState(false)
  const [photoFile, setPhotoFile] = useState<File | null>(null)
  const [photoPreview, setPhotoPreview] = useState<string | null>(null)
  const [photoSrc, setPhotoSrc] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<string | null>(null)
  const [openSections, setOpenSections] = useState<IntakeSectionId[]>(['personal'])
  const [error, setError] = useState<string | null>(null)

  const progress = intakeProgress({ form, presentersText, sponsorRegistered: !!sponsorConfirmedId, hasPhoto: !!(photoPreview || photoSrc) })
  const statusOf = (id: IntakeSectionId) => progress.sections.find(section => section.id === id)!
  const isOpen = (id: IntakeSectionId) => openSections.includes(id)
  const toggleSection = (id: IntakeSectionId) => setOpenSections(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id])
  const goToSection = (id: IntakeSectionId) => {
    setOpenSections(current => current.includes(id) ? current : [...current, id])
    window.setTimeout(() => document.getElementById(`intake-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 60)
  }
  useEffect(() => { setOpenSections(['personal']) }, [selectedId])

  const selected = useMemo(() => queue.find(item => item.ceremonyRequestId === selectedId) ?? null, [queue, selectedId])
  const selectedOrigin: CandidateOrigin | undefined = !selected ? undefined
    : api.useMocks ? demoOrigins.get(selected.ceremonyRequestId)
    : profile?.candidateOriginKind ? { kind: profile.candidateOriginKind, recommenderId: profile.recommenderMemberId ?? '', other: profile.candidateOriginOtherDescription ?? '' } : undefined
  const directoryOrgId = createOpen && origin.kind === 'brother' ? newCandidate.organizationId
    : selected?.organizationId || newCandidate.organizationId || organizations[0]?.id || ''
  const needsRecommenders = origin.kind === 'brother' || correction.kind === 'brother' || selectedOrigin?.kind === 'brother'
  const locked = selected?.reviewStatus === 'approved' || selected?.reviewStatus === 'rejected'

  useEffect(() => {
    let active = true
    setLoading(true)
    api.getWorkshopQueue()
      .then(result => {
        if (!active) return
        setQueue(result.items)
        setSelectedId(current => current ?? result.items[0]?.ceremonyRequestId ?? null)
      })
      .catch(reason => { if (active) setError(errorMessage(reason, 'No fue posible cargar las solicitudes de iniciación del Taller.')) })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [api])

  useEffect(() => {
    let active = true
    api.getWorkshopOrganizations()
      .then(result => {
        if (!active) return
        setOrganizations(result.items)
        setNewCandidate(current => ({ ...current, organizationId: current.organizationId || result.items[0]?.id || '' }))
      })
      .catch(reason => { if (active) setError(errorMessage(reason, 'No fue posible identificar el Taller autorizado.')) })
    return () => { active = false }
  }, [api])

  // El catálogo tiene límite privado de 40 por búsqueda. Consultar al
  // servidor cada filtro (en vez de filtrar únicamente la primera página).
  useEffect(() => {
    setEligibleSponsors([])
    setSponsorChoiceId(selected?.sponsorMemberId ?? '')
    setSponsorConfirmedId(selected?.sponsorMemberId ?? null)
    setSponsorSearch('')
  }, [selected?.ceremonyRequestId, selected?.organizationId, selected?.sponsorMemberId])

  useEffect(() => {
    let active = true
    setEligibleSponsors([])
    if (!selected?.organizationId) return () => { active = false }
    setSponsorLoading(true)
    const timeout = window.setTimeout(() => {
      api.getEligibleSponsors(selected.organizationId!, sponsorSearch)
        .then(result => { if (active) setEligibleSponsors(result.items) })
        .catch(reason => { if (active) setError(errorMessage(reason, 'No fue posible consultar los Maestros patrocinantes elegibles.')) })
        .finally(() => { if (active) setSponsorLoading(false) })
    }, sponsorSearch ? 200 : 0)
    return () => { active = false; window.clearTimeout(timeout) }
  }, [api, selected?.ceremonyRequestId, selected?.organizationId, sponsorSearch])

  useEffect(() => {
    const sponsorId = profile?.sponsorMemberId
    if (profile?.ceremonyRequestId === selected?.ceremonyRequestId && sponsorId) {
      setSponsorConfirmedId(sponsorId)
      setSponsorChoiceId(sponsorId)
    }
  }, [profile, selected?.ceremonyRequestId])

  // El recomendante puede ser de OTRO Taller. El catálogo local de Miembros
  // no satisface esta regla y expone más campos personales que los necesarios.
  useEffect(() => {
    setRecommenders([])
    setRecommenderError(null)
    const term = recommenderSearch.trim()
    if (!directoryOrgId || !needsRecommenders || term.length < 3) return
    let active = true
    const timeout = window.setTimeout(() => {
      api.getEligibleRecommenders(directoryOrgId, term)
        .then(result => { if (active) setRecommenders(result.items) })
        .catch(() => { if (active) setRecommenderError('No fue posible buscar recomendantes activos. Intente nuevamente.') })
    }, 250)
    return () => { active = false; window.clearTimeout(timeout) }
  }, [api, directoryOrgId, needsRecommenders, recommenderSearch])

  async function correctOrigin(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!selected) return
    const reason = correction.reason.trim()
    if (reason.length < 10 || reason.length > 500) { setError('El motivo debe tener entre 10 y 500 caracteres.'); return }
    if (!correction.kind || (correction.kind === 'brother' && !correction.recommenderId) || (correction.kind === 'other' && !correction.other.trim())) {
      setError('Complete el nuevo origen del candidato.'); return
    }
    setBusy(true); setError(null); setMessage(null)
    try {
      await api.correctCandidateOrigin(selected.ceremonyRequestId, {
        originKind: correction.kind,
        recommenderMemberId: correction.kind === 'brother' ? correction.recommenderId : null,
        originOtherDescription: correction.kind === 'other' ? correction.other.trim() : null,
        reason,
      })
      const next: CandidateOrigin = { kind: correction.kind, recommenderId: correction.recommenderId, other: correction.other }
      if (api.useMocks) demoOrigins.set(selected.ceremonyRequestId, next)
      else setProfile(current => current ? { ...current, candidateOriginKind: next.kind || null, recommenderMemberId: next.kind === 'brother' ? next.recommenderId : null, candidateOriginOtherDescription: next.kind === 'other' ? next.other.trim() : null } : current)
      setCorrection({ ...emptyOrigin, reason: '' })
      setMessage('Origen corregido. Quedó registrado el motivo y el cambio en la auditoría.')
    } catch (reason) {
      setError(errorMessage(reason, 'No fue posible corregir el origen.'))
    } finally { setBusy(false) }
  }

  async function assignSponsor() {
    if (!selected || !sponsorChoiceId || sponsorBusy || locked) return
    setSponsorBusy(true)
    setError(null)
    setMessage(null)
    try {
      const result = await api.assignWorkshopSponsor(selected.ceremonyRequestId, sponsorChoiceId)
      setSponsorConfirmedId(result.sponsorMemberId)
      setMessage('Maestro/a patrocinante acreditado formalmente para el Taller receptor.')
    } catch (reason) {
      setError(errorMessage(reason, 'No fue posible acreditar al Maestro/a patrocinante.'))
    } finally {
      setSponsorBusy(false)
    }
  }

  async function createNewRequest(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (creating) return
    if (!newCandidate.organizationId || !newCandidate.firstNames.trim() || !newCandidate.lastNames.trim() || !newCandidate.rutOrInstitutionalId.trim()) {
      setError('Seleccione el Taller e ingrese nombres, apellidos e identificación.')
      return
    }
    const chileanRut = newCandidate.identityType === 'chilean_rut' ? parseChileanRut(newCandidate.rutOrInstitutionalId) : null
    if (newCandidate.identityType === 'chilean_rut' && !chileanRut) {
      setError('El RUT no es válido. Revise el número y el dígito verificador (ej. 12.345.678-5), o elija «Pasaporte u otra identificación».')
      return
    }
    if (!origin.kind || (origin.kind === 'brother' && !origin.recommenderId) || (origin.kind === 'other' && !origin.other.trim())) {
      setError('Indique el origen del candidato (y el hermano que lo recomienda o la descripción, según corresponda).')
      return
    }
    setCreating(true); setError(null); setMessage(null)
    try {
      const created = await api.createWorkshopRequest({
        organizationId: newCandidate.organizationId,
        firstNames: newCandidate.firstNames.trim(),
        lastNames: newCandidate.lastNames.trim(),
        rutOrInstitutionalId: chileanRut ? chileanRut.normalized : newCandidate.rutOrInstitutionalId.trim(),
        identityType: newCandidate.identityType,
        rejectionCausesRemedied: newCandidate.rejectionCausesRemedied,
        rePresentationSourceReference: newCandidate.rePresentationSourceReference.trim() || null,
        originKind: origin.kind,
        recommenderMemberId: origin.kind === 'brother' ? origin.recommenderId : null,
        originOtherDescription: origin.kind === 'other' ? origin.other.trim() : null,
      })
      if (api.useMocks && origin.kind) demoOrigins.set(created.ceremonyRequestId, origin)
      setOrigin(emptyOrigin)
      const result = await api.getWorkshopQueue()
      setQueue(result.items)
      setSelectedId(created.ceremonyRequestId)
      setCreateOpen(false)
      setNewCandidate(current => ({
        ...current, firstNames: '', lastNames: '', rutOrInstitutionalId: '',
        rejectionCausesRemedied: false, rePresentationSourceReference: '',
      }))
      setMessage('Expediente creado en borrador. Complete la ficha oficial de insinuación y sus patrocinantes para enviarlo a revisión.')
    } catch (reason) {
      setError(errorMessage(reason, 'No fue posible crear el expediente de iniciación.'))
    } finally {
      setCreating(false)
    }
  }


  useEffect(() => {
    let active = true
    setMessage(null)
    setError(null)
    setPhotoFile(null)
    setPhotoPreview(null)
    if (!selected) {
      setProfile(null)
      setForm(emptyForm())
      setPresentersText('')
      return () => { active = false }
    }

    if (!selected.profileAvailable) {
      setProfile(null)
      setForm(emptyForm(selected))
      setPresentersText('')
      return () => { active = false }
    }

    setLoading(true)
    api.getProfile(selected.ceremonyRequestId)
      .then(value => {
        if (!active) return
        setProfile(value)
        setForm(profileToPayload(value))
        setPresentersText(value.presenters.join('\n'))
      })
      .catch(reason => { if (active) setError(errorMessage(reason, 'No fue posible cargar la ficha del insinuado.')) })
      .finally(() => { if (active) setLoading(false) })

    return () => { active = false }
  }, [api, selected])

  useEffect(() => {
    let active = true
    let objectUrl: string | null = null
    setPhotoSrc(null)
    if (!profile?.photoAvailable) return () => { active = false }

    api.getPrivatePhoto(profile.ceremonyRequestId)
      .then(blob => {
        if (!active) return
        if (!blob && api.useMocks) { setPhotoSrc(`${import.meta.env.BASE_URL}demo-candidate-passport.svg`); return }
        if (!blob) return
        objectUrl = URL.createObjectURL(blob)
        setPhotoSrc(objectUrl)
      })
      .catch(() => { if (active) setPhotoSrc(null) })

    return () => {
      active = false
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [api, profile])

  async function refresh(requestId: string) {
    const queueResult = await api.getWorkshopQueue()
    setQueue(queueResult.items)
    const current = queueResult.items.find(item => item.ceremonyRequestId === requestId)
    if (current?.profileAvailable) {
      const updated = await api.getProfile(requestId)
      setProfile(updated)
      setForm(profileToPayload(updated))
      setPresentersText(updated.presenters.join('\n'))
    }
  }

  async function save() {
    if (!selected || busy || locked) return
    const presenters = parsePresenters(presentersText)
    if (!form.firstNames.trim() || !form.paternalSurname.trim()) {
      setError('Nombres y apellido paterno son obligatorios.')
      return
    }
    if (!form.insinuationDate) {
      setError('Debe registrar la fecha de insinuación.')
      return
    }
    if (presenters.length === 0) {
      setError('Debe registrar al menos un patrocinante o presentante.')
      return
    }

    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      const saved = await api.saveProfile(selected.ceremonyRequestId, { ...form, presenters })
      setProfile(saved)
      setForm(profileToPayload(saved))
      setPresentersText(saved.presenters.join('\n'))
      await refresh(selected.ceremonyRequestId)
      setMessage('Ficha guardada y enviada a revisión de Gran Secretaría. Aún no está publicada para los Hermanos.')
    } catch (reason) {
      setError(errorMessage(reason, 'No fue posible guardar la ficha.'))
    } finally {
      setBusy(false)
    }
  }

  async function uploadPhoto() {
    if (!selected || !profile || busy || locked) return
    if (!photoFile) { setError('Seleccione una fotografía JPG o PNG.'); return }
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      await api.uploadPhoto(selected.ceremonyRequestId, photoFile)
      await refresh(selected.ceremonyRequestId)
      setPhotoFile(null)
      setPhotoPreview(null)
      setMessage('Fotografía cargada y validada. La ficha volvió a quedar pendiente de revisión de Gran Secretaría.')
    } catch (reason) {
      setError(errorMessage(reason, 'No fue posible cargar la fotografía.'))
    } finally {
      setBusy(false)
    }
  }

  return <div className="workshop-intake-page">
    <section className="candidate-profile-heading">
      <div>
        <p className="candidate-profile-breadcrumb">Secretaría Logial <span>›</span> Insinuados <span>›</span> Carga de ficha</p>
        <h1>Ingreso de Insinuado</h1>
        <p>Secretaría del Taller completa el expediente privado. La publicación sólo comienza después de la aprobación de Gran Secretaría.</p>
      </div>
      <div className="candidate-heading-actions">
        {onBack && <button className="candidate-secondary-button" type="button" onClick={onBack}>Insinuados publicados</button>}
        <button className="candidate-secondary-button" type="button" disabled={!profile} onClick={() => window.print()}
          title={profile ? undefined : 'Primero guarde la ficha'}>Imprimir ficha</button>
        <span className="workshop-intake-scope">Ámbito: Taller autorizado</span>
      </div>
    </section>
    {profile && <CandidateFormPrintSheet profile={profile} photoSrc={photoSrc}
      originText={originLabel(selectedOrigin, recommenders)}
      sponsorText={sponsorConfirmedId ? eligibleSponsors.find(item => item.id === sponsorConfirmedId)?.name ?? 'Patrocinio registrado' : null} />}

    {api.useMocks && <div className="candidate-protected-notice">Datos ficticios para QA. Esta vista representa la operación real de Secretaría Logial con control de ámbito y auditoría.</div>}
    {error && <div className="error-banner" role="alert"><strong>Ficha de insinuado</strong><span>{error}</span></div>}
    {message && <div className="candidate-protected-notice" role="status">{message}</div>}

    <SectionIndex sections={[
      { id: 'intake-new', label: 'Nuevo postulante' },
      { id: 'intake-requests', label: 'Solicitudes' },
    ]} />

    <section id="intake-new" className="candidate-product-card workshop-new-intake">
      <div className="candidate-section-title"><span>＋</span><h2>Nuevo postulante</h2><em>Apertura de expediente</em></div>
      <p>Inicie un expediente único para el Taller autorizado. La ficha completa se abrirá en el expediente y seguirá pendiente hasta la revisión de Gran Secretaría.</p>
      {!createOpen
        ? <button className="candidate-primary-button" type="button" disabled={!organizations.length} onClick={() => setCreateOpen(true)}>＋ Abrir nuevo expediente de iniciación</button>
        : <form className="workshop-form-grid" onSubmit={event => void createNewRequest(event)}>
          <Field label="Taller autorizado *">
            <select required value={newCandidate.organizationId} onChange={event => setNewCandidate({ ...newCandidate, organizationId: event.target.value })}>
              {organizations.map(item => <option key={item.id} value={item.id}>{organizationDisplayName(item.name, item.number)}</option>)}
            </select>
          </Field>
          <Field label="Nombres *"><input required maxLength={160} value={newCandidate.firstNames} onChange={event => setNewCandidate({ ...newCandidate, firstNames: event.target.value })} /></Field>
          <Field label="Apellidos *"><input required maxLength={160} value={newCandidate.lastNames} onChange={event => setNewCandidate({ ...newCandidate, lastNames: event.target.value })} /></Field>
          <Field label="Tipo de identificación *">
            <select required value={newCandidate.identityType} onChange={event => setNewCandidate({ ...newCandidate, identityType: event.target.value as 'chilean_rut' | 'other' })}>
              <option value="chilean_rut">RUT chileno</option>
              <option value="other">Pasaporte u otra identificación</option>
            </select>
          </Field>
          <Field label={newCandidate.identityType === 'chilean_rut' ? 'RUT *' : 'Pasaporte o identificación *'}>
            <input required maxLength={16} inputMode={newCandidate.identityType === 'chilean_rut' ? 'text' : undefined} placeholder={newCandidate.identityType === 'chilean_rut' ? '12.345.678-5' : 'Número del documento'} value={newCandidate.rutOrInstitutionalId} onChange={event => setNewCandidate({ ...newCandidate, rutOrInstitutionalId: event.target.value })} />
            <small>{newCandidate.identityType === 'chilean_rut' ? 'Se verifica el dígito verificador y se guarda sin puntos.' : 'Se guarda tal como lo escribe; no se aplica validación de RUT.'}</small>
          </Field>
          <>
            <Field label="Origen del candidato *">
              <select required value={origin.kind} onChange={event => setOrigin({ ...emptyOrigin, kind: event.target.value as CandidateOrigin['kind'] })}>
                <option value="" disabled>Seleccione cómo llegó</option>
                <option value="brother">Recomendado por un hermano</option>
                <option value="internet">Página web / Internet</option>
                <option value="social_media">Redes sociales</option>
                <option value="other">Otro</option>
              </select>
            </Field>
            {origin.kind === 'brother' && <Field label="Hermano que lo recomienda *">
              {<input type="search" maxLength={80} autoComplete="off" value={recommenderSearch}
                onChange={event => { setRecommenderSearch(event.target.value); setOrigin({ ...origin, recommenderId: '' }) }}
                placeholder="Busque por nombre (mínimo 3 caracteres, cualquier Taller)" />}
              <select required value={origin.recommenderId} onChange={event => setOrigin({ ...origin, recommenderId: event.target.value })}>
                <option value="" disabled>Buscar y elegir hermano activo</option>
                {recommenders.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
              </select>
              {recommenderError && <small role="alert">{recommenderError}</small>}
            </Field>}
            {origin.kind === 'other' && <Field label="Describa el origen *"><input required maxLength={200} value={origin.other} onChange={event => setOrigin({ ...origin, other: event.target.value })} placeholder="Ej.: evento público, familiar" /></Field>}
            {origin.kind === 'brother' && <div className="candidate-protected-notice" style={{ gridColumn: '1 / -1' }}>El hermano que recomienda puede pertenecer a otro Taller y no necesita ser Maestro patrocinante. No podrá entrevistar a este candidato. El patrocinio formal lo asume exclusivamente un Maestro/a activo del Taller receptor.</div>}
          </>
          <div className="candidate-protected-notice" style={{ gridColumn: '1 / -1' }}>
            Si la persona registra un rechazo en otro Taller, el sistema revisará el antecedente a nivel de Orden y exigirá un año completo antes de una nueva presentación.
            En la demo pueden probarse las identidades ficticias RECHAZO2025 y RECHAZO2026.
          </div>
          <label style={{ gridColumn: '1 / -1', display: 'flex', alignItems: 'start', gap: 10 }}>
            <input type="checkbox" checked={newCandidate.rejectionCausesRemedied} onChange={event => setNewCandidate({ ...newCandidate, rejectionCausesRemedied: event.target.checked })} />
            <span>Nueva presentación después de rechazo: declaro que las causas fueron subsanadas y existe respaldo documental. La revisión institucional posterior sigue siendo necesaria.</span>
          </label>
          {newCandidate.rejectionCausesRemedied && <Field label="Referencia de acta o constancia de subsanación *">
            <input required maxLength={240} value={newCandidate.rePresentationSourceReference} onChange={event => setNewCandidate({ ...newCandidate, rePresentationSourceReference: event.target.value })} placeholder="Ej.: ACTA-REVISION-2026-001" />
          </Field>}
          <div className="workshop-new-intake-actions">
            <button className="candidate-secondary-button" type="button" disabled={creating} onClick={() => setCreateOpen(false)}>Cancelar</button>
            <button className="candidate-primary-button" type="submit" disabled={creating || !organizations.length}>{creating ? 'Abriendo expediente…' : 'Crear expediente y completar ficha'}</button>
          </div>
        </form>}
    </section>

    <section id="intake-requests" className="workshop-intake-layout">
      <aside className="candidate-product-card workshop-intake-queue">
        <div className="candidate-section-title"><span>▤</span><h2>Solicitudes de iniciación</h2><em>{queue.length}</em></div>
        {loading && queue.length === 0 ? <p>Cargando solicitudes…</p> : queue.length === 0 ? <p>No existen solicitudes de iniciación disponibles para este Taller.</p> : <div className="workshop-intake-list">{queue.map(item => <button key={item.ceremonyRequestId} type="button" className={item.ceremonyRequestId === selectedId ? 'active' : ''} onClick={() => setSelectedId(item.ceremonyRequestId)}><strong>{item.displayName || 'Insinuado sin nombre'}</strong><span>{organizationDisplayName(item.workshopName, item.workshopNumber)}</span><small>{statusLabel(item.reviewStatus)} · {item.profileAvailable ? 'Ficha registrada' : 'Ficha pendiente'}</small></button>)}</div>}
      </aside>

      <main className="workshop-intake-main">
        {!selected ? <section className="candidate-product-card"><p>Seleccione una solicitud para comenzar.</p></section> : <>
          <section id="intake-summary" className="candidate-product-card workshop-intake-summary">
            <div><small>Insinuado base</small><strong>{selected.displayName}</strong></div>
            <div><small>Logia/Taller presentante</small><strong>{organizationDisplayName(selected.workshopName, selected.workshopNumber)}</strong></div>
            <div><small>Estado de revisión</small><strong className={`workshop-status ${selected.reviewStatus}`}>{statusLabel(selected.reviewStatus)}</strong></div>
            <div><small>Fecha propuesta de ceremonia</small><strong>{selected.proposedDate ? formatDateOnly(selected.proposedDate) : 'Por definir'}</strong></div>
          </section>

          {selected.requestStatus === 'draft' && !profile && <div className="candidate-protected-notice">Expediente nuevo en borrador: complete la ficha oficial y registre al menos un patrocinante para enviarlo a revisión.</div>}

          {locked && <div className="candidate-protected-notice">Esta ficha está {selected.reviewStatus === 'approved' ? 'aprobada/publicada' : 'rechazada'} y se muestra en modo de sólo lectura. Cualquier reapertura deberá quedar trazada mediante un flujo institucional específico.</div>}

          {selected.orderLevelAlert && <div className="error-banner" role="alert"><strong>Alerta transversal de la Orden</strong><span>Este candidato registra un rechazo en {selected.orderLevelAlert.previousWorkshopName} el {formatDateOnly(selected.orderLevelAlert.rejectionDate)}: {selected.orderLevelAlert.reason}. Régimen Interior debe consultar el antecedente antes de permitir una nueva presentación.</span></div>}

          {profile && <CandidateWorkflowPanel
            api={api}
            requestId={selected.ceremonyRequestId}
            profile={profile}
            requestStatus={selected.requestStatus}
          />}

          <section className="candidate-product-card intake-progress" aria-label="Avance de la ficha">
            <div className="intake-progress-head">
              <strong>Avance de la ficha: {progress.done} de {progress.total} secciones completas</strong>
              {progress.firstPending && <button type="button" className="candidate-secondary-button" onClick={() => goToSection(progress.firstPending!)}>Ir a la primera pendiente</button>}
            </div>
            <div className="intake-progress-bar" role="progressbar" aria-valuemin={0} aria-valuemax={progress.total} aria-valuenow={progress.done} aria-label="Secciones completas"><span style={{ width: `${(progress.done / progress.total) * 100}%` }} /></div>
            <ul className="intake-progress-list">
              {progress.sections.map(section => <li key={section.id}><button type="button" onClick={() => goToSection(section.id)}>
                <span className={section.complete ? 'intake-dot complete' : 'intake-dot pending'} aria-hidden="true">{section.complete ? '✓' : '○'}</span>{section.label}
              </button></li>)}
            </ul>
          </section>

          <IntakeCollapsible id="intake-personal" icon="▣" title="Datos personales y de contacto" note="Núcleo institucional protegido" complete={statusOf('personal').complete} missing={statusOf('personal').missing} open={isOpen('personal')} onToggle={() => toggleSection('personal')}>
            <div className="workshop-form-grid">
              <Field label="Nombres *"><input value={form.firstNames} disabled={locked} onChange={event => setForm({ ...form, firstNames: event.target.value })} /></Field>
              <Field label="Apellido paterno *"><input value={form.paternalSurname} disabled={locked} onChange={event => setForm({ ...form, paternalSurname: event.target.value })} /></Field>
              <Field label="Apellido materno"><input value={form.maternalSurname ?? ''} disabled={locked} onChange={event => setForm({ ...form, maternalSurname: event.target.value || null })} /></Field>
              <Field label="RUT / ID"><input value={form.rutOrInstitutionalId ?? ''} disabled={locked} onChange={event => setForm({ ...form, rutOrInstitutionalId: event.target.value || null })} /></Field>
              <Field label="Fecha de nacimiento"><input type="date" value={form.birthDate ?? ''} disabled={locked} onChange={event => setForm({ ...form, birthDate: event.target.value || null })} /></Field>
              <Field label="Nacionalidad"><input value={form.nationality ?? ''} disabled={locked} onChange={event => setForm({ ...form, nationality: event.target.value || null })} /></Field>
              <Field label="Estado civil"><input value={form.civilStatus ?? ''} disabled={locked} onChange={event => setForm({ ...form, civilStatus: event.target.value || null })} /></Field>
              <Field label="Teléfono"><input type="tel" value={form.phone ?? ''} disabled={locked} onChange={event => setForm({ ...form, phone: event.target.value || null })} /></Field>
              <Field label="Correo"><input type="email" value={form.email ?? ''} disabled={locked} onChange={event => setForm({ ...form, email: event.target.value || null })} /></Field>
              <Field label="Dirección" wide><input value={form.address ?? ''} disabled={locked} onChange={event => setForm({ ...form, address: event.target.value || null })} /></Field>
              <Field label="Comuna de residencia"><input value={form.city ?? ''} disabled={locked} onChange={event => setForm({ ...form, city: event.target.value || null })} /></Field>
            </div>
          </IntakeCollapsible>

          <IntakeCollapsible id="intake-work" icon="▦" title="Antecedentes laborales" note="Formulario 2026" complete={statusOf('work').complete} missing={statusOf('work').missing} open={isOpen('work')} onToggle={() => toggleSection('work')}>
            <div className="workshop-form-grid">
              <Field label="Actividad, profesión u oficio"><input value={form.occupation ?? ''} disabled={locked} onChange={event => setForm({ ...form, occupation: event.target.value || null })} /></Field>
              <Field label="Empleador"><input value={form.employerName ?? ''} disabled={locked} onChange={event => setForm({ ...form, employerName: event.target.value || null })} /></Field>
              <Field label="Cargo o función"><input value={form.workPosition ?? ''} disabled={locked} onChange={event => setForm({ ...form, workPosition: event.target.value || null })} /></Field>
              <Field label="Teléfono laboral"><input type="tel" value={form.workPhone ?? ''} disabled={locked} onChange={event => setForm({ ...form, workPhone: event.target.value || null })} /></Field>
              <Field label="Dirección laboral" wide><input value={form.workAddress ?? ''} disabled={locked} onChange={event => setForm({ ...form, workAddress: event.target.value || null })} /></Field>
            </div>
          </IntakeCollapsible>

          <IntakeCollapsible id="intake-lodge" icon="⌂" title="Presentación logial y antecedentes" note="Formulario auditable" complete={statusOf('lodge').complete} missing={statusOf('lodge').missing} open={isOpen('lodge')} onToggle={() => toggleSection('lodge')}>
            <div className="workshop-form-grid">
              <Field label="Logia/Taller que presenta"><input value={`${organizationDisplayName(selected.workshopName, selected.workshopNumber)}`} disabled /></Field>
              <Field label="Origen del candidato"><input value={originLabel(selectedOrigin, recommenders)} disabled /></Field>
              <Field label="Oriente"><input value={form.orient ?? ''} disabled={locked} onChange={event => setForm({ ...form, orient: event.target.value || null })} /></Field>
              <Field label="Fecha de insinuación *"><input type="date" value={form.insinuationDate} disabled={locked} onChange={event => setForm({ ...form, insinuationDate: event.target.value })} /></Field>
              <Field label="Presentación en 1.er grado"><input type="date" value={form.firstDegreePresentationDate ?? ''} min={form.insinuationDate} disabled={locked} onChange={event => setForm({ ...form, firstDegreePresentationDate: event.target.value || null })} /></Field>
              <Field label="Secretario responsable"><input value={form.responsibleSecretaryName ?? ''} disabled={locked} onChange={event => setForm({ ...form, responsibleSecretaryName: event.target.value || null })} /></Field>
              <div style={{ gridColumn: '1 / -1' }}>
                <div className="candidate-protected-notice">
                  <strong>Maestro/a patrocinante formal del Taller receptor</strong>
                  <p>Seleccione un Maestro/a activo del propio Taller. Este registro acredita el patrocinio institucional: es distinto del hermano que recomendó al candidato o de los nombres del formulario antiguo.</p>
                  {selected.organizationId ? <>
                    <label htmlFor="candidate-sponsor-filter">Buscar Maestro/a elegible</label>
                    <input id="candidate-sponsor-filter" type="search" maxLength={80} value={sponsorSearch} disabled={locked || !!sponsorConfirmedId || sponsorLoading || sponsorBusy}
                      onChange={event => { setSponsorSearch(event.target.value); setSponsorChoiceId('') }} placeholder="Filtrar por nombre" />
                    <label htmlFor="candidate-sponsor-id">Maestro/a del Taller *</label>
                    <select id="candidate-sponsor-id" value={sponsorChoiceId} disabled={locked || !!sponsorConfirmedId || sponsorLoading || sponsorBusy}
                      onChange={event => setSponsorChoiceId(event.target.value)}>
                      <option value="">Seleccione un Maestro/a patrocinante</option>
                      {sponsorConfirmedId && !eligibleSponsors.some(item => item.id === sponsorConfirmedId) &&
                        <option value={sponsorConfirmedId}>Patrocinio registrado (fuera de esta búsqueda)</option>}
                      {eligibleSponsors.map(item =>
                        <option key={item.id} value={item.id}>{item.name}</option>)}
                    </select>
                    {sponsorLoading && <small>Consultando el catálogo privado de este Taller…</small>}
                    {sponsorConfirmedId
                      ? <small role="status">Patrocinio institucional registrado. Su vigencia y grado se volverán a verificar antes de publicar; cualquier cambio de identidad requiere corrección formal auditada.</small>
                      : <button type="button" className="candidate-secondary-button" disabled={!sponsorChoiceId || locked || sponsorBusy || sponsorLoading}
                          onClick={() => void assignSponsor()}>{sponsorBusy ? 'Acreditando…' : 'Acreditar patrocinio formal'}</button>}
                  </> : <small>La ficha no identifica el Taller receptor. No se puede acreditar patrocinio sin ámbito institucional.</small>}
                </div>
              </div>
              <Field label="Presentantes — nombres del formulario legado *" wide><textarea rows={3} value={presentersText} disabled={locked} onChange={event => setPresentersText(event.target.value)} placeholder="Un nombre por línea (referencia histórica)" /></Field>
              <div className="candidate-protected-notice" style={{ gridColumn: '1 / -1' }}>El origen del candidato no constituye patrocinio. El Maestro/a patrocinante formal debe ser miembro activo del Taller receptor. La lista de nombres heredada es informativa: no acredita membresía ni autoriza la publicación; la validación institucional real se realiza en el backend.</div>
              <Field label="Resumen de entrevista" wide><textarea rows={5} value={form.interviewSummary ?? ''} disabled={locked} onChange={event => setForm({ ...form, interviewSummary: event.target.value || null })} /></Field>
              <Field label="Observaciones internas" wide><textarea rows={4} value={form.internalObservations ?? ''} disabled={locked} onChange={event => setForm({ ...form, internalObservations: event.target.value || null })} /></Field>
            </div>
            {!locked && selectedOrigin?.kind && <div className="workshop-form-actions">
              <ActionDrawer label="Corregir origen" tone="secondary" title="Corregir origen del candidato" description="El origen se registra una sola vez. Corregirlo exige un motivo y queda en la auditoría.">
                <form className="library-admin-form" onSubmit={correctOrigin}>
                  <label><span>Nuevo origen *</span>
                    <select required value={correction.kind} onChange={event => setCorrection({ ...correction, kind: event.target.value as CandidateOrigin['kind'], recommenderId: '', other: '' })}>
                      <option value="" disabled>Seleccione cómo llegó</option>
                      <option value="brother">Recomendado por un hermano</option>
                      <option value="internet">Página web / Internet</option>
                      <option value="social_media">Redes sociales</option>
                      <option value="other">Otro</option>
                    </select>
                  </label>
                  {correction.kind === 'brother' && <label><span>Hermano que lo recomienda *</span>
                    {<input type="search" maxLength={80} autoComplete="off" value={recommenderSearch}
                      onChange={event => { setRecommenderSearch(event.target.value); setCorrection({ ...correction, recommenderId: '' }) }}
                      placeholder="Busque por nombre (mínimo 3 caracteres, cualquier Taller)" />}
                    <select required value={correction.recommenderId} onChange={event => setCorrection({ ...correction, recommenderId: event.target.value })}>
                      <option value="" disabled>Elegir hermano activo</option>
                      {recommenders.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
                    </select>
                  </label>}
                  {correction.kind === 'other' && <label><span>Describa el caso *</span><input required maxLength={200} value={correction.other} onChange={event => setCorrection({ ...correction, other: event.target.value })} /></label>}
                  <label><span>Motivo de la corrección * (10 a 500 caracteres)</span><textarea required minLength={10} maxLength={500} rows={3} value={correction.reason} onChange={event => setCorrection({ ...correction, reason: event.target.value })} /></label>
                  <button className="candidate-primary-button" type="submit" disabled={busy}>Corregir origen</button>
                </form>
              </ActionDrawer>
            </div>}
          </IntakeCollapsible>

          <section id="intake-save" className="candidate-product-card workshop-save-bar">
            <div className="workshop-form-actions">
              <small>Al guardar, la ficha queda pendiente de Gran Secretaría. Guardar no publica ni inicia el cómputo de días.</small>
              <button className="candidate-primary-button" type="button" disabled={busy || locked} onClick={() => void save()}>{busy ? 'Guardando…' : profile ? 'Guardar cambios y reenviar' : 'Guardar y enviar a revisión'}</button>
            </div>
          </section>

          <IntakeCollapsible id="intake-photo" icon="◫" title="Fotografía tipo pasaporte" note="Almacenamiento privado" complete={statusOf('photo').complete} missing={statusOf('photo').missing} open={isOpen('photo')} onToggle={() => toggleSection('photo')} className="workshop-photo-section">
            <div className="workshop-photo-layout">
              <div className="candidate-passport-photo">{photoPreview || photoSrc ? <img src={photoPreview ?? photoSrc ?? ''} alt="Vista previa de fotografía tipo pasaporte" /> : <div className="workshop-photo-placeholder">Sin foto</div>}<small>{photoFile ? 'Vista previa · aún no guardada' : profile?.photoAvailable ? 'Fotografía vinculada' : 'Pendiente'}</small></div>
              <div>
                <p>La foto se vincula desde una versión documental JPEG/PNG, mínimo 500 × 500 píxeles y máximo 10 MB. En la demo QA permanece sólo durante esta sesión del navegador; en la instalación real completa el análisis antivirus y queda privada.</p>
                <label className="workshop-photo-version"><span>Seleccionar fotografía</span><input type="file" accept="image/jpeg,image/png" disabled={!profile || busy || locked} onChange={event => void selectPhoto(event.target.files?.[0] ?? null)} /></label>
                {photoFile && <small className="workshop-photo-file">{photoFile.name} · {formatBytes(photoFile.size)}</small>}
                <button className="candidate-secondary-button" type="button" disabled={!profile || !photoFile || busy || locked} onClick={() => void uploadPhoto()}>{busy ? 'Procesando…' : 'Subir y vincular fotografía'}</button>
                {!profile && <small className="workshop-help">Primero guarde la ficha antes de vincular la fotografía.</small>}
              </div>
            </div>
          </IntakeCollapsible>

          {profile ? <CandidateFormCapturePanel key={selected.ceremonyRequestId}
            requestId={selected.ceremonyRequestId} api={api} editable={!locked} />
            : <section className="candidate-product-card workshop-config-note">
                <div className="candidate-section-title"><span aria-hidden="true">⚙</span><h2>Campos adicionales configurables</h2></div>
                <p>Primero guarde la ficha institucional. Después podrá completar los campos adicionales vigentes sin alterar la identidad ni los antecedentes oficiales.</p>
              </section>}
        </>}
      </main>
    </section>
  </div>

  async function selectPhoto(file: File | null) {
    setError(null)
    if (photoPreview) URL.revokeObjectURL(photoPreview)
    setPhotoFile(null); setPhotoPreview(null)
    if (!file) return
    if (!['image/jpeg', 'image/png'].includes(file.type)) { setError('La fotografía debe estar en formato JPG o PNG.'); return }
    if (file.size > 10 * 1024 * 1024) { setError('La fotografía no puede superar 10 MB.'); return }
    try {
      const dimensions = await readImageDimensions(file)
      if (dimensions.width < 500 || dimensions.height < 500) { setError('La fotografía debe tener al menos 500 × 500 píxeles.'); return }
      setPhotoFile(file); setPhotoPreview(URL.createObjectURL(file))
    } catch { setError('No fue posible leer la fotografía seleccionada.') }
  }
}

function Field({ label, wide = false, children }: { label: string; wide?: boolean; children: React.ReactNode }) {
  return <label className={wide ? 'workshop-field wide' : 'workshop-field'}><span>{label}</span>{children}</label>
}

function profileToPayload(profile: CandidateIntakeProfile): CandidateIntakeUpsertPayload {
  return {
    firstNames: profile.firstNames,
    paternalSurname: profile.paternalSurname ?? '',
    maternalSurname: profile.maternalSurname,
    rutOrInstitutionalId: profile.rutOrInstitutionalId,
    birthDate: profile.birthDate,
    nationality: profile.nationality,
    civilStatus: profile.civilStatus,
    occupation: profile.occupation,
    employerName: profile.employerName,
    workAddress: profile.workAddress,
    workPosition: profile.workPosition,
    workPhone: profile.workPhone,
    phone: profile.phone,
    email: profile.email,
    address: profile.address,
    city: profile.city,
    orient: profile.orient,
    presenters: [...profile.presenters],
    insinuationDate: profile.insinuationDate,
    firstDegreePresentationDate: profile.firstDegreePresentationDate,
    responsibleSecretaryName: profile.responsibleSecretaryName,
    interviewSummary: profile.interviewSummary,
    internalObservations: profile.internalObservations,
  }
}

function parsePresenters(value: string) {
  return [...new Set(value.split(/[\n,;]+/).map(item => item.trim()).filter(Boolean))]
}

function statusLabel(value: string) {
  if (value === 'approved') return 'Aprobada / publicada'
  if (value === 'observed') return 'Observada por Gran Secretaría'
  if (value === 'rejected') return 'Rechazada'
  return 'Pendiente de Gran Secretaría'
}

function errorMessage(reason: unknown, fallback: string) {
  return reason instanceof Error ? reason.message : fallback
}

function chileToday() {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago', year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date())
  const values = Object.fromEntries(parts.map(part => [part.type, part.value]))
  return `${values.year}-${values.month}-${values.day}`
}

function formatDateOnly(value: string) {
  const [year, month, day] = value.split('-').map(Number)
  if (!year || !month || !day) return value
  return new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: 'America/Santiago' }).format(new Date(Date.UTC(year, month - 1, day, 12)))
}

function readImageDimensions(file: File): Promise<{ width: number; height: number }> {
  return new Promise((resolve, reject) => {
    const url = URL.createObjectURL(file)
    const image = new Image()
    image.onload = () => { const result = { width: image.naturalWidth, height: image.naturalHeight }; URL.revokeObjectURL(url); resolve(result) }
    image.onerror = () => { URL.revokeObjectURL(url); reject(new Error('invalid image')) }
    image.src = url
  })
}

function formatBytes(value: number) { return `${Math.max(1, Math.round(value / 1024))} KB` }
