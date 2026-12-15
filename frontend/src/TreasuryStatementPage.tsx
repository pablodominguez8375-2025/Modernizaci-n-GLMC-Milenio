import type { AccessAction } from './api/dynamicAccess'
import { useEffect, useState } from 'react'
import { ActionDrawer, ConfirmAction } from './actionKit'
import { type OrganizationOption, type PmgmApiClient, type TreasuryStatement, type TreasuryTerritory } from './api/pmgmApi'
import './treasuryStatement.css'

function formatMoney(amount:number,currency:'CLP'|'USD'='CLP'){return new Intl.NumberFormat('es-CL',{style:'currency',currency,maximumFractionDigits:currency==='USD'?2:0}).format(amount)}
const degreeLabel: Record<string, string> = { master: 'Maestro/a', fellowcraft: 'Compañero/a', apprentice: 'Aprendiz' }
const statusLabel: Record<string, string> = { draft: 'Borrador', submitted: 'Enviado', observed: 'Observado', reconciled: 'Conciliado', closed: 'Cerrado' }
const feeTypeLabel: Record<string,string> = { normal:'Cuota normal', senior:'Tercera edad', student:'Estudiante', spouse:'Cónyuge', past_active:'Past Activo' }
const degreeOrder = ['master','fellowcraft','apprentice']
const officeAbbreviations: Record<string,string> = {
  venerable_maestro:'V∴M∴', inmediato_ex_venerable_maestro:'I∴ ex V∴M∴',
  primer_vigilante:'P∴V∴', segundo_vigilante:'S∴V∴', hospitalario:'Hosp∴', tesorero:'Tes∴',
  maestro_de_ceremonias:'M∴ de C∴', primer_diacono:'P∴D∴', segundo_diacono:'S∴D∴',
  guarda_templo_interno:'G∴T∴I∴', guarda_templo_externo:'G∴T∴E∴',
  venerable_master:'V∴M∴', immediate_past_master:'I∴ ex V∴M∴', past_venerable_master:'I∴ ex V∴M∴',
  first_vigilante:'P∴V∴', first_warden:'P∴V∴', first_watcher:'P∴V∴',
  second_vigilante:'S∴V∴', second_warden:'S∴V∴', second_watcher:'S∴V∴',
  orator:'Or∴', lodge_orator:'Or∴', secretary:'Sec∴', lodge_secretariat:'Sec∴', treasurer:'Tes∴',
  hospitaller:'Hosp∴', lodge_hospitaller:'Hosp∴', master_of_ceremonies:'M∴ de C∴',
  senior_deacon:'P∴D∴', junior_deacon:'S∴D∴', inner_guard:'G∴T∴I∴', temple_guard:'G∴T∴I∴',
}

interface Props {
  api: PmgmApiClient
  canPrepare: boolean
  canReview: boolean
  actions?:AccessAction[]
  organizationId?: string
}

export default function TreasuryStatementPage({ api, canPrepare, canReview, organizationId: fixedOrganizationId, actions=['view','create','write','edit','delete','print'] }: Props) {
  const [organizations, setOrganizations] = useState<OrganizationOption[]>([])
  const [organizationId, setOrganizationId] = useState('')
  const [territory,setTerritory]=useState<TreasuryTerritory|null>(null)
  const [period, setPeriod] = useState(currentPeriodInChile())
  const [baseAmount, setBaseAmount] = useState(21000)
  const [paymentMethod, setPaymentMethod] = useState<'transfer' | 'deposit'>('transfer')
  const [paymentDate, setPaymentDate] = useState(todayInChile())
  const [paymentAmount, setPaymentAmount] = useState(0)
  const [payerDisplayName, setPayerDisplayName] = useState('Tesorería del Taller')
  const [paymentReference, setPaymentReference] = useState('')
  const [statement, setStatement] = useState<TreasuryStatement | null>(null)
  const currency=statement?.currency??(territory==='peru'?'USD':'CLP')
  const [busy, setBusy] = useState(false)
  const [loadingStatement, setLoadingStatement] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [showMemberDetail,setShowMemberDetail]=useState(false)

  useEffect(() => {
    let active = true
    api.getOrganizationOptions()
      .then(result => {
        if (!active) return
        const items = result.items.filter(item => item.type !== 'order')
        setOrganizations(items)
        setOrganizationId(current => fixedOrganizationId || current || items[0]?.id || '')
      })
      .catch(reason => { if (active) setError(toMessage(reason)) })
    return () => { active = false }
  }, [api, fixedOrganizationId])

  useEffect(()=>{if(!organizationId)return;let active=true;api.getTreasuryTerritory(organizationId).then(result=>{if(active){setTerritory(result.territory);if(result.territory==='peru')setBaseAmount(6)}}).catch(()=>{if(active)setTerritory(null)});return()=>{active=false}},[api,organizationId])

  useEffect(() => {
    if (!organizationId || !period) return
    let active = true
    const [year, month] = period.split('-').map(Number)
    setLoadingStatement(true)
    setError(null)
    setMessage(null)
    api.listTreasuryStatements(organizationId, year, month)
      .then(async result => {
        const existing = result.items[0]
        if (!active) return
        if (!existing) {
          setStatement(null)
          return
        }
        const full = await api.getTreasuryStatement(existing.id, !canReview)
        if (active) setStatement(full)
      })
      .catch(reason => { if (active) setError(toMessage(reason)) })
      .finally(() => { if (active) setLoadingStatement(false) })
    return () => { active = false }
  }, [api, organizationId, period])

  const run = async (operation: () => Promise<TreasuryStatement>, success: string) => {
    setBusy(true); setError(null); setMessage(null)
    try { setStatement(await operation()); setMessage(success) }
    catch (reason) { setError(toMessage(reason)) }
    finally { setBusy(false) }
  }

  const create = () => {
    const [periodYear, periodMonth] = period.split('-').map(Number)
    return run(
      () => api.createTreasuryStatement(organizationId, {
        periodYear,
        periodMonth,
        cutoffDate: `${period}-10`,
        sourceReference: 'Cuadro de Pago Gran Tesorería · formato institucional 2026',
      }),
      'Cuadro mensual creado en borrador para Tesorería del Taller.',
    )
  }

  const generate = () => statement && run(
    () => api.generateTreasuryStatementLines(statement.id, {
      apprenticeAmount: baseAmount,
      fellowcraftAmount: baseAmount,
      masterAmount: baseAmount,
    }),
    'Nómina generada desde el Cuadro vigente del Taller y sus ajustes autorizados.',
  )

  const registerPayment = () => {
    if (!statement) return
    const amount = paymentAmount
    void run(
      () => api.addTreasuryStatementPayment(statement.id, {
        paymentMethod,
        paymentDate,
        amount,
        payerDisplayName: payerDisplayName.trim() || null,
        reference: paymentReference.trim() || null,
      }),
      'Pago registrado y diferencia recalculada.',
    ).then(() => {
      setPaymentAmount(0)
      setPaymentReference('')
    })
  }

  const submit = () => statement && run(
    () => api.submitTreasuryStatement(statement.id),
    'Cuadro cuadrado y enviado a Gran Tesorería para revisión institucional.',
  )

  const reconcile = () => statement && run(
    () => api.reconcileTreasuryStatement(statement.id),
    `Gran Tesorería confirmó la recepción bancaria en ${currency} y el Taller quedó al día en sus compromisos financieros.`,
  )

  const consultMemberDetail=async()=>{if(!statement)return;setBusy(true);setError(null);try{setStatement(await api.getTreasuryStatement(statement.id,true));setShowMemberDetail(true)}catch(reason){setError(toMessage(reason))}finally{setBusy(false)}}

  const canSubmit = !!statement &&
    statement.status === 'draft' &&
    statement.lines.length > 0 &&
    statement.differenceAmount === 0 &&
    statement.unresolvedIdentities === 0 &&
    statement.lines.every(line => !requiresPlancha(line.contributionType) && line.adjustmentAmount === 0 || !!line.authorizationReference?.trim())

  const roleCaption = canReview
    ? 'Gran Tesorería · revisión institucional'
    : 'Tesorería del Taller · Cuadro mensual'

  return <>
    <section className="page-heading">
      <div>
        <p className="eyebrow">{roleCaption}</p>
        <h1>Cuadro mensual y conciliación</h1>
        <p>{canReview
          ? 'Revisa los Cuadros enviados por los Talleres y concilia sólo cuando pagos, nómina e identidades estén cuadrados.'
          : 'Prepara el Cuadro completo, registra transferencias o depósitos y envíalo cuadrado a Gran Tesorería.'}</p>
      </div>
      {statement && <span className={`treasury-state ${statement.status}`}>{statusLabel[statement.status] ?? statement.status}</span>}
    </section>

    {message && <div className="regularity-success" role="status">{message}</div>}
    {error && <div className="error-banner" role="alert">{error}</div>}

    <section className="panel treasury-toolbar">
      <label className="regularity-field"><span>Taller</span><select value={organizationId} disabled={!!fixedOrganizationId || busy || loadingStatement} onChange={event => setOrganizationId(event.target.value)}>{organizations.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
      <label className="regularity-field"><span>Período</span><input type="month" value={period} disabled={busy || loadingStatement} onChange={event => setPeriod(event.target.value)} /></label>
      {canPrepare && actions.includes('create') && !statement && <button className="regularity-primary" type="button" disabled={!organizationId || !period || busy || loadingStatement} onClick={create}>Crear Cuadro</button>}
      {canPrepare && actions.includes('create') && statement?.status === 'draft' && statement.lines.length === 0 && <>
        <label className="regularity-field"><span>Cuota base Gran Tesorería · {currency}</span><input type="number" min="0" step={currency==='USD'?'0.01':'1000'} value={baseAmount} disabled={busy||territory==='peru'} onChange={event => setBaseAmount(Number(event.target.value))} /></label>
        <button className="regularity-primary" type="button" disabled={busy || baseAmount < 0} onClick={generate}>Generar nómina</button>
      </>}
      {canPrepare && actions.includes('write') && statement?.status === 'draft' && statement.lines.length > 0 && <ConfirmAction label="Enviar a Gran Tesorería" message="El Cuadro mensual se enviará a Gran Tesorería y ya no podrá editarse mientras esté en revisión." confirmLabel="Sí, enviar" disabled={busy || !canSubmit} onConfirm={submit} />}
      {canReview && (statement?.status === 'submitted' || statement?.status === 'observed') && <><p>Al confirmar, Gran Tesorería declara que verificó el abono en la cuenta bancaria. Esa conformidad en {currency} actualiza la regularidad financiera del Taller.</p><ConfirmAction label="Confirmar recepción bancaria y conciliar" message="Declaras que verificaste el abono en la cuenta bancaria. Esto actualiza la regularidad financiera del Taller." confirmLabel="Sí, conciliar" disabled={busy || statement.differenceAmount !== 0 || statement.unresolvedIdentities !== 0} onConfirm={() => { void reconcile() }} /></>}
    </section>

    {loadingStatement && <section className="panel treasury-empty"><strong>Cargando Cuadro del período…</strong></section>}

    {!loadingStatement && !statement
      ? <section className="panel treasury-empty"><strong>{canPrepare ? 'No existe un Cuadro para este período.' : 'Gran Tesorería aún no ha recibido un Cuadro para este Taller y período.'}</strong><p>La demo utiliza datos ficticios y conserva la estructura oficial: Cuadro completo, rebajas respaldadas por Plancha, transferencias/depósitos y Diferencia.</p></section>
      : statement && <>
        <section className="treasury-kpis">
          <article><span>Total esperado</span><strong>{formatMoney(statement.expectedAmount,currency)}</strong></article>
          <article><span>Transferencias</span><strong>{formatMoney(statement.transferAmount,currency)}</strong></article>
          <article><span>Depósitos</span><strong>{formatMoney(statement.depositAmount,currency)}</strong></article>
          <article className={statement.differenceAmount === 0 ? 'balanced' : 'difference'}><span>Diferencia</span><strong>{formatMoney(statement.differenceAmount,currency)}</strong></article>
        </section>

        <section className="panel treasury-table-panel">
          <div className="section-title"><div><p className="eyebrow">Cuadro Logial Mensual</p><h2>Resumen por línea de cuota</h2></div><span>{statement.feeBreakdown.reduce((total,item)=>total+item.members,0)} miembros activos</span></div>
          <div className="table-scroll"><table className="treasury-table"><thead><tr><th>Tipo de cuota</th><th>Miembros</th><th>Monto a Gran Tesorería</th></tr></thead><tbody>{statement.feeBreakdown.map(item=><tr key={item.feeType}><td><strong>{feeTypeLabel[item.feeType]??item.feeType}</strong></td><td>{item.members}</td><td><strong>{formatMoney(item.amount,currency)}</strong></td></tr>)}</tbody><tfoot><tr><th>Total mes</th><th>{statement.feeBreakdown.reduce((total,item)=>total+item.members,0)}</th><th>{formatMoney(statement.expectedAmount,currency)}</th></tr></tfoot></table></div>
          {canReview&&<p>Gran Tesorería recibe inicialmente sólo cantidades y montos por tipo de cuota. El detalle mínimo individual se consulta únicamente para resolver diferencias.</p>}
        </section>

        <section className="panel treasury-payments">
          <div><p className="eyebrow">Control previo al envío</p><h2>Cuadre obligatorio</h2></div>
          <div className="payment-row"><span>Total pagado vs. Cuadro</span><strong>{statement.differenceAmount === 0 ? '✅ Cuadrado' : '❌ Diferencia pendiente'}</strong><small>{formatMoney(statement.differenceAmount,currency)}</small></div>
          <div className="payment-row"><span>Identidades del Cuadro</span><strong>{statement.unresolvedIdentities === 0 ? '✅ Conciliadas' : '❌ Pendientes'}</strong><small>{statement.unresolvedIdentities} sin conciliar</small></div>
          {statement.status === 'draft' && canPrepare && !canSubmit && <p>El sistema bloqueará el envío hasta que la Diferencia sea 0, todas las identidades estén conciliadas y cada cuota especial tenga su plancha de autorización.</p>}
          {statement.status === 'submitted' && <p>Cuadro enviado por Tesorería del Taller. La conciliación institucional corresponde a Gran Tesorería.</p>}
        </section>

        {canReview&&!showMemberDetail&&<section className="panel treasury-empty"><strong>Detalle individual protegido</strong><p>Consúltelo sólo si debe verificar una diferencia del Cuadro.</p><button className="regularity-secondary" type="button" disabled={busy} onClick={()=>void consultMemberDetail()}>Consultar datos mínimos</button></section>}
        {(!canReview||showMemberDetail)&&<section className="panel treasury-table-panel">
          <div className="section-title"><div><p className="eyebrow">Cuadro del Taller al día 10</p><h2>{statement.periodMonth.toString().padStart(2, '0')}/{statement.periodYear}</h2></div><span>{statement.lines.length} integrantes</span></div>
          {statement.lines.length === 0
            ? <div className="empty-state">La nómina aún no ha sido generada.</div>
            : <TreasuryStatementLinesTable lines={statement.lines} currency={currency} />}
          {canPrepare&&<p>Las cuotas distintas de la normal deben llevar el número o referencia de su plancha de autorización. Esta nómina sigue la estructura del archivo institucional de pago.</p>}
        </section>}

        <section className="panel treasury-payments">
          <div><p className="eyebrow">Forma de pago</p><h2>Transferencias y depósitos</h2></div>
          {canPrepare && actions.includes('write') && statement.status === 'draft' && <div className="action-bar treasury-action-bar"><ActionDrawer label="Registrar transferencia o depósito" description="Registra cada pago enviado a Gran Tesorería con su comprobante." confirmMessage="Se registrará el pago con la fecha, monto y referencia indicados."><form className="treasury-toolbar treasury-toolbar-drawer" onSubmit={event => { event.preventDefault(); registerPayment() }}>
            <label className="regularity-field"><span>Medio</span><select value={paymentMethod} disabled={busy} onChange={event => setPaymentMethod(event.target.value as 'transfer' | 'deposit')}><option value="transfer">Transferencia</option><option value="deposit">Depósito</option></select></label>
            <label className="regularity-field"><span>Fecha</span><input type="date" value={paymentDate} disabled={busy} onChange={event => setPaymentDate(event.target.value)} /></label>
            <label className="regularity-field"><span>Monto</span><input type="number" min="1" step="1" value={paymentAmount || ''} disabled={busy} onChange={event => setPaymentAmount(Number(event.target.value))} /></label>
            <label className="regularity-field"><span>Pagador</span><input value={payerDisplayName} disabled={busy} onChange={event => setPayerDisplayName(event.target.value)} /></label>
            <label className="regularity-field"><span>Referencia / comprobante</span><input value={paymentReference} disabled={busy} onChange={event => setPaymentReference(event.target.value)} placeholder="Ej.: TRX-2026-000123" /></label>
            <button className="regularity-primary" type="submit" disabled={busy || paymentAmount <= 0 || !paymentReference.trim()}>Registrar pago</button>
          </form></ActionDrawer></div>}
          {statement.payments.length === 0
            ? <p>No hay pagos registrados.</p>
            : statement.payments.map(payment => <div className="payment-row" key={payment.id}><span>{payment.paymentMethod === 'transfer' ? 'Transferencia' : 'Depósito'} · {payment.paymentDate}</span><strong>{formatMoney(payment.amount,currency)}</strong><small>{payment.reference || 'Sin referencia'}</small></div>)}
        </section>
      </>}
  </>
}

export function groupStatementLines(lines: TreasuryStatement['lines']) {
  const groups = new Map<string, TreasuryStatement['lines']>()
  for (const line of lines) groups.set(line.degreeCodeAtCutoff, [...(groups.get(line.degreeCodeAtCutoff)??[]),line])
  return [...groups.entries()].sort(([a],[b])=>{
    const aRank=degreeOrder.indexOf(a),bRank=degreeOrder.indexOf(b)
    return (aRank<0?degreeOrder.length:aRank)-(bRank<0?degreeOrder.length:bRank)||a.localeCompare(b)
  }).map(([degree,groupLines])=>({degree,label:degreeLabel[degree]??degree,lines:groupLines}))
}

export function TreasuryStatementLinesTable({lines,currency='CLP'}:{lines:TreasuryStatement['lines'];currency?:'CLP'|'USD'}) {
  return <div className="table-scroll"><table className="treasury-table"><thead><tr><th>RUT</th><th>Nombre y apellidos</th><th>Grado</th><th>Cargo(s)</th><th>Cuota</th><th>Respaldo</th></tr></thead>{groupStatementLines(lines).map(group=><tbody key={group.degree}><tr className="treasury-degree-group"><th colSpan={6}>{group.label}</th></tr>{group.lines.map((line,index)=><tr key={line.id}><td>{line.rut??'—'}</td><td>{line.firstNames||line.lastNames?`${line.firstNames??''} ${line.lastNames??''}`.trim():line.observation??`Integrante ${index+1}`}</td><td>{degreeLabel[line.degreeCodeAtCutoff]??line.degreeCodeAtCutoff}</td><td>{formatOfficeCodes(line.officeCodeAtCutoff)}</td><td><span className="treasury-fee-type">{feeTypeLabel[line.contributionType]??line.contributionType}</span><strong>{formatMoney(line.payableAmount,currency)}</strong></td><td>{line.authorizationReference?<span className="treasury-authorization-reference">{line.authorizationReference}</span>:requiresPlancha(line.contributionType)||line.adjustmentAmount!==0?<span className="treasury-authorization-missing">Pendiente de plancha</span>:'—'}</td></tr>)}</tbody>)}</table></div>
}

export function formatOfficeCodes(value: string|null) {
  if(!value)return '—'
  return value.split('|').map(code=>officeAbbreviations[code.trim().toLowerCase()]??code.replaceAll('_',' ')).join(' · ')
}

function requiresPlancha(feeType:string) { return ['senior','student','spouse'].includes(feeType) }

function todayInChile() {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date())
}

function currentPeriodInChile() {
  return todayInChile().slice(0, 7)
}

function toMessage(reason: unknown) {
  return reason instanceof Error ? reason.message : 'No fue posible completar la operación.'
}
