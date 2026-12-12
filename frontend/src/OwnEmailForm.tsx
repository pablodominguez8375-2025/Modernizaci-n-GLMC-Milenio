import { useState } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'

export default function OwnEmailForm({ api }: { api: PmgmApiClient }) {
  const [email, setEmail] = useState(''); const [busy, setBusy] = useState(false); const [msg, setMsg] = useState('')
  const submit = async () => { setBusy(true); setMsg(''); try { await (api.useMocks ? Promise.resolve() : api.changeOwnEmail(email.trim())); setMsg(`Correo cambiado a ${email.trim().toLowerCase()}. ${api.useMocks ? '(Demostración: no se guarda.)' : 'Se cerró tu sesión: ingresa de nuevo con el correo nuevo.'}`) } catch (e) { setMsg(e instanceof Error ? e.message : 'No se pudo cambiar el correo.') } finally { setBusy(false) } }
  return <form className="privacy-card" onSubmit={e => { e.preventDefault(); void submit() }}>
    <h4>Cambiar mi correo de acceso</h4>
    <p>Tu correo es tu usuario para ingresar. Al cambiarlo se cierra tu sesión y debes ingresar con el correo nuevo (tu clave no cambia).</p>
    <label><span>Correo nuevo</span><input type="email" required maxLength={254} value={email} onChange={e => setEmail(e.target.value)} /></label>
    <button disabled={busy || !email.includes('@')}>Cambiar mi correo</button>
    {msg && <p role="status">{msg}</p>}
  </form>
}
