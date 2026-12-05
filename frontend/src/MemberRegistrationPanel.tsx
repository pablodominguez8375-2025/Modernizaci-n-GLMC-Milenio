import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { type LodgeApiClient, type MemberRegistration, type MemberRegistrationGrade } from './api/lodgeApi'
import { ActionDrawer } from './actionKit'

const GRADES: Array<{ value: MemberRegistrationGrade; label: string }> = [
  { value: 'apprentice', label: 'Aprendiz' }, { value: 'fellowcraft', label: 'Compañero' }, { value: 'master', label: 'Maestro' },
]
const STATUS_LABEL: Record<MemberRegistration['status'], string> = { pending: 'Pendiente de Régimen Interior', approved: 'Aprobada', rejected: 'Rechazada' }

/**
 * Alta de hermanos vigentes. Modo "secretaria": la Secretaría del Taller solicita y sigue sus trámites.
 * Modo "regimen": Régimen Interior revisa la bandeja de todos los Talleres y aprueba o rechaza.
 */
export default function MemberRegistrationPanel({ lodgeApi, organizationId, mode, organizationName }: {
  lodgeApi: LodgeApiClient; organizationId?: string; mode: 'secretaria' | 'regimen'; organizationName?: (id: string) => string
}) {
  const [items, setItems] = useState<MemberRegistration[]>([])
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [form, setForm] = useState({ firstNames: '', lastNames: '', rut: '', email: '', grade: 'master' as MemberRegistrationGrade, startDate: today(), evidenceReference: '' })
  const [resolutions, setResolutions] = useState<Record<string, string>>({})

  const load = useCallback(async () => {
    const ops = await lodgeApi.memberRegistrations()
    const result = mode === 'regimen' ? await ops.list() : organizationId ? await ops.list(organizationId) : { items: [] as MemberRegistration[] }
    setItems(result.items)
  }, [lodgeApi, mode, organizationId])
  useEffect(() => { void load().catch(cause => setError(toMessage(cause))) }, [load])

  const submit = (event: FormEvent) => {
    event.preventDefault(); if (!organizationId) return
    setBusy(true); setError(null); setMessage(null)
    void lodgeApi.memberRegistrations().then(ops => ops.create({ organizationId, ...form, email: form.email || null, membershipType: 'regular' }))
      .then(async () => { await load(); setForm({ ...form, firstNames: '', lastNames: '', rut: '', email: '', evidenceReference: '' }); setMessage('Solicitud enviada a Régimen Interior. El hermano quedará registrado cuando sea aprobada.') })
      .catch(cause => setError(toMessage(cause)))
      .finally(() => setBusy(false))
  }
  const decide = (item: MemberRegistration, decision: 'approved' | 'rejected') => {
    setBusy(true); setError(null); setMessage(null)
    void lodgeApi.memberRegistrations().then(ops => ops.decide(item.id, decision, resolutions[item.id] ?? ''))
      .then(async () => { await load(); setMessage(decision === 'approved' ? 'Alta aprobada: el hermano quedó registrado con pertenencia activa en su Taller.' : 'Alta rechazada con su resolución registrada.') })
      .catch(cause => setError(toMessage(cause)))
      .finally(() => setBusy(false))
  }
  const pending = items.filter(item => item.status === 'pending')
  const field = (key: keyof typeof form) => (event: { target: { value: string } }) => setForm({ ...form, [key]: event.target.value })

  return <section className="lodge-withdrawals" aria-label={mode === 'regimen' ? 'Altas de hermanos pendientes' : 'Alta de hermanos'}>
    <div className="lodge-instruction-heading"><div>
      <p className="lodge-kicker">{mode === 'regimen' ? 'Régimen Interior › Altas' : 'Gestión Logial › Secretaría'}</p>
      <h2>{mode === 'regimen' ? 'Altas de hermanos por resolver' : 'Alta de hermanos'}</h2>
      <p>{mode === 'regimen' ? 'La Secretaría del Taller solicita el alta de hermanos vigentes; usted la aprueba o la rechaza. Quien presentó la solicitud no puede resolverla.' : 'Registre a un hermano vigente de su Taller. Régimen Interior debe aprobar la solicitud antes de que el hermano figure en el cuadro. No se crean cuentas de acceso.'}</p>
    </div><span className="lodge-live-chip">{mode === 'regimen' ? `${pending.length} pendientes` : 'Con aprobación'}</span></div>
    {message && <div className="regularity-success" role="status">{message}</div>}{error && <div className="regularity-error" role="alert">{error}</div>}
    <div className="lodge-withdrawal-grid">
      {mode === 'secretaria' && <ActionDrawer label="Solicitar alta de hermano" description="Datos del hermano vigente y antecedente documental." confirmMessage="Se enviará la solicitud de alta a Régimen Interior." disabled={!organizationId}>
        <form onSubmit={submit} className="regularity-form">
          <label className="regularity-field"><span>Nombres</span><input value={form.firstNames} onChange={field('firstNames')} maxLength={200} required /></label>
          <label className="regularity-field"><span>Apellidos</span><input value={form.lastNames} onChange={field('lastNames')} maxLength={200} required /></label>
          <label className="regularity-field"><span>RUT</span><input value={form.rut} onChange={field('rut')} placeholder="Ej.: 12.345.678-5" maxLength={20} required /></label>
          <label className="regularity-field"><span>Correo (opcional)</span><input type="email" value={form.email} onChange={field('email')} maxLength={320} /></label>
          <label className="regularity-field"><span>Grado</span><select value={form.grade} onChange={field('grade')}>{GRADES.map(g => <option key={g.value} value={g.value}>{g.label}</option>)}</select></label>
          <label className="regularity-field"><span>Inicio de pertenencia al Taller</span><input type="date" value={form.startDate} onChange={field('startDate')} required /></label>
          <label className="regularity-field"><span>Referencia documental</span><input value={form.evidenceReference} onChange={field('evidenceReference')} maxLength={500} placeholder="Ej.: Acta de tenida 2020-03" required /></label>
          <button className="regularity-primary" type="submit" disabled={busy || !organizationId}>{busy ? 'Enviando…' : 'Enviar solicitud'}</button>
        </form>
      </ActionDrawer>}
      <div className="lodge-withdrawal-list"><h3>{mode === 'regimen' ? 'Solicitudes de todos los Talleres' : 'Trámites del Taller'}</h3>
        {items.length === 0 ? <p className="muted">No hay solicitudes de alta.</p> : items.map(item => <article key={item.id}>
          <strong>{item.firstNames} {item.lastNames}</strong> · {item.rut}
          <p>{GRADES.find(g => g.value === item.grade)?.label} · inicio {item.startDate}{mode === 'regimen' && organizationName ? ` · ${organizationName(item.organizationId)}` : ''}</p>
          <p className="muted">Antecedente: {item.evidenceReference}</p>
          <p><span className="lodge-live-chip">{STATUS_LABEL[item.status]}</span>{item.resolution ? ` — ${item.resolution}` : ''}</p>
          {mode === 'regimen' && item.status === 'pending' && <div className="regularity-form">
            <label className="regularity-field"><span>Resolución</span><textarea rows={2} minLength={10} maxLength={2000} value={resolutions[item.id] ?? ''} onChange={event => setResolutions({ ...resolutions, [item.id]: event.target.value })} placeholder="Fundamento de la decisión (mínimo 10 caracteres)" /></label>
            <button type="button" className="regularity-primary" disabled={busy} onClick={() => decide(item, 'approved')}>Aprobar alta</button>{' '}
            <button type="button" className="secondary" disabled={busy} onClick={() => decide(item, 'rejected')}>Rechazar</button>
          </div>}
        </article>)}
      </div>
    </div>
  </section>
}

function today() { return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date()) }
function toMessage(value: unknown) { return value instanceof Error ? value.message : 'No fue posible completar la operación.' }
