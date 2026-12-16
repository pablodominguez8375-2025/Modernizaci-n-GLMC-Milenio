import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { ActionDrawer } from './actionKit'
import { officeLabel } from './officeLabels'
import { defaultOfficeEnd, historyMilestones, statusLabel, type HistoryItem, type HistoryProposal, type MemberHistorySnapshot } from './api/memberHistory'
import type { MemberOffice, MemberProfile, MembershipApiClient } from './api/membershipApi'
import './memberHistory.css'
import { safeDate } from './safeDate'

const formatDate = (value: string | null | undefined) => safeDate(value)
const toMessage = (reason: unknown) => reason instanceof Error ? reason.message : 'No fue posible completar la operación.'

function describe(item: HistoryItem, options: { code: string; name: string }[]) {
  if (item.kind === 'degree') {
    const milestone = historyMilestones.find(x => x.type === item.eventType)
    return `${milestone?.label ?? item.eventType}: ${item.eventDate ? formatDate(item.eventDate) : '—'}`
  }
  const name = options.find(x => x.code === item.officeType)?.name ?? officeLabel(item.officeType ?? '')
  return `${item.action === 'replace' ? 'Corrección de cargo' : 'Cargo agregado'}: ${name} · ${item.period ?? ''}`
}

/** Cargos: los registra la Secretaría del Taller y los editan la Secretaría y el Venerable, sin aprobación. Fechas masónicas: la Secretaría propone y Régimen Interior aprueba. */
export default function MemberHistoryPanel({ profile, organizationId, membershipApi, onApproved, canProposeDegrees = true, canRegisterOffices = true, canEditOffices = true }: { profile: MemberProfile; organizationId: string; membershipApi: MembershipApiClient; onApproved?: () => void; canProposeDegrees?: boolean; canRegisterOffices?: boolean; canEditOffices?: boolean }) {
  const memberId = profile.member.id
  const [snapshot, setSnapshot] = useState<MemberHistorySnapshot | null>(null)
  const [message, setMessage] = useState<{ tone: 'ok' | 'error'; text: string } | null>(null)
  const [busy, setBusy] = useState(false)
  const [open, setOpen] = useState(false)
  const [dates, setDates] = useState<Record<string, string>>({})
  const [form, setForm] = useState<{ id: string | null; officeType: string; period: string; startDate: string; endDate: string } | null>(null)
  const [evidence, setEvidence] = useState('')
  const [reason, setReason] = useState('')

  const load = useCallback(() => {
    membershipApi.getMemberHistory(organizationId, memberId).then(setSnapshot).catch(r => setMessage({ tone: 'error', text: toMessage(r) }))
  }, [membershipApi, organizationId, memberId])
  useEffect(() => { setSnapshot(null); load() }, [load])

  const options = snapshot?.officeOptions ?? []
  const pending = snapshot?.proposals.find(x => x.status === 'submitted')
  const dateOf = (type: string) => profile.degreeEvents.find(x => x.eventType === type)?.effectiveDate ?? ''
  const editable = profile.offices.filter((x: MemberOffice) => x.organizationId === organizationId)

  function reset() {
    setDates(Object.fromEntries(historyMilestones.map(x => [x.type, dateOf(x.type)])))
    setEvidence(''); setReason('')
  }
  useEffect(reset, [profile.member.id, profile.degreeEvents, profile.offices]) // eslint-disable-line react-hooks/exhaustive-deps

  function buildItems(): HistoryItem[] {
    const items: HistoryItem[] = []
    for (const m of historyMilestones) if (dates[m.type] && dates[m.type] !== dateOf(m.type)) items.push({ kind: 'degree', action: 'add', eventType: m.type, eventDate: dates[m.type] })
    return items
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    const items = buildItems()
    if (!items.length) { setMessage({ tone: 'error', text: 'No hay cambios que enviar. Modifique una fecha masónica.' }); return }
    setBusy(true); setMessage(null)
    try {
      await membershipApi.proposeMemberHistory(organizationId, memberId, { evidenceReference: evidence, reason, items })
      setMessage({ tone: 'ok', text: 'Propuesta enviada a Régimen Interior. La ficha se actualizará cuando sea aprobada.' })
      setOpen(false); load(); onApproved?.()
    } catch (r) { setMessage({ tone: 'error', text: toMessage(r) }) } finally { setBusy(false) }
  }

  const officeSelect = (value: string, onChange: (v: string) => void, label: string) => <select aria-label={label} value={value} onChange={e => onChange(e.target.value)}>
    {!options.some(x => x.code === value) && <option value={value}>{officeLabel(value)}</option>}
    {options.map(x => <option key={x.code} value={x.code}>{x.name}</option>)}
  </select>

  async function saveOffice(event: FormEvent) {
    event.preventDefault()
    if (!form) return
    setBusy(true); setMessage(null)
    const input = { officeType: form.officeType, period: form.period, startDate: form.startDate, endDate: form.endDate || null }
    try {
      if (form.id) await membershipApi.updateMemberOffice(organizationId, memberId, form.id, input)
      else await membershipApi.registerMemberOffice(organizationId, memberId, input, editable)
      setMessage({ tone: 'ok', text: form.id ? 'Cargo actualizado.' : 'Cargo registrado.' })
      setForm(null); load(); onApproved?.()
    } catch (r) { setMessage({ tone: 'error', text: toMessage(r) }) } finally { setBusy(false) }
  }
  const startForm = (office?: MemberOffice) => setForm(office
    ? { id: office.id, officeType: office.officeType, period: office.period, startDate: office.startDate ?? '', endDate: office.endDate ?? '' }
    : { id: null, officeType: options[0]?.code ?? 'secretary', period: '', startDate: '', endDate: '' })

  return <section className="member-history" aria-label="Historia del hermano">
    <div className="profile-block-heading"><div><p className="eyebrow">Secretaría del Taller</p><h3>Historia del hermano</h3></div>
      <ActionDrawer label="Completar o corregir fechas masónicas" title="Completar o corregir las fechas masónicas" description="Los cambios los aprueba Régimen Interior antes de reflejarse en la ficha." open={open} onOpenChange={v => { setOpen(v); if (v) reset() }} wide disabled={!!pending || !snapshot || !canProposeDegrees}>
        <form className="member-history-form" onSubmit={submit}>
          <fieldset><legend>Fechas masónicas</legend>
            <div className="member-history-dates">{historyMilestones.map(m => <label key={m.type}><span>{m.label}</span><input type="date" value={dates[m.type] ?? ''} onChange={e => setDates(c => ({ ...c, [m.type]: e.target.value }))} /></label>)}</div>
          </fieldset>
          <label><span>Fuente o respaldo</span><input required maxLength={200} value={evidence} onChange={e => setEvidence(e.target.value)} placeholder="Acta, plancha o certificado" /></label>
          <label><span>Motivo</span><textarea required minLength={10} maxLength={500} value={reason} onChange={e => setReason(e.target.value)} placeholder="Por qué se completa o corrige" /></label>
          {message?.tone === 'error' && <p role="alert" className="member-history-error">{message.text}</p>}
          <button type="submit" className="action-trigger primary" disabled={busy}>Enviar a Régimen Interior</button>
        </form>
      </ActionDrawer>
    </div>
    {message?.tone === 'ok' && <p role="status" className="member-history-ok">{message.text}</p>}
    {message?.tone === 'error' && !open && <p role="alert" className="member-history-error">{message.text}</p>}
    {pending && <p className="form-note">Hay una propuesta pendiente en Régimen Interior; no se pueden enviar otros cambios hasta que se resuelva.</p>}
    {(snapshot?.orderOffices?.length ?? 0) > 0 && <div className="member-history-offices" aria-label="Cargos de la Orden">
      <div className="profile-block-heading"><div><h4>Cargos de la Orden</h4><small>Solo lectura. Los registra Régimen Interior, la Gran Secretaría o el Máster en «Cargos de la Orden».</small></div></div>
      {snapshot?.orderOffices?.map(o => <div key={o.id} className="member-history-row">
        <span>{officeLabel(o.officeType)}</span>
        <small>{o.startDate ? formatDate(o.startDate) : '—'}{o.endDate ? ` → ${formatDate(o.endDate)}` : ' → vigente'}</small>
      </div>)}
    </div>}
    <div className="member-history-offices" aria-label="Cargos del Taller">
      <div className="profile-block-heading"><div><h4>Cargos en este Taller</h4><small>Los registra la Secretaría; la Secretaría y el Venerable pueden editarlos. Sin fecha de término, el cargo vence a los 2 años; el Venerable y la Secretaría no vencen solos: se cierran al entregar el cargo.</small></div>
        {canRegisterOffices && !form && <button type="button" className="action-trigger secondary" onClick={() => startForm()}>+ Registrar cargo</button>}</div>
      {editable.length === 0 && <p className="form-note">Aún no hay cargos registrados en este Taller.</p>}
      {editable.map(o => <div key={o.id} className="member-history-row">
        <span>{options.find(x => x.code === o.officeType)?.name ?? officeLabel(o.officeType)} · {o.period}</span>
        <small>{formatDate(o.startDate)}{o.endDate ? ` → ${formatDate(o.endDate)}` : ' → vigente'}</small>
        {canEditOffices && <button type="button" className="action-link" onClick={() => startForm(o)}>Editar</button>}
      </div>)}
      {form && <form className="member-history-form" onSubmit={saveOffice} aria-label={form.id ? 'Editar cargo' : 'Registrar cargo'}>
        <div className="member-history-row">
          {officeSelect(form.officeType, v => setForm({ ...form, officeType: v }), 'Cargo')}
          <input aria-label="Período del cargo" placeholder="Ej.: 2026-2028" required maxLength={40} value={form.period} onChange={e => setForm({ ...form, period: e.target.value })} />
          <input aria-label="Desde" type="date" required value={form.startDate} onChange={e => setForm({ ...form, startDate: e.target.value })} />
          <input aria-label="Hasta" type="date" value={form.endDate} placeholder={defaultOfficeEnd(form.startDate, form.officeType) ?? ''} onChange={e => setForm({ ...form, endDate: e.target.value })} />
        </div>
        {!form.endDate && form.startDate && (defaultOfficeEnd(form.startDate, form.officeType)
          ? <small>Sin fecha de término vencerá el {formatDate(defaultOfficeEnd(form.startDate, form.officeType))}.</small>
          : <small>Este cargo no vence solo: se cierra cuando se entrega, registrando la fecha de término.</small>)}
        <button type="submit" className="action-trigger primary" disabled={busy}>{form.id ? 'Guardar cambios' : 'Registrar cargo'}</button>
        <button type="button" className="action-link" onClick={() => setForm(null)}>Cancelar</button>
      </form>}
    </div>
    <div className="member-history-list">
      {snapshot?.proposals.map((p: HistoryProposal) => <article key={p.id} className={`member-history-card is-${p.status}`}>
        <div><strong>{statusLabel(p.status)}</strong><small>{formatDate(p.createdAtUtc.slice(0, 10))} · {p.evidenceReference}</small></div>
        <ul>{p.items.map((item, i) => <li key={i}>{describe(item, options)}</li>)}</ul>
        {p.reviewNotes && <small>Régimen Interior: {p.reviewNotes}</small>}
      </article>)}
      {snapshot && snapshot.proposals.length === 0 && <p className="form-note">Sin propuestas de cambio. Use el botón para completar fechas o cargos históricos.</p>}
    </div>
  </section>
}
