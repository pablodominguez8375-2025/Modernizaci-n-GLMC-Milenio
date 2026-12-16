import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { type AdvancementRequestItem, type PmgmApiClient } from './api/pmgmApi'
import { type MemberDirectoryItem, type MembershipApiClient } from './api/membershipApi'
import { ActionDrawer } from './actionKit'
import { ceremonyTypeLabel } from './ceremonyTypes'

type AdvancementType = 'wage_increase' | 'exaltation'

const STATUS_LABEL: Record<string, string> = {
  draft: 'Borrador', under_review: 'Enviada a Gran Secretaría', eligible: 'Con requisitos al día', observed: 'Observada',
  rejected: 'Rechazada', authorized: 'Autorizada', completed: 'Cerrada',
}
const DEGREE_FOR: Record<AdvancementType, string> = { wage_increase: 'apprentice', exaltation: 'fellowcraft' }
const DEGREE_NUMBER: Record<AdvancementType, number> = { wage_increase: 1, exaltation: 2 }

export function advancementStatusLabel(status: string) { return STATUS_LABEL[status] ?? status }

function toMessage(reason: unknown) {
  if (reason instanceof Error) return reason.message
  return 'No fue posible completar la operación.'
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
  const [dispensed, setDispensed] = useState(false)
  const [dispRequirement, setDispRequirement] = useState('')
  const [dispReduction, setDispReduction] = useState('')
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
        dispensationRequirement: dispensed ? dispRequirement.trim() : null, dispensationReduction: dispensed ? dispReduction.trim() : null,
        currentDegree: DEGREE_NUMBER[type],
      })
      setMemberId(''); setAgreement(''); setChamberDate(''); setDispensed(false); setDispRequirement(''); setDispReduction(''); setProposedDate(''); setNotes('')
    }, 'Solicitud guardada como borrador. Falta la confirmación del Venerable Maestro para poder enviarla.')
  }

  if (loading) return null
  if (!organizationId && !error) return null
  const visible = mode === 'venerable' ? items.filter(item => item.status === 'draft' && !item.venerableConfirmed) : items

  return <section className="panel advancement-requests" aria-label="Solicitudes de Aumento de Salario y Exaltación">
    <div className="panel-heading">
      <div>
        <h2>{mode === 'secretary' ? 'Solicitar autorización de ceremonia' : 'Acuerdos de ascenso por confirmar'}</h2>
        <p>{mode === 'secretary'
          ? 'Aumento de Salario y Exaltación. La solicitud se guarda como borrador, el Venerable Maestro confirma el acuerdo del Taller y recién entonces se envía a Gran Secretaría.'
          : 'Confirma que el acuerdo del Taller consta en acta. Sin tu confirmación la Secretaría no puede enviar la solicitud.'}</p>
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
          <label className="field"><span>Acta n.° / referencia del acuerdo del Taller</span>
            <input required minLength={3} maxLength={500} value={agreement} onChange={event => setAgreement(event.target.value)} placeholder="Ej.: Acta de tenida regular del 12 de diciembre" /></label>
          <label className="field checkbox-field"><input type="checkbox" checked={dispensed} onChange={event => setDispensed(event.target.checked)} /><span>La Cámara del Medio otorgó una dispensa (artículo 3.4 del Reglamento General)</span></label>
          {dispensed && <>
            <label className="field"><span>Requisito objeto de la dispensa</span>
              <input required maxLength={300} value={dispRequirement} onChange={event => setDispRequirement(event.target.value)} placeholder="Ej.: asistencia a tenidas de 1.er grado" /></label>
            <label className="field"><span>Reducción autorizada (hasta 50 %)</span>
              <input required maxLength={300} value={dispReduction} onChange={event => setDispReduction(event.target.value)} placeholder="Ej.: 40 % del requisito" /></label>
          </>}
          <label className="field"><span>Fecha propuesta (opcional)</span>
            <input type="date" value={proposedDate} onChange={event => setProposedDate(event.target.value)} /></label>
          <label className="field"><span>Observaciones (opcional)</span>
            <textarea rows={3} maxLength={500} value={notes} onChange={event => setNotes(event.target.value)} /></label>
          <p className="muted">Asistencias, instrucciones y planchas se revisan automáticamente antes de enviar. Si falta algo, la solicitud queda en borrador, salvo que la Cámara del Medio haya otorgado una dispensa: en ese caso Gran Secretaría la resuelve. Los comprobantes y anexos del protocolo se agregan en la etapa de revisión.</p>
          <button className="primary-button" type="submit" disabled={working || !selected}>Guardar borrador</button>
        </form>
      </ActionDrawer>}
    </div>
    {error && <div className="error-banner" role="alert"><strong>Operación no completada.</strong><span>{error}</span></div>}
    {message && <div className="success-banner" role="status">{message}</div>}
    {visible.length === 0
      ? <p className="muted">{mode === 'secretary' ? 'Aún no hay solicitudes de ascenso en este Taller.' : 'No hay acuerdos pendientes de tu confirmación.'}</p>
      : <ul className="advancement-request-list">
        {visible.map(item => <li key={item.id}>
          <div>
            <strong>{item.memberName}</strong> · {ceremonyTypeLabel(item.ceremonyType)}
            <div className="muted">{advancementStatusLabel(item.status)}{item.agreementReference ? ` · ${item.agreementReference}` : ''}{item.chamberApprovalDate ? ` · Cámara del Medio ${item.chamberApprovalDate}` : ''}{item.dispensation ? ' · con dispensa (art. 3.4)' : ''}{item.status === 'draft' ? (item.venerableConfirmed ? ' · acuerdo confirmado por el Venerable' : ' · falta confirmación del Venerable') : ''}</div>
          </div>
          <div className="row-actions">
            {mode === 'venerable' && item.status === 'draft' && !item.venerableConfirmed &&
              <button className="primary-button" type="button" disabled={working} onClick={() => void run(() => api.confirmAdvancementAgreement(item.id), 'Acuerdo confirmado. La Secretaría ya puede enviar la solicitud.')}>Confirmar acuerdo del Taller</button>}
            {mode === 'secretary' && item.status === 'draft' &&
              <button className="primary-button" type="button" disabled={working || !item.venerableConfirmed} onClick={() => void run(() => api.submitAdvancementRequest(item.id), 'Solicitud enviada a Gran Secretaría.')}>Enviar a Gran Secretaría</button>}
          </div>
        </li>)}
      </ul>}
  </section>
}
