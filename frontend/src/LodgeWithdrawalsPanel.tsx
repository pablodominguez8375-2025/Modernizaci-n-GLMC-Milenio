import { type FormEvent, useEffect, useState } from 'react'
import { type LodgeApiClient, type LodgeMemberOption, type LodgeWithdrawal, type WithdrawalClearance, type LodgeWithdrawalLetterKind, type LodgeWithdrawalType } from './api/lodgeApi'
import { ActionDrawer } from './actionKit'

export default function LodgeWithdrawalsPanel({ lodgeApi, organizationId, members }: { lodgeApi: LodgeApiClient; organizationId: string; members: LodgeMemberOption[] }) {
  const [items, setItems] = useState<LodgeWithdrawal[]>([])
  const [memberId, setMemberId] = useState('')
  const [type, setType] = useState<LodgeWithdrawalType>('voluntary')
  const [date, setDate] = useState(today())
  const [reason, setReason] = useState('')
  const [evidence, setEvidence] = useState('')
  const [memberLetter, setMemberLetter] = useState<File | null>(null)
  const [lodgeLetter, setLodgeLetter] = useState<File | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [clearance, setClearance] = useState<WithdrawalClearance | null>(null)

  useEffect(() => {
    let live = true
    if (!memberId || !organizationId || type !== 'voluntary') { setClearance(null); return }
    lodgeApi.getWithdrawalClearance(organizationId, memberId).then(r => { if (live) setClearance(r) }).catch(() => { if (live) setClearance(null) })
    return () => { live = false }
  }, [memberId, organizationId, type])
  useEffect(() => { if (!memberId && members.length) setMemberId(members[0].id) }, [memberId, members])
  useEffect(() => {
    if (!organizationId) { setItems([]); return }
    void lodgeApi.getWithdrawals(organizationId).then(result => setItems(result.items)).catch(cause => setError(toMessage(cause)))
  }, [lodgeApi, organizationId])

  const refresh = async () => { const result = await lodgeApi.getWithdrawals(organizationId); setItems(result.items) }
  const submit = (event: FormEvent) => {
    event.preventDefault(); if (!memberId || !organizationId) return
    if (!lodgeLetter) { setError('Adjunte la carta de retiro del Taller (PDF o Word).'); return }
    if (type === 'voluntary' && !memberLetter) { setError('Adjunte la carta de solicitud de retiro del Hermano (PDF o Word).'); return }
    setBusy(true); setError(null); setMessage(null)
    void (async () => {
      const created = await lodgeApi.createWithdrawal({ memberId, organizationId, withdrawalType: type, requestedEffectiveDate: date, reason, evidenceReference: evidence })
      try {
        await lodgeApi.uploadWithdrawalLetter(created.id, 'carta_taller', lodgeLetter)
        if (memberLetter) await lodgeApi.uploadWithdrawalLetter(created.id, 'solicitud_hermano', memberLetter)
      } catch (cause) {
        await refresh(); setError(`La solicitud quedó registrada, pero una carta no se pudo subir: ${toMessage(cause)} Súbala desde «Trámites del Taller» antes de la resolución.`); return
      }
      await refresh(); setReason(''); setEvidence(''); setMemberLetter(null); setLodgeLetter(null); setMessage('Solicitud registrada con sus cartas y enviada para resolución institucional.')
    })().catch(cause => setError(toMessage(cause))).finally(() => setBusy(false))
  }
  const upload = (item: LodgeWithdrawal, kind: LodgeWithdrawalLetterKind, file: File | undefined) => {
    if (!file) return
    setBusy(true); setError(null); setMessage(null)
    void lodgeApi.uploadWithdrawalLetter(item.id, kind, file).then(refresh).then(() => setMessage('Carta subida.')).catch(cause => setError(toMessage(cause))).finally(() => setBusy(false))
  }
  const download = (item: LodgeWithdrawal, kind: LodgeWithdrawalLetterKind) => {
    setError(null)
    void lodgeApi.downloadWithdrawalLetter(item.id, kind).then(blob => { const url = URL.createObjectURL(blob); const a = document.createElement('a'); a.href = url; a.download = kind === 'carta_taller' ? 'carta-retiro-taller' : 'carta-solicitud-hermano'; a.click(); URL.revokeObjectURL(url) }).catch(cause => setError(toMessage(cause)))
  }
  const letterRow = (item: LodgeWithdrawal, kind: LodgeWithdrawalLetterKind, label: string, present: boolean | undefined) => <div className="lodge-withdrawal-letter"><span>{label}: <strong>{present ? 'cargada' : 'falta'}</strong></span>{present && <button type="button" className="button secondary" disabled={busy} onClick={() => download(item, kind)}>Descargar</button>}{item.status === 'pending' && <label className="button secondary file-button">{present ? 'Reemplazar' : 'Subir'}<input type="file" hidden accept=".pdf,.docx,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document" disabled={busy} aria-label={`${present ? 'Reemplazar' : 'Subir'} ${label}`} onChange={event => { const file = event.target.files?.[0]; event.target.value = ''; upload(item, kind, file) }} /></label>}</div>

  return <section className="lodge-withdrawals">
    <div className="lodge-instruction-heading"><div><p className="lodge-kicker">Gestión Logial › Secretaría</p><h2>Cartas de retiro</h2><p>El retiro voluntario deja al hermano en sueño. El retiro forzoso requiere causal documentada e inhabilita transversalmente cuando sea aprobado.</p></div><span className="lodge-live-chip">Historial protegido</span></div>
    {message && <div className="regularity-success" role="status">{message}</div>}{error && <div className="regularity-error" role="alert">{error}</div>}
    <div className="lodge-withdrawal-grid">
      <ActionDrawer label="Registrar carta de retiro" description="Retiro voluntario o renuncia presentada por un hermano del Taller." confirmMessage="La carta de retiro cambiará el estado del hermano según el tipo de retiro y quedará auditada."><form className="regularity-form lodge-withdrawal-form" onSubmit={submit}>
        <label className="regularity-field"><span>Hermano</span><select value={memberId} onChange={event => setMemberId(event.target.value)} required>{members.map(member => <option key={member.id} value={member.id}>{member.displayName}</option>)}</select></label>
        <label className="regularity-field"><span>Tipo de carta</span><select value={type} onChange={event => setType(event.target.value as LodgeWithdrawalType)}><option value="voluntary">Retiro voluntario · sueño</option><option value="forced">Retiro forzoso · inhabilitación</option></select></label>
        {clearance && !clearance.upToDate && <div role="alert" className="regularity-field"><strong>Q:.H:., antes de la carta de retiro voluntario hay pendientes por revisar</strong><ul>{clearance.items.filter(x => !x.ok).map(x => <li key={x.area}><strong>{x.label}:</strong> {x.summary}</li>)}</ul><span className="muted">Al registrar la solicitud se avisará a la Secretaría y al Venerable Maestro de nuestro Taller. Es una alerta: usted decide cómo proceder.</span></div>}
        <label className="regularity-field"><span>Fecha efectiva propuesta</span><input type="date" value={date} onChange={event => setDate(event.target.value)} required /></label>
        <label className="regularity-field"><span>Referencia documental</span><input value={evidence} onChange={event => setEvidence(event.target.value)} maxLength={500} placeholder="Ej.: CARTA-RET-2026-001" required /></label>
        <label className="regularity-field"><span>Carta de retiro del Taller (PDF o Word, hasta 15 MB)</span><input type="file" accept=".pdf,.docx,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document" onChange={event => setLodgeLetter(event.target.files?.[0] ?? null)} required /></label>
        <label className="regularity-field"><span>{type === 'voluntary' ? 'Carta de solicitud de retiro del Hermano (PDF o Word, hasta 15 MB)' : 'Carta de solicitud del Hermano, si la hay (PDF o Word)'}</span><input type="file" accept=".pdf,.docx,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document" onChange={event => setMemberLetter(event.target.files?.[0] ?? null)} required={type === 'voluntary'} /></label>
        <label className="regularity-field"><span>Causal o fundamento</span><textarea value={reason} onChange={event => setReason(event.target.value)} minLength={10} maxLength={1000} rows={4} required /></label>
        <button className="regularity-primary" type="submit" disabled={busy || !memberId}>{busy ? 'Registrando…' : 'Enviar solicitud'}</button>
      </form></ActionDrawer>
      <div className="lodge-withdrawal-list"><h3>Trámites del Taller</h3>{items.length === 0 ? <p className="muted">No hay retiros registrados.</p> : items.map(item => <article key={item.id}><strong>{item.withdrawalType === 'voluntary' ? 'Retiro voluntario' : 'Retiro forzoso'}</strong><span>{item.requestedEffectiveDate}</span><em className={`regularity-status ${item.status === 'approved' ? 'good' : item.status === 'rejected' ? 'blocked' : 'pending'}`}>{item.status === 'pending' ? 'Pendiente de resolución' : item.status === 'approved' ? 'Aprobado' : 'Rechazado'}</em>{letterRow(item, 'carta_taller', 'Carta de retiro del Taller', item.hasLodgeLetter)}{letterRow(item, 'solicitud_hermano', 'Carta de solicitud del Hermano', item.hasMemberRequestLetter)}</article>)}</div>
    </div>
  </section>
}

function today() { return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date()) }
function toMessage(value: unknown) { return value instanceof Error ? value.message : 'No fue posible completar la operación.' }
