import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { ConfirmAction } from './actionKit'
import type { PmgmApiClient } from './api/pmgmApi'
import { CONDITION_LABEL, parseLabel, type BookCondition, type DeskItem, type LoanMember, type LoanSettings, type PhysicalLibraryClient } from './api/physicalLibrary'
import { Field, FormDrawer, longDate, messageOf, usePhysicalLibrary } from './physicalLibraryShared'
import './physicalLibrary.css'

const days = (n: number) => `${n} ${n === 1 ? 'día' : 'días'}`
const LABEL_HINT = 'Lea el código de barras o escriba el número. Ejemplo: LIB-000014.'

/** Mesa de préstamos del Bibliotecario: prestar, devolver, renovar y atender pedidos. */
export default function PhysicalLibraryDesk({ api }: { api: PmgmApiClient }) {
  const client = usePhysicalLibrary(api)
  const [data, setData] = useState<{ settings: LoanSettings; items: DeskItem[] } | null>(null)
  const [placeId, setPlaceId] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)
  const load = useCallback(async () => { if (client) try { setData(await client.desk()) } catch (reason) { setError(messageOf(reason)) } }, [client])
  useEffect(() => { void load() }, [load])
  const done = (text: string) => { setNotice(text); setError(''); void load() }
  const run = async (action: () => Promise<string>) => { setBusy(true); setError(''); setNotice(''); try { done(await action()) } catch (reason) { setError(messageOf(reason)); void load() } finally { setBusy(false) } }

  const places = useMemo(() => [...new Map((data?.items ?? []).map(x => [x.placeId, x.place])).entries()].sort((a, b) => a[1].localeCompare(b[1], 'es')), [data])
  const items = (data?.items ?? []).filter(x => !placeId || x.placeId === placeId)
  const requests = items.filter(x => x.status === 'requested'), ready = items.filter(x => x.status === 'ready'), active = items.filter(x => x.status === 'active')
  const hold = (x: DeskItem) => void run(async () => `«${x.title}» quedó apartado para ${x.member} hasta el ${longDate((await client!.hold(x.id)).pickupBy)}. Se le envió un aviso.`)
  const who = (x: DeskItem) => <>{x.member}{!x.memberActive && <small className="book-warn">Sin membresía vigente</small>}</>

  return <div className="physical-library">
    <section className="page-heading"><div><p className="eyebrow">Biblioteca física</p><h1>Mesa de préstamos</h1><p>Entrega, devolución y renovación de los libros de nuestra Orden.</p></div></section>
    {error && <div className="error-banner" role="alert"><strong>Mesa de préstamos</strong><span>{error}</span></div>}
    {notice && <div className="panel book-notice" role="status"><strong>{notice}</strong></div>}
    {!data || !client ? !error && <p className="muted" role="status">Cargando los préstamos…</p> : <>
      <section className="panel book-actions book-desk" aria-label="Acciones">
        <LendDrawer client={client} settings={data.settings} onDone={done} />
        <LoanDrawer label="Devolver" items={data.items} submitLabel="Registrar devolución" withCondition onSubmit={async (loan, condition) => { const r = await client.returnLoan(loan.id, condition); done(`Se recibió «${loan.title}».${r.waiting ? ` ${r.waiting === 1 ? 'Hay un pedido' : `Hay ${r.waiting} pedidos`} en espera de este libro.` : ''}`) }} />
        <LoanDrawer label="Renovar" items={data.items} submitLabel="Renovar préstamo" onSubmit={async loan => { const r = await client.renewLoan(loan.id); done(`«${loan.title}» debe devolverse ahora hasta el ${longDate(r.dueOn)}.`) }} />
        <SettingsDrawer client={client} settings={data.settings} onDone={done} />
      </section>
      {places.length > 1 && <section className="panel book-filters"><label className="book-field"><span>Ubicación</span><select value={placeId} onChange={e => setPlaceId(e.target.value)}><option value="">Todas las bibliotecas</option>{places.map(([id, name]) => <option key={id} value={id}>{name}</option>)}</select></label></section>}
      <DeskList title="Pedidos por atender" empty="No hay pedidos por atender." items={requests} row={x => [who(x), <>Pedido el {longDate(x.requestedOn.slice(0, 10))}{(x.queueSize ?? 0) > 1 && <strong className="book-queue">{x.queuePosition}.º de {x.queueSize} en espera</strong>}{!x.copyAvailable && <small className="book-warn">Sin ejemplar disponible por ahora</small>}</>, <>
        {(x.queuePosition ?? 1) > 1
          ? <ConfirmAction label="Apartar libro" tone="secondary" confirmLabel="Apartar de todos modos" message={`Otro hermano pidió «${x.title}» antes. ¿Apartarlo para ${x.member}?`} disabled={busy || !x.copyAvailable} onConfirm={() => hold(x)} />
          : <button type="button" className="action-trigger primary" disabled={busy || !x.copyAvailable} onClick={() => hold(x)}>Apartar libro</button>}
        <ConfirmAction label="Anular" tone="secondary" confirmLabel="Anular pedido" message={`¿Anular el pedido de ${x.member}?`} disabled={busy} onConfirm={() => void run(async () => { await client.cancelRequest(x.id); return 'Se anuló el pedido.' })} /></>]} />
      <DeskList title="Listos para retirar" empty="No hay libros apartados." items={ready} row={x => [who(x), <>Retira hasta el {longDate(x.pickupBy)}</>, <>
        <button type="button" className="action-trigger primary" disabled={busy} onClick={() => void run(async () => `Se entregó «${x.title}». Devolver hasta el ${longDate((await client.deliver(x.id)).dueOn)}.`)}>Entregar</button>
        <ConfirmAction label="Anular" tone="secondary" confirmLabel="Anular pedido" message={`¿Anular el pedido de ${x.member}? El libro quedará disponible.`} disabled={busy} onConfirm={() => void run(async () => { await client.cancelRequest(x.id); return 'Se anuló el pedido y el libro quedó disponible.' })} /></>]} />
      <DeskList title="Libros prestados" empty="No hay libros prestados." items={active} row={x => [who(x), <span className={x.overdueDays ? 'book-late' : ''}>{x.overdueDays ? <strong>Atrasado {days(x.overdueDays)}</strong> : <>Vence el {longDate(x.dueOn)}</>}</span>, null]} />
    </>}
  </div>
}

function DeskList({ title, empty, items, row }: { title: string; empty: string; items: DeskItem[]; row: (x: DeskItem) => [ReactNode, ReactNode, ReactNode] }) {
  return <section className="panel" aria-label={title}><h2>{title} ({items.length})</h2>
    {items.length === 0 ? <p>{empty}</p> : <ul className="book-desk-list">{items.map(x => { const [who, when, actions] = row(x); return <li key={x.id}>
      <div><strong>{x.title}</strong><small>{[x.label, x.place].filter(Boolean).join(' · ')}</small></div><div>{who}</div><div>{when}</div>{actions && <div className="book-actions">{actions}</div>}</li> })}</ul>}
  </section>
}

function LendDrawer({ client, settings, onDone }: { client: PhysicalLibraryClient; settings: LoanSettings; onDone: (text: string) => void }) {
  const [q, setQ] = useState('')
  const [found, setFound] = useState<LoanMember[] | null>(null)
  const [member, setMember] = useState<LoanMember | null>(null)
  const [label, setLabel] = useState('')
  useEffect(() => {
    if (member || q.trim().length < 2) { setFound(null); return undefined }
    let live = true
    const timer = window.setTimeout(() => { client.searchMembers(q).then(r => { if (live) setFound(r) }).catch(() => { if (live) setFound([]) }) }, 300)
    return () => { live = false; window.clearTimeout(timer) }
  }, [client, q, member])
  return <FormDrawer label="Prestar" title="Prestar un libro" tone="primary" submitLabel="Registrar préstamo" description={`El préstamo dura ${days(settings.loanDays)}.`} onOpen={() => { setQ(''); setMember(null); setLabel('') }}
    onSubmit={async () => { if (!member) throw new Error('Elija al Hermano que lleva el libro.'); const r = await client.lend(member.id, label); onDone(`Se prestó «${r.title}» a ${member.name}. Devolver hasta el ${longDate(r.dueOn)}.`) }}>
    {member ? <div className="wide book-chosen"><span>Hermano: <strong>{member.name}</strong><small>{member.workshop}</small></span><button type="button" className="action-trigger secondary" onClick={() => setMember(null)}>Cambiar</button></div>
      : <><Field wide label="Hermano que lleva el libro" hint="Escriba al menos dos letras del nombre y elija de la lista."><input type="search" autoComplete="off" value={q} onChange={e => setQ(e.target.value)} /></Field>
        {found && <ul className="wide book-members" aria-label="Hermanos encontrados">{found.length === 0 ? <li>No se encontró un Hermano activo con ese nombre.</li> : found.map(m => <li key={m.id}><button type="button" onClick={() => setMember(m)}><strong>{m.name}</strong><small>{m.workshop}</small></button></li>)}</ul>}</>}
    <Field wide label="Número del libro" hint={LABEL_HINT}><input required autoComplete="off" value={label} onChange={e => setLabel(e.target.value)} /></Field>
  </FormDrawer>
}

/** Devolver y renovar: el número del libro basta para encontrar el préstamo y muestra a quién pertenece antes de confirmar. */
function LoanDrawer({ label, items, submitLabel, withCondition = false, onSubmit }: { label: string; items: DeskItem[]; submitLabel: string; withCondition?: boolean; onSubmit: (loan: DeskItem, condition: BookCondition) => Promise<void> }) {
  const [text, setText] = useState('')
  const [condition, setCondition] = useState<BookCondition>('good')
  const code = parseLabel(text); const loan = code ? items.find(x => x.status === 'active' && x.label === code) : undefined
  return <FormDrawer label={label} title={`${label} un libro`} tone="primary" submitLabel={submitLabel} onOpen={() => { setText(''); setCondition('good') }}
    onSubmit={async () => { if (!loan) throw new Error(code ? `${code} no figura prestado.` : 'El número del libro no es válido. Ejemplo: LIB-000014.'); await onSubmit(loan, condition) }}>
    <Field wide label="Número del libro" hint={LABEL_HINT}><input required autoComplete="off" value={text} onChange={e => setText(e.target.value)} /></Field>
    {loan && <p className="wide book-chosen" role="status"><span><strong>{loan.title}</strong><small>Lo tiene {loan.member} · {loan.overdueDays ? `atrasado ${days(loan.overdueDays)}` : `vence el ${longDate(loan.dueOn)}`}</small></span></p>}
    {withCondition && <Field wide label="Estado en que vuelve"><select value={condition} onChange={e => setCondition(e.target.value as BookCondition)}>{Object.entries(CONDITION_LABEL).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></Field>}
  </FormDrawer>
}

const PARAMS: Array<[Exclude<keyof LoanSettings, 'blockWhenOverdue' | 'emailNotices'>, string, number, number]> = [
  ['loanDays', 'Días que dura un préstamo', 1, 180], ['maxLoans', 'Libros por Hermano a la vez', 1, 20], ['maxRenewals', 'Veces que se puede renovar', 0, 10], ['renewalDays', 'Días que agrega cada renovación', 1, 90],
  ['noticeDaysBefore', 'Días antes del vencimiento para avisar', 1, 15], ['holdDays', 'Días para retirar un libro apartado', 1, 30],
]
function SettingsDrawer({ client, settings, onDone }: { client: PhysicalLibraryClient; settings: LoanSettings; onDone: (text: string) => void }) {
  const start = () => ({ values: Object.fromEntries(PARAMS.map(([k]) => [k, String(settings[k])])) as Record<string, string>, block: settings.blockWhenOverdue, email: settings.emailNotices })
  const [draft, setDraft] = useState(start)
  return <FormDrawer label="Parámetros" title="Parámetros de préstamo" submitLabel="Guardar parámetros" description="Rigen para los préstamos y renovaciones nuevos. Las fechas ya entregadas no cambian." onOpen={() => setDraft(start())}
    onSubmit={async () => { await client.updateSettings({ ...Object.fromEntries(PARAMS.map(([k]) => [k, Number(draft.values[k])])), blockWhenOverdue: draft.block, emailNotices: draft.email } as unknown as LoanSettings); onDone('Se guardaron los parámetros de préstamo.') }}>
    {PARAMS.map(([k, text, min, max]) => <Field key={k} label={text} hint={`Entre ${min} y ${max}.`}><input type="number" required min={min} max={max} step={1} value={draft.values[k]} onChange={e => setDraft({ ...draft, values: { ...draft.values, [k]: e.target.value } })} /></Field>)}
    <label className="wide book-check"><input type="checkbox" checked={draft.block} onChange={e => setDraft({ ...draft, block: e.target.checked })} /><span>Quien tiene un libro atrasado no puede pedir ni llevar otro</span></label>
    <label className="wide book-check"><input type="checkbox" checked={draft.email} onChange={e => setDraft({ ...draft, email: e.target.checked })} /><span>Enviar los avisos también al correo del Hermano</span></label>
  </FormDrawer>
}
