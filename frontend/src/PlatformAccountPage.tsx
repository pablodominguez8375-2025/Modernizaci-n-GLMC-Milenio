import { useEffect, useState } from 'react'
import type { PlatformAccount, PmgmApiClient } from './api/pmgmApi'
import OwnEmailForm from './OwnEmailForm'

const demoAccounts: Record<'master' | 'superuser', PlatformAccount> = {
  master: { accountType: 'master', displayName: 'Máster Ficticio', mobilePhone: '', loginName: 'admin', email: 'master@example.invalid', loginNameFollowsEmail: false },
  superuser: { accountType: 'superuser', displayName: 'Soporte Ficticio', mobilePhone: '', loginName: 'soporte@example.invalid', email: 'soporte@example.invalid', loginNameFollowsEmail: true },
}

/** «Mi cuenta de plataforma»: gestor de los datos propios del Máster y de los Superusuarios (nombre, correo, celular). */
export default function PlatformAccountPage({ api, demoKind = 'master' }: { api: PmgmApiClient; demoKind?: 'master' | 'superuser' }) {
  const [account, setAccount] = useState<PlatformAccount | null>(null)
  const [name, setName] = useState(''); const [phone, setPhone] = useState('')
  const [busy, setBusy] = useState(false); const [msg, setMsg] = useState(''); const [error, setError] = useState('')
  useEffect(() => {
    let active = true
    const load = api.useMocks ? Promise.resolve(demoAccounts[demoKind]) : api.getPlatformAccount()
    load.then(a => { if (active) { setAccount(a); setName(a.displayName); setPhone(a.mobilePhone) } }).catch(e => { if (active) setError(e instanceof Error ? e.message : 'No se pudo cargar su cuenta.') })
    return () => { active = false }
  }, [api, demoKind])
  const save = async () => {
    setBusy(true); setMsg(''); setError('')
    try {
      const saved = api.useMocks ? { displayName: name.trim(), mobilePhone: phone.trim() } : await api.updatePlatformAccount({ displayName: name.trim(), mobilePhone: phone.trim() })
      setAccount(a => a && { ...a, displayName: saved.displayName, mobilePhone: saved.mobilePhone }); setName(saved.displayName); setPhone(saved.mobilePhone)
      setMsg(api.useMocks ? 'Datos actualizados. (Demostración: no se guardan.)' : 'Datos actualizados.')
    } catch (e) { setError(e instanceof Error ? e.message : 'No se pudo guardar.') } finally { setBusy(false) }
  }
  if (error && !account) return <section className="panel"><div className="error-banner" role="alert">{error}</div></section>
  if (!account) return <section className="panel"><p>Cargando su cuenta…</p></section>
  const master = account.accountType === 'master'
  return <section className="panel platform-account">
    <div className="panel-heading"><div><p className="eyebrow">Sistema</p><h2>Mi cuenta de plataforma</h2></div></div>
    <p className="muted">Aquí administra sus propios datos como {master ? 'Máster' : 'Superusuario de soporte'} de la plataforma. No es una ficha de Hermano.</p>
    <article className="privacy-card">
      <h4>Su cuenta</h4>
      <p>Tipo de cuenta: <strong>{master ? 'Máster' : 'Superusuario de soporte'}</strong></p>
      <p>Usuario de ingreso: <strong>{account.loginName || '—'}</strong>{account.loginNameFollowsEmail ? ' (es su correo)' : ' (no cambia)'}</p>
    </article>
    <form className="privacy-card" onSubmit={e => { e.preventDefault(); void save() }}>
      <h4>Nombre y celular</h4>
      <label><span>Nombre</span><input required minLength={2} maxLength={120} value={name} onChange={e => setName(e.target.value)} /></label>
      <label><span>Celular · opcional</span><input type="tel" inputMode="tel" maxLength={20} placeholder="+56 9 1234 5678" value={phone} onChange={e => setPhone(e.target.value)} /></label>
      <button disabled={busy || name.trim().length < 2}>Guardar</button>
      {msg && <p role="status">{msg}</p>}
      {error && <p role="alert" className="error-banner">{error}</p>}
    </form>
    <OwnEmailForm api={api} currentEmail={account.email} keepsLoginName={!account.loginNameFollowsEmail} loginName={account.loginName} />
  </section>
}
