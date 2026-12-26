import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { type AdvancementAnnexSubmission, type AdvancementDispensationType, type AdvancementDispensationView, type AdvancementRequestItem, type PmgmApiClient } from './api/pmgmApi'
import { type MemberDirectoryItem, type MembershipApiClient } from './api/membershipApi'
import { ActionDrawer } from './actionKit'
import { ceremonyTypeLabel } from './ceremonyTypes'
import { evaluateChamberVote } from './chamberVote'

type AdvancementType = 'wage_increase' | 'exaltation'

const STATUS_LABEL: Record<string, string> = {
  draft: 'Borrador', under_review: 'Enviada a Gran Secretaría', eligible: 'Con requisitos al día', observed: 'Observada',
  rejected: 'Rechazada', authorized: 'Autorizada', completed: 'Cerrada',
}
const DEGREE_FOR: Record<AdvancementType, string> = { wage_increase: 'apprentice', exaltation: 'fellowcraft' }
const DEGREE_NUMBER: Record<AdvancementType, number> = { wage_increase: 1, exaltation: 2 }

export function dispensationLabel(status?: string | null) {
  if (!status || status === 'not_requested') return ''
  const label: Record<string, string> = { council_approved: 'declarada por el Taller, pendiente de Régimen Interior', approved: 'aprobada por Régimen Interior', rejected: 'rechazada por Régimen Interior' }
  return ` · dispensa art. 3.4 ${label[status] ?? status}`
}

/** El Venerable ve todas las solicitudes del Taller en solo lectura; las que esperan su confirmación van primero. */
export function venerableRequestList(items: AdvancementRequestItem[]) {
  const pending = (item: AdvancementRequestItem) => item.status === 'draft' && !item.venerableConfirmed
  return [...items.filter(pending), ...items.filter(item => !pending(item))]
}

export function advancementStatusLabel(status: string) { return STATUS_LABEL[status] ?? status }

const ANNEX_STATUS_LABEL: Record<string, string> = { not_registered: 'sin registrar', pending: 'pendiente de verificación de Gran Secretaría', approved: 'verificados por Gran Secretaría', observed: 'observados por Gran Secretaría' }
export function annexesStatusLabel(status?: string | null) { return ANNEX_STATUS_LABEL[status ?? 'not_registered'] ?? status ?? '' }

/** Anexos del protocolo de ceremonias 2026: la Secretaría del Taller informa qué comprobantes adjunta; Gran Secretaría los verifica. */
function AnnexChecklist({ item, working, onSave }: { item: AdvancementRequestItem; working: boolean; onSave: (annexes: AdvancementAnnexSubmission[]) => void }) {
  const annexes = item.annexes ?? []
  const [draft, setDraft] = useState<Record<string, { present: boolean; reference: string }>>(() =>
    Object.fromEntries(annexes.map(a => [a.code, { present: a.present, reference: a.reference ?? '' }])))
  if (annexes.length === 0) return null
  const missing = annexes.filter(a => a.required && !draft[a.code]?.present).length
  return <fieldset className="advancement-annexes">
    <legend>Anexos del protocolo · {annexesStatusLabel(item.annexesStatus)}</legend>
    {annexes.map(a => <div className="field" key={a.code}>
      <label className="checkbox-field"><input type="checkbox" checked={draft[a.code]?.present ?? false}
        onChange={event => setDraft(current => ({ ...current, [a.code]: { present: event.target.checked, reference: current[a.code]?.reference ?? '' } }))} />
        <span>{a.label}{a.required ? '' : ` (${a.condition ?? 'condicional'})`}</span></label>
      {draft[a.code]?.present && <input aria-label={`Referencia: ${a.label}`} maxLength={500} placeholder="N.º de comprobante o referencia del documento"
        value={draft[a.code]?.reference ?? ''} onChange={event => setDraft(current => ({ ...current, [a.code]: { present: true, reference: event.target.value } }))} />}
    </div>)}
    <p className="muted">{missing === 0 ? 'Todos los anexos obligatorios están informados.' : `Faltan ${missing} anexo(s) obligatorio(s).`} La Plancha de Autorización se emite solo con los anexos verificados por Gran Secretaría.</p>
    <button className="secondary-action" type="button" disabled={working}
      onClick={() => onSave(annexes.map(a => ({ code: a.code, present: draft[a.code]?.present ?? false, reference: draft[a.code]?.present ? (draft[a.code]?.reference.trim() || null) : null })))}>Guardar anexos</button>
  </fieldset>
}

function toMessage(reason: unknown) {
  if (reason instanceof Error) return reason.message
  return 'No fue posible completar la operación.'
}


export const DISPENSATION_TYPE_LABEL: Record<AdvancementDispensationType, string> = {
  meeting_attendance: 'Asistencia a tenidas', instruction_attendance: 'Asistencia a instrucciones',
  work_papers: 'Planchas de trabajo', seniority_months: 'Permanencia en el grado',
}
export function dispensationTypesLabel(types?: AdvancementDispensationType[]) { return (types ?? []).map(x => DISPENSATION_TYPE_LABEL[x] ?? x).join(', ') }

/** Dispensa del Art. 3.4 como dato de texto de la solicitud (Formulario oficial): la declara la Secretaría y la revisa Régimen Interior. */
function DispensationBox({ item, api, working, onChanged }: { item: AdvancementRequestItem; api: PmgmApiClient; working: boolean; onChanged: () => Promise<void> }) {
  const [view, setView] = useState<AdvancementDispensationView | null>(null)
  const [open, setOpen] = useState(false)
  const [instance, setInstance] = useState('Cámara del Medio')
  const [actaNumber, setActaNumber] = useState('')
  const [approvalDate, setApprovalDate] = useState('')
  const [types, setTypes] = useState<AdvancementDispensationType[]>([])
  const [text, setText] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const load = useCallback(async () => { try { setView(await api.getAdvancementDispensation(item.id)) } catch (reason) { setError(toMessage(reason)) } }, [api, item.id])
  useEffect(() => { void load() }, [load, item.dispensationStatus])
  const declared = !!view && view.status !== 'not_requested'
  const startEdit = () => {
    if (view?.plainText) { setInstance(view.instance ?? 'Cámara del Medio'); setActaNumber(view.actaNumber ?? ''); setApprovalDate(view.approvalDate ?? ''); setTypes(view.types ?? []); setText(view.text ?? '') }
    setOpen(true)
  }
  const act = async (action: () => Promise<unknown>) => {
    setBusy(true); setError(null)
    try { await action(); setOpen(false); await onChanged(); await load() } catch (reason) { setError(toMessage(reason)) } finally { setBusy(false) }
  }
  const toggle = (type: AdvancementDispensationType) => setTypes(current => current.includes(type) ? current.filter(x => x !== type) : [...current, type])
  const save = (event: FormEvent) => { event.preventDefault(); void act(() => api.declareAdvancementDispensation(item.id, { instance, actaNumber, approvalDate, types, requirementAndReduction: text })) }
  const statusText = view?.status === 'approved' ? 'aprobada por Régimen Interior' : view?.status === 'rejected' ? 'rechazada por Régimen Interior: corríjala o retírela' : 'pendiente de revisión de Régimen Interior'
  return <div className="dispensation-box" aria-label="Dispensa del artículo 3.4">
    <strong>Dispensa (art. 3.4 del Reglamento)</strong>
    {error && <p role="alert" className="error-banner">{error}</p>}
    {declared && view?.plainText && !open && <>
      <p className="muted">{view.instance} · acta {view.actaNumber} · {view.approvalDate} · {dispensationTypesLabel(view.types)}</p>
      <p>{view.text}</p>
      <p className="muted">Estado: {statusText}.{view.resolutionReference ? ` Resolución: ${view.resolutionReference}.` : ''}</p>
      {view.status !== 'approved' && <div className="row-actions">
        <button className="secondary-action" type="button" disabled={busy || working} onClick={startEdit}>Corregir dispensa</button>
        <button className="secondary-action" type="button" disabled={busy || working} onClick={() => void act(() => api.withdrawAdvancementDispensation(item.id))}>Retirar dispensa</button></div>}
    </>}
    {!declared && !open && <><p className="muted">¿La Cámara del Medio otorgó una dispensa? Decláresela aquí, igual que en el Formulario de Solicitud de Ceremonias; Régimen Interior la revisa.</p>
      <button className="secondary-action" type="button" disabled={busy || working} onClick={startEdit}>Declarar dispensa</button></>}
    {open && <form className="stack" onSubmit={save}>
      <label className="field"><span>Instancia que la otorgó</span><input required minLength={3} maxLength={100} value={instance} onChange={event => setInstance(event.target.value)} /></label>
      <label className="field"><span>Acta n.°</span><input required maxLength={50} value={actaNumber} onChange={event => setActaNumber(event.target.value)} /></label>
      <label className="field"><span>Fecha de la dispensa</span><input required type="date" value={approvalDate} onChange={event => setApprovalDate(event.target.value)} /></label>
      <fieldset className="field"><legend>Tipo de requisito dispensado</legend>
        {(Object.keys(DISPENSATION_TYPE_LABEL) as AdvancementDispensationType[]).map(type => <label key={type}><input type="checkbox" checked={types.includes(type)} onChange={() => toggle(type)} /> {DISPENSATION_TYPE_LABEL[type]}</label>)}</fieldset>
      <label className="field"><span>Requisito dispensado y reducción autorizada</span><textarea required minLength={5} maxLength={2000} rows={3} value={text} onChange={event => setText(event.target.value)} placeholder="Ej.: Se dispensa la asistencia a tenidas a un 50 %" /></label>
      <div className="row-actions"><button className="primary-button" type="submit" disabled={busy || working || types.length === 0}>Guardar dispensa</button>
        <button className="secondary-action" type="button" disabled={busy} onClick={() => setOpen(false)}>Cancelar</button></div>
    </form>}
  </div>
}

/**
 * Solicitud de autorización de ceremonia de Aumento de Salario o Exaltación.
 * La Secretaría del Taller la prepara (borrador) y la envía; el Venerable Maestro confirma el acuerdo del Taller.
 */
export default function AdvancementRequestPanel({ api, membershipApi, mode }: { api: PmgmApiClient; membershipApi: MembershipApiClient; mode: 'secretary' | 'venerable' }) {
  const [organizationId, setOrganizationId] = useState<string | null>(null)
  const [items, setItems] = useState<AdvancementRequestItem[]>([])
  const [members, setMembers] = useState<MemberDirectoryItem[]>([])
  const [loading, setLoading] = useState(true)
  const [working, setWorking] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [type, setType] = useState<AdvancementType>('wage_increase')
  const [memberId, setMemberId] = useState('')
  const [agreement, setAgreement] = useState('')
  const [chamberDate, setChamberDate] = useState('')
  const [presentMasters, setPresentMasters] = useState('')
  const [votesInFavor, setVotesInFavor] = useState('')
  const [votesAgainst, setVotesAgainst] = useState('')
  const [proposedDate, setProposedDate] = useState('')
  const [notes, setNotes] = useState('')

  const load = useCallback(async (orgId: string) => {
    const response = await api.getAdvancementRequests(orgId)
    setItems(response.items)
  }, [api])

  useEffect(() => {
    let active = true
    ;(async () => {
      try {
        const options = await api.getOrganizationOptions()
        const workshop = options.items.find(item => item.type === 'workshop')
        if (!workshop) { if (active) setLoading(false); return }
        if (!active) return
        setOrganizationId(workshop.id)
        await load(workshop.id)
        if (mode === 'secretary') {
          const directory = await membershipApi.getMembers(workshop.id, { status: 'active', limit: 250 })
          if (active) setMembers(directory.items)
        }
      } catch (reason) { if (active) setError(toMessage(reason)) }
      finally { if (active) setLoading(false) }
    })()
    return () => { active = false }
  }, [api, membershipApi, load, mode])

  const run = async (action: () => Promise<unknown>, success: string) => {
    if (!organizationId) return
    setWorking(true); setError(null); setMessage(null)
    try { await action(); await load(organizationId); setMessage(success) }
    catch (reason) { setError(toMessage(reason)) }
    finally { setWorking(false) }
  }

  const eligibleMembers = members.filter(member => member.currentDegree === DEGREE_FOR[type])
  const selected = members.find(member => member.memberId === memberId)

  const create = (event: FormEvent) => {
    event.preventDefault()
    if (!organizationId || !selected) return
    void run(async () => {
      await api.createAdvancementRequest({
        organizationId, ceremonyType: type, memberId: selected.memberId, memberName: selected.displayName,
        proposedDate: proposedDate || null, notes: notes.trim() || null, lodgeAgreementReference: agreement.trim(), chamberApprovalDate: chamberDate,
        presentMasters: Number(presentMasters), votesInFavor: Number(votesInFavor), votesAgainst: Number(votesAgainst),
        currentDegree: DEGREE_NUMBER[type], memberStartDate: selected.startDate,
      })
      setMemberId(''); setAgreement(''); setChamberDate(''); setPresentMasters(''); setVotesInFavor(''); setVotesAgainst(''); setProposedDate(''); setNotes('')
    }, 'Solicitud guardada como borrador. Falta la confirmación del Venerable Maestro para poder enviarla.')
  }

  if (loading) return null
  if (!organizationId && !error) return null
  const visible = mode === 'venerable' ? venerableRequestList(items) : items

  return <section className="panel advancement-requests" aria-label="Solicitudes de Aumento de Salario y Exaltación">
    <div className="panel-heading">
      <div>
        <h2>{mode === 'secretary' ? 'Solicitar autorización de ceremonia' : 'Solicitudes de ascenso del Taller'}</h2>
        <p>{mode === 'secretary'
          ? 'Aumento de Salario y Exaltación. La solicitud se guarda como borrador, el Venerable Maestro confirma el acuerdo del Taller y recién entonces se envía a Gran Secretaría.'
          : 'Confirma que el acuerdo del Taller consta en acta; sin tu confirmación la Secretaría no puede enviar la solicitud. Abajo sigues, en solo lectura, las solicitudes ya enviadas, observadas o resueltas.'}</p>
      </div>
      {mode === 'secretary' && <ActionDrawer label="Solicitar autorización de ceremonia" title="Solicitar autorización de ceremonia" description="Aumento de Salario o Exaltación de un Hermano del Taller." wide>
        <form className="stack" onSubmit={create}>
          <label className="field"><span>Ceremonia</span>
            <select value={type} onChange={event => { setType(event.target.value as AdvancementType); setMemberId('') }}>
              <option value="wage_increase">{ceremonyTypeLabel('wage_increase')} (Aprendiz → Compañero)</option>
              <option value="exaltation">{ceremonyTypeLabel('exaltation')} (Compañero → Maestro)</option>
            </select></label>
          <label className="field"><span>Hermano</span>
            <select required value={memberId} onChange={event => setMemberId(event.target.value)}>
              <option value="">Selecciona…</option>
              {eligibleMembers.map(member => <option key={member.memberId} value={member.memberId}>{member.displayName}</option>)}
            </select></label>
          <p className="muted">Grado actual: {type === 'wage_increase' ? 'Aprendiz' : 'Compañero'} · grado solicitado: {type === 'wage_increase' ? 'Compañero' : 'Maestro'}.</p>
          <label className="field"><span>Fecha de aprobación en Cámara del Medio</span>
            <input required type="date" value={chamberDate} onChange={event => setChamberDate(event.target.value)} /></label>
          <fieldset className="field chamber-vote"><legend>Votación a mano alzada en Cámara del Medio (2/3 de los Maestros asistentes)</legend>
            <label><span>Maestros presentes</span><input required type="number" min={1} value={presentMasters} onChange={event => setPresentMasters(event.target.value)} /></label>
            <label><span>Votos a favor</span><input required type="number" min={0} value={votesInFavor} onChange={event => setVotesInFavor(event.target.value)} /></label>
            <label><span>Votos en contra</span><input required type="number" min={0} value={votesAgainst} onChange={event => setVotesAgainst(event.target.value)} /></label>
            {presentMasters !== '' && votesInFavor !== '' && votesAgainst !== '' && (() => { const vote = evaluateChamberVote(Number(presentMasters), Number(votesInFavor), Number(votesAgainst)); return <small role="status" className={vote.valid && vote.approved ? 'requirement-ok' : 'requirement-blocked'}>{vote.reason}</small> })()}
          </fieldset>
          <label className="field"><span>Acta n.° / referencia del acuerdo del Taller</span>
            <input required minLength={3} maxLength={500} value={agreement} onChange={event => setAgreement(event.target.value)} placeholder="Ej.: Acta de tenida regular del 12 de diciembre" /></label>
          <label className="field"><span>Fecha propuesta (opcional)</span>
            <input type="date" value={proposedDate} onChange={event => setProposedDate(event.target.value)} /></label>
          <label className="field"><span>Observaciones (opcional)</span>
            <textarea rows={3} maxLength={500} value={notes} onChange={event => setNotes(event.target.value)} /></label>
          <p className="muted">Asistencias, instrucciones y planchas se revisan automáticamente antes de enviar. Si falta algo, la solicitud queda en borrador, salvo que declares una dispensa del artículo 3.4 otorgada por la Cámara del Medio (la declaras en la solicitud ya creada), que Régimen Interior revisa. Los comprobantes y anexos del protocolo se agregan en la etapa de revisión.</p>
          <button className="primary-button" type="submit" disabled={working || !selected}>Guardar borrador</button>
        </form>
      </ActionDrawer>}
    </div>
    {error && <div className="error-banner" role="alert"><strong>Operación no completada.</strong><span>{error}</span></div>}
    {message && <div className="success-banner" role="status">{message}</div>}
    {visible.length === 0
      ? <p className="muted">{mode === 'secretary' ? 'Aún no hay solicitudes de ascenso en este Taller.' : 'Aún no hay solicitudes de ascenso en este Taller.'}</p>
      : <ul className="advancement-request-list">
        {visible.map(item => <li key={item.id}>
          <div>
            <strong>{item.memberName}</strong> · {ceremonyTypeLabel(item.ceremonyType)}
            <div className="muted">{advancementStatusLabel(item.status)}{item.agreementReference ? ` · ${item.agreementReference}` : ''}{item.chamberApprovalDate ? ` · Cámara del Medio ${item.chamberApprovalDate}` : ''}{item.chamberVote ? ` · votos ${item.chamberVote.votesInFavor} a favor, ${item.chamberVote.votesAgainst} en contra de ${item.chamberVote.presentMasters} Maestros` : ''}{dispensationLabel(item.dispensationStatus)}{item.status === 'draft' ? (item.venerableConfirmed ? ' · acuerdo confirmado por el Venerable' : ' · falta confirmación del Venerable') : ''}</div>
          </div>
          <div className="row-actions">
            {mode === 'venerable' && item.status === 'draft' && !item.venerableConfirmed &&
              <button className="primary-button" type="button" disabled={working} onClick={() => void run(() => api.confirmAdvancementAgreement(item.id), 'Acuerdo confirmado. La Secretaría ya puede enviar la solicitud.')}>Confirmar acuerdo del Taller</button>}
            {mode === 'secretary' && item.status === 'observed' &&
              <button className="primary-button" type="button" disabled={working} onClick={() => void run(() => api.submitAdvancementRequest(item.id), 'Solicitud corregida y reenviada a Gran Secretaría.')}>Reenviar a Gran Secretaría</button>}
            {mode === 'secretary' && item.status === 'draft' &&
              <button className="primary-button" type="button" disabled={working || !item.venerableConfirmed} onClick={() => void run(() => api.submitAdvancementRequest(item.id), 'Solicitud enviada a Gran Secretaría.')}>Enviar a Gran Secretaría</button>}
          </div>
          {item.status === 'observed' && item.reviewNote && <p role="alert" className="advancement-observation"><strong>{item.reviewAction === 'request_antecedents' ? 'Gran Secretaría solicita antecedentes:' : 'Gran Secretaría observó la solicitud:'}</strong> {item.reviewNote}</p>}
          {mode === 'secretary' && ['draft', 'observed'].includes(item.status) &&
            <DispensationBox item={item} api={api} working={working} onChanged={async () => { if (organizationId) await load(organizationId) }} />}
          {mode === 'secretary' && !['rejected', 'authorized', 'completed'].includes(item.status) &&
            <AnnexChecklist key={`${item.id}-${item.annexesStatus}`} item={item} working={working}
              onSave={annexes => void run(() => api.registerAdvancementAnnexes(item.id, annexes), 'Anexos guardados.')} />}
        </li>)}
      </ul>}
  </section>
}
