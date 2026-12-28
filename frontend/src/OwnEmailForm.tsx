import { useState } from 'react'
import type { PmgmApiClient } from './api/pmgmApi'

/** Cambio del correo propio (Máster o Superusuario). Con `keepsLoginName` el usuario de ingreso (p. ej. «admin») no cambia. */
export default function OwnEmailForm({ api, currentEmail, keepsLoginName = false, loginName = '' }: { api: PmgmApiClient; currentEmail?: string; keepsLoginName?: boolean; loginName?: string }) {
  const [email, setEmail] = useState(''); const [busy, setBusy] = useState(false); const [msg, setMsg] = useState('')
  const next = email.trim().toLowerCase()
  const submit = async () => {
    setBusy(true); setMsg('')
    try {
      await (api.useMocks ? Promise.resolve() : api.changeOwnEmail(email.trim()))
      setMsg(`Correo cambiado a ${next}. ${api.useMocks ? '(Demostración: no se guarda.)' : keepsLoginName ? `Se cerró tu sesión: ingresa de nuevo con tu usuario${loginName ? ` «${loginName}»` : ''} y tu misma clave.` : 'Se cerró tu sesión: ingresa de nuevo con el correo nuevo.'}`)
    } catch (e) { setMsg(e instanceof Error ? e.message : 'No se pudo cambiar el correo.') } finally { setBusy(false) }
  }
  return <form className="privacy-card" onSubmit={e => { e.preventDefault(); void submit() }}>
    <h4>Correo de la cuenta</h4>
    {currentEmail !== undefined && <p>Correo actual: <strong>{currentEmail || 'sin correo registrado'}</strong></p>}
    <p>{keepsLoginName
      ? `Recibe los avisos del sistema (por ejemplo, las alertas de respaldo) y sirve para recuperar el acceso. Tu usuario de ingreso${loginName ? ` («${loginName}»)` : ''} no cambia. Al guardar se cierra tu sesión y debes ingresar de nuevo.`
      : 'Tu correo es tu usuario para ingresar. Al cambiarlo se cierra tu sesión y debes ingresar con el correo nuevo (tu clave no cambia).'}</p>
    <label><span>Correo nuevo</span><input type="email" required maxLength={254} value={email} onChange={e => setEmail(e.target.value)} /></label>
    <button disabled={busy || !email.includes('@')}>Cambiar el correo</button>
    {msg && <p role="status">{msg}</p>}
  </form>
}
