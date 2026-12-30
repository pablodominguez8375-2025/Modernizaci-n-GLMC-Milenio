import { useCallback, useEffect, useState } from 'react'
import { ConfirmAction } from './actionKit'
import type { PmgmApiClient } from './api/pmgmApi'
import type { LoanSettings, MyBook } from './api/physicalLibrary'
import { longDate, messageOf, usePhysicalLibrary } from './physicalLibraryShared'
import './physicalLibrary.css'

const state = (b: MyBook): [string, string] => b.overdue ? ['Atrasado: debe devolverse', 'late'] : b.status === 'active' ? ['En su poder', 'ok'] : b.status === 'ready' ? ['Listo para retirar', 'info'] : ['Pedido, en espera', 'wait']
const order = (b: MyBook) => b.overdue ? 0 : b.status === 'ready' ? 1 : b.status === 'active' ? 2 : 3

/** «Mis libros»: lo que el Hermano pidió, tiene o devolvió. Nadie más lo ve, salvo el Bibliotecario. */
export default function PhysicalLibraryMine({ api, onBrowse }: { api: PmgmApiClient; onBrowse: () => void }) {
  const client = usePhysicalLibrary(api)
  const [data, setData] = useState<{ settings: LoanSettings; items: MyBook[] } | null>(null)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)
  const load = useCallback(async () => { if (client) try { setData(await client.mine()) } catch (reason) { setError(messageOf(reason)) } }, [client])
  useEffect(() => { void load() }, [load])
  const run = async (action: () => Promise<string>) => { setBusy(true); setError(''); setNotice(''); try { setNotice(await action()); await load() } catch (reason) { setError(messageOf(reason)) } finally { setBusy(false) } }

  const open = data?.items.filter(b => b.status !== 'returned').sort((a, b) => order(a) - order(b)) ?? []
  const past = data?.items.filter(b => b.status === 'returned') ?? []
  return <div className="physical-library">
    <section className="page-heading"><div><p className="eyebrow">Mi espacio</p><h1>Mis libros</h1><p>Los libros de la Biblioteca física que usted pidió o tiene en su poder.</p></div><div className="book-actions"><button type="button" className="action-trigger primary" onClick={onBrowse}>Buscar un libro</button></div></section>
    {error && <div className="error-banner" role="alert"><strong>Mis libros</strong><span>{error}</span></div>}
    {notice && <div className="panel book-notice" role="status"><strong>{notice}</strong></div>}
    {!data ? !error && <p className="muted" role="status">Cargando sus libros…</p> : <>
      {open.length === 0 && <section className="panel"><p>No tiene libros pedidos ni en su poder.</p></section>}
      <ul className="book-loans">{open.map(b => { const [text, tone] = state(b); return <li key={b.id} className={`panel book-loan ${tone}`}>
        <div><strong className="book-state">{text}</strong><h2>{b.title}</h2><span>{b.author}{b.label && ` · ${b.label}`}</span></div>
        <p>{b.status === 'active' ? <>{b.overdue ? 'Debía devolverse el' : 'Devolver hasta el'} <strong>{longDate(b.dueOn)}</strong><br />Devolver en: <strong>{b.place}</strong></>
          : b.status === 'ready' ? <>Retirar hasta el <strong>{longDate(b.pickupBy)}</strong><br />Retirar en: <strong>{b.place}</strong></> : <>Biblioteca: <strong>{b.place}</strong><br />Recibirá un aviso cuando esté listo.</>}</p>
        <div className="book-actions">{b.status === 'active' ? b.canRenew ? <button type="button" className="action-trigger secondary" disabled={busy} onClick={() => void run(async () => `Nuevo plazo de «${b.title}»: ${longDate((await client!.renewMine(b.id)).dueOn)}.`)}>Pedir más días</button> : <small>{b.renewalNote}</small>
          : <ConfirmAction label="Anular pedido" tone="secondary" confirmLabel="Anular pedido" message={`¿Anular el pedido de «${b.title}»?`} disabled={busy} onConfirm={() => void run(async () => { await client!.cancelMine(b.id); return `Se anuló el pedido de «${b.title}».` })} />}</div>
      </li> })}</ul>
      <p className="muted">Cada préstamo dura {data.settings.loanDays} días y se pueden tener hasta {data.settings.maxLoans} {data.settings.maxLoans === 1 ? 'libro' : 'libros'} a la vez.</p>
      {past.length > 0 && <section className="panel"><h2>Libros devueltos</h2><ul className="book-past">{past.map(b => <li key={b.id}><strong>{b.title}</strong><span>Devuelto el {longDate(b.returnedOn)}</span></li>)}</ul></section>}
    </>}
  </div>
}
