import { useEffect, useState, type FormEvent } from 'react'
import { type AdmissionCaseDetail, type AdmissionProcedureAction, type AdmissionProcedureResponse, type PmgmApiClient } from './api/pmgmApi'
import { type MemberDirectoryItem, type MembershipApiClient } from './api/membershipApi'
import { chileCivilDate } from './admissionDates'
import { ActionDrawer } from './actionKit'
import { type DemoProfileKey } from './demoProfiles'
import { admissionVoteOutcome } from './admissionVotes'
import { FORCED_WITHDRAWAL_CAUSE_LABEL, evaluateForcedWithdrawalReinstatement, type ForcedWithdrawalCause } from './forcedWithdrawalReinstatement'

export default function AdmissionProcedurePanel({ api, membershipApi, admission, onRefresh, demoProfileKey }: { api: PmgmApiClient; membershipApi: MembershipApiClient; admission: AdmissionCaseDetail; onRefresh: () => Promise<void>; demoProfileKey?: DemoProfileKey }) {
  const [procedure, setProcedure] = useState<AdmissionProcedureResponse | null>(null)
  const [members, setMembers] = useState<MemberDirectoryItem[]>([])
  const [selectedMembers, setSelectedMembers] = useState<string[]>([])
  const [action, setAction] = useState<AdmissionProcedureAction | 'signature'>('decisiones/presentacion-primer-grado')
  const [date, setDate] = useState(chileCivilDate())
  const [source, setSource] = useState('')
  const [notes, setNotes] = useState('')
  const [approved, setApproved] = useState(true)
  const [votes, setVotes] = useState({ presentVoters: 0, votesInFavor: 0, votesAgainst: 0, whiteBallots: 0, blackBallots: 0 })
  const [rayamiento, setRayamiento] = useState(false)
  const [forced, setForced] = useState(false)
  const [recognized, setRecognized] = useState('unknown')
  const [ceremonyDate, setCeremonyDate] = useState('')
  const [cause, setCause] = useState<ForcedWithdrawalCause | ''>('')
  const [letterDate, setLetterDate] = useState('')
  const [duesPaid, setDuesPaid] = useState(false)
  const [chamberFavorable, setChamberFavorable] = useState(false)
  const [lodgeActive, setLodgeActive] = useState(true)
  const [grandMasterAuthorization, setGrandMasterAuthorization] = useState(false)
  const [hasForced, setHasForced] = useState(true)
  const [working, setWorking] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  useEffect(() => {
    let active = true
    setProcedure(null); setError(null)
    api.getAdmissionProcedure(admission.id, demoProfileKey).then(async value => {
      if (!active) return
      setProcedure(value)
      if (value.actions.canManageLodge) {
        const directory = await membershipApi.getMembers(admission.organizationId, { status: 'active', limit: 200 })
        if (active) setMembers(directory.items.filter(x => x.currentDegree === 'master' && x.membershipStatus === 'active'))
      }
    }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No fue posible consultar los requisitos.') })
    return () => { active = false }
  }, [api, membershipApi, admission, demoProfileKey])
  const declaredForced = admission.decisions.filter(x => x.decisionType === 'forced_withdrawal_declared').sort((a, b) => b.recordedAtUtc.localeCompare(a.recordedAtUtc))[0]
  useEffect(() => {
    if (declaredForced?.status !== 'approved') return
    try { const note = JSON.parse(declaredForced.notes ?? '{}') as { Cause?: string; cause?: string; LetterDate?: string; letterDate?: string }; setCause(current => current || (note.Cause ?? note.cause ?? '') as ForcedWithdrawalCause | ''); setLetterDate(current => current || note.LetterDate || note.letterDate || '') } catch { /* nota heredada sin formato */ }
  }, [declaredForced])
  const actions: Array<{ value: AdmissionProcedureAction | 'signature'; label: string }> = []
  if (procedure?.actions.canManageLodge) actions.push(
    { value: 'decisiones/presentacion-primer-grado', label: 'Lectura de solicitud en primer grado' },
    { value: 'comision-informacion', label: 'Nombrar comisión de tres Maestros' },
    { value: 'comision-informacion/conclusion', label: 'Registrar conclusión de comisión' },
    { value: 'decisiones/tercer-grado', label: 'Decisión de tercer grado (dos tercios)' },
    { value: 'decisiones/balotaje-primer-grado', label: 'Balotaje secreto de primer grado' })
  if (procedure?.actions.canReviewSignature) actions.push({ value: 'signature', label: 'Verificar firma manuscrita del original CRV' })
  if (procedure?.actions.canManageLodge) actions.push({ value: 'declaracion-retiro-forzoso', label: 'Declarar Carta de Retiro Forzoso (art. 2.2)' })
  if (procedure?.actions.canReviewArticle23 || procedure?.actions.canProvideGrandMasterDecision) actions.push({ value: 'revision-articulo-2-2', label: 'Reintegro tras Retiro Forzoso (art. 2.2)' })
  if (procedure?.actions.canReviewArticle23) actions.push({ value: 'revision-articulo-2-3', label: 'Revisión de impedimentos del art. 2.3' })
  if (procedure?.actions.canProvideGrandMasterDecision) actions.push(
    { value: 'decisiones/indulto-gran-maestria', label: 'Indulto de Gran Maestría' },
    ...(admission.admissionType === 'incorporation' ? [
      { value: 'decisiones/reconocimiento-regularidad' as const, label: 'Reconocimiento de regularidad' },
      { value: 'decisiones/gran-maestria-aceptacion-especial' as const, label: 'Aceptación especial de Gran Maestría' }] : []))
  const currentAction = actions.some(x => x.value === action) ? action : actions[0]?.value
  const isCommissionConclusion = currentAction === 'comision-informacion/conclusion'
  const latestLetter = [...admission.evidence].filter(x => x.evidenceType === 'withdrawal_letter').sort((a, b) => b.createdAtUtc.localeCompare(a.createdAtUtc) || b.id.localeCompare(a.id))[0]
  const submit = async (event: FormEvent) => {
    event.preventDefault(); if (!currentAction) return
    setWorking(true); setError(null); setMessage(null)
    try {
      if (currentAction === 'signature') {
        if (!latestLetter) throw new Error('Debe cargar la Carta de Retiro Voluntario vigente.')
        await api.reviewWithdrawalLetterSignature(admission.id, { evidenceId: latestLetter.id, status: approved ? 'approved' : 'rejected', asOfDate: date, sourceReference: source.trim(), notes: notes.trim() || null })
      } else await api.recordAdmissionProcedure(admission.id, currentAction, { asOfDate: date, appointmentDate: date, sourceReference: source.trim(), notes: isCommissionConclusion ? null : notes.trim() || null, status: approved ? 'approved' : 'rejected', approved, completed: approved, favorable: approved, ...votes, memberIds: selectedMembers, hasRayamiento: rayamiento, hasTribunalForcedWithdrawal: forced, cause: cause || undefined, hasForcedWithdrawal: currentAction === 'declaracion-retiro-forzoso' ? hasForced : undefined, letterDate: letterDate || undefined, duesPaid, chamberFavorableResolution: chamberFavorable, issuingLodgeActive: lodgeActive, grandMasterAuthorization, originObedienceRecognized: recognized === 'unknown' ? null : recognized === 'true' })
      await onRefresh(); setSource(''); setNotes(''); setMessage('Registro institucional guardado. Requisitos actualizados.')
    } catch (reason) { setError(reason instanceof Error ? reason.message : 'No fue posible registrar la decisión.') }
    finally { setWorking(false) }
  }
  const requestCeremony = async (event: FormEvent) => {
    event.preventDefault(); setWorking(true); setError(null); setMessage(null)
    try {
      const result = await api.createAdmissionCeremony(admission.id, { proposedDate: ceremonyDate, notes: notes.trim() || null })
      await onRefresh(); setMessage(result.alreadyCreated ? 'La solicitud de ceremonia ya estaba registrada.' : 'Solicitud enviada a revisión institucional. Gran Secretaría emitirá la autorización cuando corresponda.')
    } catch (reason) { setError(reason instanceof Error ? reason.message : 'No fue posible solicitar la ceremonia.') }
    finally { setWorking(false) }
  }
  return <section className="panel" aria-labelledby="admission-procedure-title"><h3 id="admission-procedure-title">Tramitación y decisiones</h3>
    <p>La lectura de primer grado precede a la decisión de tercer grado. El balotaje debe ser en una fecha posterior. Registre actas y conteos; nunca votos individuales. El resultado se calcula con los conteos.</p>
    {error && <div role="alert" className="error-banner">{error}</div>}{message && <div role="status" className="success-banner">{message}</div>}
    {procedure && <ul>{procedure.requirements.map(item => <li key={item.code}><strong>{item.status === 'approved' ? 'Cumple' : item.status === 'rejected' ? 'No cumple' : 'Pendiente'}</strong> · {item.reason}</li>)}</ul>}
    {admission.status !== 'resolved' && currentAction && <ActionDrawer label="Registrar actuación" keepOpen><form onSubmit={event => void submit(event)} className="form-grid">
      <label>Actuación<select value={currentAction} disabled={working} onChange={event => setAction(event.target.value as typeof action)}>{actions.map(item => <option key={item.value} value={item.value}>{item.label}</option>)}</select></label>
      <label>Fecha de actuación<input required type="date" max={chileCivilDate()} value={date} onChange={event => setDate(event.target.value)} /></label>
      <label>{isCommissionConclusion ? 'Acta donde se recibió el informe (opcional)' : 'Acta o resolución'}<input required={!isCommissionConclusion} maxLength={500} value={source} onChange={event => setSource(event.target.value)} /></label>
      {isCommissionConclusion ? <p>El informe de la comisión queda solo en el Taller: a la Orden solo se registra si fue favorable o no. Un informe desfavorable es solo informativo; la Cámara de Tercer Grado igual decide.</p> : <label>Observaciones<input maxLength={2000} value={notes} onChange={event => setNotes(event.target.value)} /></label>}
      {currentAction === 'comision-informacion' ? <fieldset><legend>Tres Maestros del Taller</legend><p>El servidor comprobará su pertenencia y grado en la fecha del nombramiento.</p>{members.map(member => <label key={member.memberId}><input type="checkbox" checked={selectedMembers.includes(member.memberId)} onChange={event => setSelectedMembers(event.target.checked ? [...selectedMembers, member.memberId] : selectedMembers.filter(id => id !== member.memberId))} />{member.displayName}</label>)}<span>{selectedMembers.length} de 3 seleccionados</span></fieldset> : currentAction === 'declaracion-retiro-forzoso' ? <fieldset><legend>Carta de Retiro Forzoso (art. 2.2)</legend><label><input type="checkbox" checked={hasForced} onChange={event => setHasForced(event.target.checked)} />La persona tiene una Carta de Retiro Forzoso</label>{hasForced ? <><label>Causa de la carta<select required value={cause} onChange={event => setCause(event.target.value as ForcedWithdrawalCause | '')}><option value="">Seleccione</option>{(Object.keys(FORCED_WITHDRAWAL_CAUSE_LABEL) as ForcedWithdrawalCause[]).map(code => <option key={code} value={code}>{FORCED_WITHDRAWAL_CAUSE_LABEL[code]}</option>)}</select></label><label>Fecha de la carta<input required type="date" max={chileCivilDate()} value={letterDate} onChange={event => setLetterDate(event.target.value)} /></label><p>Régimen Interior revisará el cumplimiento del art. 2.2 antes de que el expediente avance.</p></> : <p>Se deja constancia de que no tiene carta.</p>}</fieldset> : currentAction === 'revision-articulo-2-2' ? <fieldset><legend>Carta de Retiro Forzoso (art. 2.2)</legend><label>Causa de la carta<select required value={cause} onChange={event => setCause(event.target.value as ForcedWithdrawalCause | '')}><option value="">Seleccione</option>{(Object.keys(FORCED_WITHDRAWAL_CAUSE_LABEL) as ForcedWithdrawalCause[]).map(code => <option key={code} value={code}>{FORCED_WITHDRAWAL_CAUSE_LABEL[code]}</option>)}</select></label><label>Fecha de la carta<input required type="date" max={chileCivilDate()} value={letterDate} onChange={event => setLetterDate(event.target.value)} /></label>{cause === 'non_payment' && <label><input type="checkbox" checked={duesPaid} onChange={event => setDuesPaid(event.target.checked)} />Cuotas adeudadas canceladas (art. 4.4)</label>}{cause === 'lack_of_masonic_spirit' && <label><input type="checkbox" checked={chamberFavorable} onChange={event => setChamberFavorable(event.target.checked)} />Resolución favorable de la Cámara del Medio que emitió la carta</label>}{procedure?.actions.canProvideGrandMasterDecision && <><label><input type="checkbox" checked={grandMasterAuthorization} onChange={event => setGrandMasterAuthorization(event.target.checked)} />Autorización del Gran Maestro (dos años y Taller emisor inactivo)</label>{grandMasterAuthorization && <label><input type="checkbox" checked={!lodgeActive} onChange={event => setLodgeActive(!event.target.checked)} />El Taller que emitió la carta no está en actividad</label>}</>}{cause && letterDate && <p>{evaluateForcedWithdrawalReinstatement({ cause, letterDate, duesPaid, chamberFavorableResolution: chamberFavorable, issuingLodgeActive: lodgeActive, grandMasterAuthorization }, date).reason}</p>}</fieldset> : currentAction === 'revision-articulo-2-3' ? <fieldset><legend>Impedimentos comprobados</legend><label><input type="checkbox" checked={rayamiento} onChange={event => setRayamiento(event.target.checked)} />Pena de rayamiento</label><label><input type="checkbox" checked={forced} onChange={event => setForced(event.target.checked)} />Retiro forzoso impuesto por Tribunal</label>{admission.admissionType === 'incorporation' && <label>Obediencia de origen reconocida como regular<select value={recognized} onChange={event => setRecognized(event.target.value)}><option value="unknown">Sin verificar</option><option value="true">Sí, acreditado en la fuente</option><option value="false">No, requiere Gran Maestría</option></select></label>}</fieldset> : currentAction === 'decisiones/tercer-grado' || currentAction === 'decisiones/balotaje-primer-grado' ? <fieldset><legend>{currentAction === 'decisiones/tercer-grado' ? 'Votación a mano alzada (dos tercios de los Maestros presentes)' : 'Balotaje secreto con balotas (tres o más negras rechazan)'}</legend>{([['presentVoters', currentAction === 'decisiones/tercer-grado' ? 'Maestros presentes' : 'Hermanos que participaron'], ...(currentAction === 'decisiones/tercer-grado' ? [['votesInFavor', 'A favor'], ['votesAgainst', 'En contra']] : [['whiteBallots', 'Balotas blancas'], ['blackBallots', 'Balotas negras']])] as Array<[keyof typeof votes, string]>).map(([key, label]) => <label key={key}>{label}<input required type="number" min={0} value={votes[key]} onChange={event => setVotes({ ...votes, [key]: Math.max(0, Math.floor(Number(event.target.value)) || 0) })} /></label>)}<output>Resultado: {admissionVoteOutcome(currentAction, votes).text}</output></fieldset> : <label>Resultado<select value={String(approved)} onChange={event => setApproved(event.target.value === 'true')}>{isCommissionConclusion ? <><option value="true">Informe favorable</option><option value="false">Informe desfavorable</option></> : <><option value="true">Aprobado / verificado</option><option value="false">Rechazado / no verificado</option></>}</select></label>}
      <button type="submit" className="primary-button" disabled={working || (!source.trim() && !isCommissionConclusion) || (currentAction === 'comision-informacion' && selectedMembers.length !== 3) || ((currentAction === 'revision-articulo-2-2' || (currentAction === 'declaracion-retiro-forzoso' && hasForced)) && (!cause || !letterDate)) || ((currentAction === 'decisiones/tercer-grado' || currentAction === 'decisiones/balotaje-primer-grado') && !admissionVoteOutcome(currentAction, votes).valid)}>Registrar actuación</button>
    </form></ActionDrawer>}
    {admission.status !== 'resolved' && procedure?.actions.canManageLodge && <ActionDrawer label="Solicitar ceremonia" disabled={!procedure.canProceedToCeremonyRequest} keepOpen><form onSubmit={event => void requestCeremony(event)} className="form-grid"><label>Fecha propuesta de ceremonia<input required type="date" value={ceremonyDate} onChange={event => setCeremonyDate(event.target.value)} /></label><button className="primary-button" type="submit" disabled={working || !ceremonyDate || !procedure.canProceedToCeremonyRequest}>Solicitar ceremonia</button><small>Se habilita al cumplir los requisitos. La materialización requiere autorización, Plancha y Tenida cerrada con acta y extracto.</small></form></ActionDrawer>}
    <details><summary>Historial de actuaciones</summary><ul>{admission.decisions.map(item => <li key={item.id}>{item.asOfDate} · {historyLabel(item.decisionType)} · {item.status} · {item.sourceReference ?? 'Sin referencia'}</li>)}</ul></details>
  </section>
}

function historyLabel(code: string) {
  if (code.startsWith('withdrawal_letter_handwritten_signature:')) return 'Firma manuscrita de CRV'
  if (code.startsWith('evidence_review:')) return 'Revisión documental'
  const labels: Record<string, string> = { forced_withdrawal_declared: 'Carta de Retiro Forzoso declarada', article_2_2_review: 'Reintegro tras Retiro Forzoso', article_2_3_review: 'Revisión de impedimentos', lodge_first_degree_presentation: 'Lectura en primer grado', lodge_third_degree_approval: 'Decisión de tercer grado', lodge_first_degree_ballot: 'Balotaje de primer grado', information_commission_appointed: 'Nombramiento de comisión', information_commission_completed: 'Conclusión de comisión', grand_master_pardon: 'Indulto', grand_master_regularity_recognition: 'Reconocimiento de regularidad', grand_master_special_acceptance: 'Aceptación especial', ceremony_request_created: 'Solicitud de ceremonia', membership_materialized: 'Pertenencia materializada' }
  return labels[code] ?? 'Actuación institucional'
}
