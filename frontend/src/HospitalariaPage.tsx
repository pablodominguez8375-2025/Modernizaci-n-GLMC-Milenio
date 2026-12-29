import AssemblyBalancesPanel from './AssemblyBalancesPanel'
import { WorkshopContributions, RegisterHospitalariaDeath } from './HospitalariaV2Panels'
import { useEffect, useMemo, useState, useRef, type ReactNode } from 'react'
import { ActionDrawer, HelpNote, WorkspacePanel, WorkspaceTabs } from './actionKit'
import {
  type GrandHospitalariaSubmission,
  type HospitalariaCouncilAidDecision,
  type HospitalariaCouncilFinancialReview,
  type HospitalariaMonthlySubmission,
  type DeathReplenishmentCase,
  type HospitalariaReplenishmentRate,
  type HospitalariaMovementCategory,
  type LodgeHospitalariaSummary,
  type OrganizationOption,
  type PmgmApiClient,
  type WorkshopDeathReplenishments,
} from './api/pmgmApi'
import './regularity.css'
import './treasuryStatement.css'
import { organizationDisplayName } from './displayFormat'
import DebtCollectionReport from './DebtCollectionReport'
import type { DebtColumn, DebtRow } from './debtCollectionReport'
import { useHospitalariaAccess } from './useHospitalariaAccess'
import { useGrandHospitalariaAccess } from './useGrandHospitalariaAccess'

const money = new Intl.NumberFormat('es-CL',{style:'currency',currency:'CLP',maximumFractionDigits:0})

interface Props {
  api:PmgmApiClient
  canReadLocal:boolean
  /** Gestión de regularidad de Gran Hospitalaria; se muestra como pestaña propia (vista limpia). */
  regularitySlot?:ReactNode
  canManageLocal:boolean
  canApproveExpenses:boolean
  canManageGrand:boolean
}

export default function HospitalariaPage({api,canReadLocal,canManageLocal,canApproveExpenses,canManageGrand,regularitySlot}:Props){
  const [organizations,setOrganizations]=useState<OrganizationOption[]>([])
  const [organizationId,setOrganizationId]=useState('')
  const [period,setPeriod]=useState(currentPeriodInChile())
  const localAccess=useHospitalariaAccess(api,canReadLocal?organizationId:'')
  const grandAccess=useGrandHospitalariaAccess(api,canManageGrand)
  const grandView=canManageGrand&&!!grandAccess.access?.actions.includes('view')
  const grandCreate=grandView&&!!grandAccess.access?.actions.includes('create')
  const grandWrite=grandView&&!!grandAccess.access?.actions.includes('write')
  const grandKey=`${api.demoAccessSubject}:${organizationId}:${period}:${grandAccess.access?.version}:${grandAccess.access?.actions.join(',')}`
  const currentGrandKey=useRef(grandKey)
  currentGrandKey.current=grandKey
  const [loadedGrandKey,setLoadedGrandKey]=useState('')
  const grandGeneration=useRef(0)
  const currentApi=useRef(api)
  currentApi.current=api
  useEffect(()=>()=>{grandGeneration.current++},[api])
  const localView=canReadLocal&&!!localAccess.access?.actions.includes('view')
  const localCreate=canManageLocal&&!!localAccess.access?.actions.includes('create')
  const localWrite=canManageLocal&&!!localAccess.access?.actions.includes('write')
  const localApprove=canApproveExpenses&&!!localAccess.access?.actions.includes('write')
  const accessKey=`${api.demoAccessSubject}:${organizationId}:${period}:${localAccess.access?.version}:${localAccess.access?.actions.join(',')}`
  const currentAccessKey=useRef(accessKey)
  currentAccessKey.current=accessKey
  const [loadedKey,setLoadedKey]=useState('')
  const [storedSummary,setSummary]=useState<LodgeHospitalariaSummary|null>(null)
  const summary=localView&&loadedKey===accessKey?storedSummary:null
  const [storedSubmission,setSubmission]=useState<HospitalariaMonthlySubmission|null>(null)
  const submission=localView&&loadedKey===accessKey?storedSubmission:null
  const [storedGrandItems,setGrandItems]=useState<GrandHospitalariaSubmission[]>([])
  const [storedDeathCases,setDeathCases]=useState<DeathReplenishmentCase[]>([])
  const [storedLocalreplenishments,setLocalReplenishments]=useState<WorkshopDeathReplenishments|null>(null)
  const localReplenishments=localView&&loadedKey===accessKey?storedLocalreplenishments:null
  const [storedReplenishmentRate,setReplenishmentRate]=useState<HospitalariaReplenishmentRate|null>(null)
  const grandItems=grandView&&loadedGrandKey===grandKey?storedGrandItems:[]
  const deathCases=grandView&&loadedGrandKey===grandKey?storedDeathCases:[]
  const replenishmentRate=grandView&&loadedGrandKey===grandKey?storedReplenishmentRate:null
  const [rateAmount,setRateAmount]=useState(1500)
  const [rateDate,setRateDate]=useState(todayInChile())
  const [rateReference,setRateReference]=useState('')
  const [decreeNumber,setDecreeNumber]=useState('')
  const [decreeDate,setDecreeDate]=useState(todayInChile())
  const [storedAidDecisions,setAidDecisions]=useState<HospitalariaCouncilAidDecision[]>([])
  const aidDecisions=localView&&loadedKey===accessKey?storedAidDecisions:[]
  const [storedCouncilReviews,setCouncilReviews]=useState<HospitalariaCouncilFinancialReview[]>([])
  const councilReviews=localView&&loadedKey===accessKey?storedCouncilReviews:[]
  const [busy,setBusy]=useState(false)
  const [error,setError]=useState<string|null>(null)
  const [message,setMessage]=useState<string|null>(null)

  const [movementType,setMovementType]=useState<'income'|'expense'>('income')
  const [category,setCategory]=useState<HospitalariaMovementCategory>('charity_bag')
  const [amount,setAmount]=useState(0)
  const [movementDate,setMovementDate]=useState(todayInChile())
  const [memberReference,setMemberReference]=useState('')
  const [destination,setDestination]=useState('')
  const [evidenceReference,setEvidenceReference]=useState('')
  const [observation,setObservation]=useState('')

  const [replenishmentDue,setReplenishmentDue]=useState(0)
  const [replenishmentPaid,setReplenishmentPaid]=useState(0)
  const [paymentReference,setPaymentReference]=useState('')
  const [councilReviewId,setCouncilReviewId]=useState('')
  const [reviewNotes,setReviewNotes]=useState('')

  useEffect(()=>{
    // Draft references must not follow a different Taller, subject or period.
    setAmount(0);setMemberReference('');setDestination('');setEvidenceReference('');setObservation('')
    setReplenishmentDue(0);setReplenishmentPaid(0);setPaymentReference('');setCouncilReviewId('')
  },[organizationId,period,api.demoAccessSubject])

  const [year,month]=period.split('-').map(Number)
  const start=`${period}-01`
  const end=monthEnd(year,month)

  useEffect(()=>{
    let active=true
    api.getOrganizationOptions().then(result=>{
      if(!active)return
      const items=result.items.filter(x=>x.type!=='order')
      setOrganizations(items);setOrganizationId(current=>current||(canReadLocal?items[0]?.id??'':''))
    }).catch(reason=>{if(active)setError(toMessage(reason))})
    return()=>{active=false}
  },[api])

  const refreshLocal=async()=>{
    if(!organizationId||!localView)return
    const requestKey=accessKey
    const [s,subs,decisions,reviews,replenishments]=await Promise.all([
      api.getLodgeHospitalariaSummary(organizationId,start,end),
      api.getHospitalariaMonthlySubmissions(organizationId,year,month),
      canManageLocal?api.getHospitalariaCouncilAidDecisions(organizationId):Promise.resolve({total:0,items:[]}),
      canManageLocal?api.getHospitalariaCouncilFinancialReviews(organizationId):Promise.resolve({total:0,items:[]}),
      api.getWorkshopDeathReplenishments(organizationId),
    ])
    if(currentAccessKey.current!==requestKey)return
    setLoadedKey(requestKey)
    setSummary(s);setSubmission(subs.items[0]??null);setAidDecisions(decisions.items);setCouncilReviews(reviews.items);setLocalReplenishments(replenishments)
    const existing=subs.items[0]
    if(existing){setReplenishmentDue(existing.replenishmentDueAmount);setReplenishmentPaid(existing.replenishmentPaidAmount);setPaymentReference(existing.paymentReference??'');setCouncilReviewId(existing.councilFinancialReviewId??'')}
  }

  const refreshGrand=async()=>{
    if(!grandView)return
    const requestKey=grandKey
    const generation=++grandGeneration.current
    const [result,cases,rate]=await Promise.all([
      api.getGrandHospitalariaSubmissions({organizationId:organizationId||undefined,year,month}),
      api.getDeathReplenishmentCases(),
      api.getHospitalariaReplenishmentRate(),
    ])
    if(currentApi.current!==api||currentGrandKey.current!==requestKey||grandGeneration.current!==generation)return
    setLoadedGrandKey(requestKey)
    setGrandItems(result.items);setDeathCases(cases.items);setReplenishmentRate(rate)
    if(rate)setRateAmount(rate.amountPerActiveMember)
  }

  useEffect(()=>{
    if(!organizationId&&!canManageGrand)return
    let active=true
    setError(null)
    Promise.all([localView?refreshLocal():Promise.resolve(),grandView?refreshGrand():Promise.resolve()])
      .catch(reason=>{if(active)setError(toMessage(reason))})
    return()=>{active=false}
  },[organizationId,period,localView,accessKey,canManageGrand,grandView,grandKey])

  const execute=async(operation:()=>Promise<unknown>,success:string)=>{
    const operationKey=currentGrandKey.current
    const operationLocalKey=currentAccessKey.current
    setBusy(true);setError(null);setMessage(null)
    try{await operation();if(currentGrandKey.current!==operationKey||currentAccessKey.current!==operationLocalKey)return;await Promise.all([localView?refreshLocal():Promise.resolve(),grandView?refreshGrand():Promise.resolve()]);if(currentGrandKey.current===operationKey&&currentAccessKey.current===operationLocalKey)setMessage(success)}
    catch(reason){if(currentGrandKey.current===operationKey&&currentAccessKey.current===operationLocalKey)setError(toMessage(reason))}
    finally{setBusy(false)}
  }

  useEffect(()=>{setReviewNotes('');setMessage(null);setError(null);setRateReference('');setDecreeNumber('');setDecreeDate(todayInChile());setRateDate(todayInChile())},[grandKey])

  const createMovement=()=>execute(async()=>{
    await api.createLodgeHospitalariaMovement(organizationId,{
      movementType,category,amount,movementDate,
      memberReference:memberReference.trim()||null,
      destination:destination.trim()||null,
      evidenceReference:evidenceReference.trim()||null,
      observation:observation.trim()||null,
    })
    setAmount(0);setMemberReference('');setDestination('');setEvidenceReference('');setObservation('')
  },movementType==='income'?'Aporte ingresado al Tronco de Beneficencia.':'Egreso registrado y enviado a autorización.')

  const saveSubmission=()=>execute(async()=>{
    const saved=await api.upsertHospitalariaMonthlySubmission(organizationId,year,month,{
      replenishmentDueAmount:replenishmentDue,
      replenishmentPaidAmount:replenishmentPaid,
      paymentReference:paymentReference.trim()||null,
      councilFinancialReviewId:councilReviewId||null,
      sourceReference:`Estado mensual Hospitalaria ${period}`,
    })
    setSubmission(saved)
  },'Rendición mensual guardada con cifras agregadas.')

  const submit=()=>submission&&execute(()=>api.submitHospitalariaMonthlySubmission(submission.id),'Rendición agregada enviada a Gran Hospitalaria.')
  const setRate=()=>execute(()=>api.setHospitalariaReplenishmentRate({amountPerActiveMember:rateAmount,effectiveFrom:rateDate,sourceReference:rateReference,decreeNumber,decreeDate}),'Tarifa de reposición actualizada con vigencia.')

  const [showDebtReport,setShowDebtReport]=useState(false)
  const [localTab,setLocalTab]=useState<'resumen'|'movimientos'|'reposiciones'|'rendicion'|'regularidad'>('resumen')
  const [grandTab,setGrandTab]=useState<'bandeja'|'reposicion'|'regularidad'|'padron'>('bandeja')
  const pendingExpenses=useMemo(()=>summary?.items.filter(x=>x.movementType==='expense'&&x.approvalStatus==='pending_approval')??[],[summary])

  if(canManageGrand&&!canReadLocal&&!grandView)return <>
    <section className="page-heading"><h1>Rendiciones de Hospitalaria</h1><p>La bandeja recibe sólo cifras agregadas, reposiciones y referencias institucionales. No expone beneficiarios, destinos ni observaciones privadas del Taller.</p></section>
    <p role="status">{grandAccess.error??(grandAccess.access?'El perfil no permite consultar Gran Hospitalaria.':'Comprobando acceso a Gran Hospitalaria…')}</p>
  </>

  if(canManageGrand&&!canReadLocal){
    return <>
      <section className="page-heading"><div><p className="eyebrow">Gran Hospitalaria · regularidad institucional</p><h1>Rendiciones de Hospitalaria</h1><p>La bandeja recibe sólo cifras agregadas, reposiciones y referencias institucionales. No expone beneficiarios, destinos ni observaciones privadas del Taller.</p></div><span className="count-badge">{grandItems.length} rendiciones</span></section>
      {message&&<div className="regularity-success" role="status">{message}</div>}{error&&<div className="error-banner" role="alert">{error}</div>}
      {grandTab!=='padron'&&<section className="panel treasury-toolbar"><label className="regularity-field"><span>Taller</span><select value={organizationId} onChange={e=>setOrganizationId(e.target.value)}><option value="">Todos</option>{organizations.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></label><label className="regularity-field"><span>Período</span><input type="month" value={period} onChange={e=>setPeriod(e.target.value)}/></label></section>}
      <WorkspaceTabs label="Secciones de Gran Hospitalaria" active={grandTab} onChange={setGrandTab} hub={{ title: 'Gran Hospitalaria', hints: { bandeja: 'Rendiciones de los Talleres', reposicion: 'Casos de fallecimiento y reposición', padron: 'Saldos de los Talleres para la Gran Asamblea' } }} tabs={[{id:'bandeja',icon:'documents' as const,label:'Rendiciones recibidas',badge:grandItems.filter(x=>x.status==='submitted').length||undefined},{id:'reposicion',icon:'hospitalaria' as const,label:'Reposición y casos',badge:deathCases.length||undefined},{id:'padron' as const,icon:'members' as const,label:'Saldos para el Padrón'},...(regularitySlot&&grandWrite?[{id:'regularidad' as const,icon:'members' as const,label:'Regularidad de miembros'}]:[])]} />
      <WorkspacePanel id="bandeja" active={grandTab==='bandeja'}>
      <WorkshopContributions key={`${grandKey}:aportes`} api={api} organizationId={organizationId} period={period} grand canCreate={grandCreate} canWrite={grandWrite} />
      <section className="panel">
        {grandItems.length===0?<div className="empty-state">No existen rendiciones enviadas para el filtro seleccionado.</div>:grandItems.map(item=><article className="hospitalaria-submission-card" key={item.id}>
          <div><p className="eyebrow">{organizationDisplayName(item.organizationName, item.organizationNumber)}</p><h2>{String(item.periodMonth).padStart(2,'0')}/{item.periodYear}</h2><p>Ingresos {money.format(item.incomeAmount)} · Egresos aprobados {money.format(item.approvedExpenseAmount)} · Reposición pendiente {money.format(item.differenceAmount)}</p></div>
          <div><strong>{statusLabel(item.status)}</strong><small>Movimientos agregados: {item.movementCount} · Egresos pendientes: {item.pendingExpenseCount}</small><small>Revisión Consejo: {item.councilFinancialReviewId?'✅':'❌'} · Comprobante reposición: {item.paymentReference?'✅':'—'}</small></div>
          {grandWrite&&item.status==='submitted'&&<div className="hospitalaria-review-actions"><input aria-label="Observación de Gran Hospitalaria" value={reviewNotes} onChange={e=>setReviewNotes(e.target.value)} placeholder="Observación institucional"/><button type="button" className="regularity-secondary" disabled={busy||!reviewNotes.trim()} onClick={()=>void execute(()=>api.reviewGrandHospitalariaSubmission(item.id,'observed',reviewNotes),'Rendición observada por Gran Hospitalaria.')}>Observar</button><button type="button" className="regularity-primary" disabled={busy||item.differenceAmount>0} onClick={()=>void execute(()=>api.reviewGrandHospitalariaSubmission(item.id,'reconciled',reviewNotes||null),'Rendición conciliada; regularidad institucional actualizada.')}>Conciliar</button></div>}
        </article>)}
      </section>
      </WorkspacePanel>
      <WorkspacePanel id="reposicion" active={grandTab==='reposicion'}>
      <section className="panel"><p className="eyebrow">Parámetro vigente</p><h2>Reposición por hermano activo</h2><p>Tarifa vigente: <strong>{money.format(replenishmentRate?.amountPerActiveMember??1500)}</strong> por cada integrante activo del Cuadro del Taller. Cada caso conserva una copia de la tarifa aplicada.</p><div className="action-bar treasury-action-bar">{grandCreate&&<ActionDrawer label="Registrar decreto de reposición" tone="secondary" description="Número, fecha, monto, vigencia y respaldo del decreto de reposición." confirmMessage="La nueva tarifa se aplicará a los casos generados desde la fecha indicada. Los casos anteriores conservan su tarifa."><form className="regularity-form hospitalaria-drawer-form" onSubmit={event=>{event.preventDefault();void setRate()}}><label className="regularity-field"><span>Número de decreto</span><input required maxLength={80} value={decreeNumber} onChange={e=>setDecreeNumber(e.target.value)}/></label><label className="regularity-field"><span>Fecha del decreto</span><input type="date" required max={rateDate} value={decreeDate} onChange={e=>setDecreeDate(e.target.value)}/></label><label className="regularity-field"><span>Monto por hermano activo</span><input type="number" min="1" value={rateAmount} onChange={e=>setRateAmount(Number(e.target.value))}/></label><label className="regularity-field"><span>Vigente desde</span><input type="date" required min={todayInChile()} value={rateDate} onChange={e=>setRateDate(e.target.value)}/></label><label className="regularity-field"><span>PDF o referencia del decreto</span><input required maxLength={500} value={rateReference} onChange={e=>setRateReference(e.target.value)}/></label><button type="submit" className="regularity-primary" disabled={busy||rateAmount<=0||!rateReference.trim()||!decreeNumber.trim()||decreeDate>rateDate||rateDate<todayInChile()}>Registrar decreto</button></form></ActionDrawer>}</div></section>
      <section className="panel"><p className="eyebrow">Reposición por fallecimiento</p><h2>Casos generados desde el registro de defunciones</h2><p>Consultar esta bandeja no genera obligaciones. El registro de un fallecimiento genera automáticamente las obligaciones con el decreto vigente. La sincronización sólo recupera registros pendientes. Gran Hospitalaria ve totales; los nombres de quienes pagan quedan en Hospitalaria local.</p><div className="action-bar treasury-action-bar">{grandCreate&&<ActionDrawer label="Sincronizar defunciones" tone="secondary" disabled={busy} description="Generar los casos pendientes desde las defunciones registradas." confirmMessage="Esta operación puede generar obligaciones de reposición y actualizar la regularidad de los Talleres. Los casos ya generados se conservan."><form onSubmit={event=>{event.preventDefault();void execute(()=>api.syncDeathReplenishmentCases(),'Sincronización completada. Revise los casos de reposición.')}}><p>La tarifa aplicada y las obligaciones se calculan según el registro institucional vigente.</p><button type="submit" className="regularity-primary" disabled={busy}>Generar casos pendientes</button></form></ActionDrawer>}</div>
        {deathCases.length===0?<p>No hay casos de reposición generados.</p>:deathCases.map(item=><article className="hospitalaria-submission-card" key={item.id}><div><h3>{item.deceasedDisplayName}</h3><p>Defunción {formatDate(item.deathDate)} · tarifa aplicada {money.format(item.amountPerActiveMember)}</p></div><div><strong>{money.format(item.paidAmount)} / {money.format(item.dueAmount)}</strong><small>{item.obligatedMembers} obligaciones · {item.pendingMembers} pendientes</small></div><div className="hospitalaria-transfer-list">{item.transfers.length===0?<span>Sin transferencias recibidas</span>:item.transfers.map(transfer=><div key={transfer.id}><strong>{transfer.organizationName}: {money.format(transfer.amount)} de {money.format(transfer.expectedAmount)}</strong><small>{transfer.reference} · {statusLabel(transfer.status)}</small>{grandWrite&&transfer.status==='submitted'&&<div className="hospitalaria-review-actions"><input aria-label="Observación de transferencia" value={reviewNotes} onChange={e=>setReviewNotes(e.target.value)} placeholder="Observación si hay diferencia"/><button className="regularity-secondary" disabled={busy||!reviewNotes.trim()} onClick={()=>void execute(()=>api.reviewDeathReplenishmentTransfer(transfer.id,'observed',reviewNotes),'Transferencia observada; regularidad hospitalaria queda pendiente.')}>Observar</button><button className="regularity-primary" disabled={busy||transfer.amount!==transfer.expectedAmount} onClick={()=>void execute(()=>api.reviewDeathReplenishmentTransfer(transfer.id,'reconciled','Transferencia verificada por Gran Hospitalaria.'),'Transferencia conciliada y regularidad hospitalaria actualizada.')}>Dar visto bueno</button></div>}</div>)}</div></article>)}
      </section>
      </WorkspacePanel>
      <WorkspacePanel id="padron" active={grandTab==='padron'}>{grandTab==='padron'&&<AssemblyBalancesPanel api={api} canWrite={grandWrite} source="gran_hospitalaria"/>}</WorkspacePanel>
      {regularitySlot&&grandWrite&&<WorkspacePanel id="regularidad" key={grandKey} active={grandTab==='regularidad'}>{regularitySlot}</WorkspacePanel>}
    </>
  }

  if(canReadLocal&&!localView)return <>
    <section className="page-heading"><h1>Tronco de Beneficencia y estado mensual</h1><p>Fondo independiente de Tesorería.</p></section>
    <label className="regularity-field"><span>Taller</span><select value={organizationId} onChange={e=>setOrganizationId(e.target.value)}>{organizations.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></label>
    <p role="status">{localAccess.error??(localAccess.access?'El perfil no permite consultar Hospitalaria en este Taller.':'Comprobando acceso a Hospitalaria…')}</p>
  </>

  return <>
    <section className="page-heading"><div><p className="eyebrow">{canManageLocal?'Tronco de Beneficencia y estado mensual':'Venerable Maestro · inspección · Tronco de Beneficencia y estado mensual'}</p><h1>Hospitalaria del Taller</h1><p>Tronco de Beneficencia y estado mensual. Fondo independiente de Tesorería. Los antecedentes personales de socorros permanecen restringidos al Taller; Gran Hospitalaria recibe sólo la rendición agregada.</p></div><span className="count-badge">{period}</span></section>
    {message&&<div className="regularity-success" role="status">{message}</div>}{error&&<div className="error-banner" role="alert">{error}</div>}
    <section className="panel treasury-toolbar"><label className="regularity-field"><span>Taller</span><select value={organizationId} disabled={busy} onChange={e=>setOrganizationId(e.target.value)}>{organizations.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></label><label className="regularity-field"><span>Período</span><input type="month" value={period} disabled={busy} onChange={e=>setPeriod(e.target.value)}/></label></section>

    <WorkspaceTabs label="Secciones de Hospitalaria" active={localTab} onChange={setLocalTab} hub={{ title: 'Hospitalaria del Taller', hints: { resumen: 'Gastos por autorizar y estado del Taller' } }} tabs={[{id:'resumen' as const,icon:'report' as const,label:'Resumen y autorizaciones',badge:pendingExpenses.length||undefined},{id:'movimientos' as const,icon:'treasury' as const,label:'Movimientos'},...(canManageLocal&&localReplenishments?[{id:'reposiciones' as const,icon:'hospitalaria' as const,label:'Reposiciones'}]:[]),...(canManageLocal?[{id:'rendicion' as const,icon:'documents' as const,label:'Rendición mensual'}]:[]),...(regularitySlot&&grandWrite?[{id:'regularidad' as const,icon:'members' as const,label:'Regularidad de miembros'}]:[])]} />
    <WorkspacePanel id="resumen" active={localTab==='resumen'}>
    <section className="treasury-kpis">
      <article><span>Ingresos Tronco</span><strong>{money.format(summary?.income??0)}</strong></article>
      <article><span>Socorros/egresos aprobados</span><strong>{money.format(summary?.approvedExpenses??0)}</strong></article>
      <article><span>Saldo período</span><strong>{money.format(summary?.periodNet??0)}</strong></article>
      <article className={(summary?.pendingExpenses??0)>0?'difference':'balanced'}><span>Egresos pendientes</span><strong>{summary?.pendingExpenses??0}</strong></article>
    </section>
    <section className="panel">
      <p className="eyebrow">Socorros por autorizar</p><h2>Venerable Maestro o Consejo de Administración</h2>
      {pendingExpenses.length===0?<p>No hay egresos pendientes.</p>:pendingExpenses.map(item=>{
        const matching=aidDecisions.filter(x=>x.amount===item.amount)
        return <div className="payment-row" key={item.id}><span>{formatDate(item.movementDate)} · {categoryLabel(item.category)}</span><strong>{money.format(item.amount)}</strong><small>{item.evidenceReference??'Sin respaldo'}</small>
          {localApprove&&<button type="button" className="regularity-primary" disabled={busy} onClick={()=>void execute(()=>api.approveLodgeHospitalariaExpense(item.id),'Socorro autorizado por el Venerable Maestro.')}>Aprobar como Venerable</button>}
          {localWrite&&item.category==='charity_aid'&&<select aria-label="Acuerdo del Consejo" defaultValue="" onChange={e=>{if(e.target.value)void execute(()=>api.approveLodgeHospitalariaExpenseByCouncil(item.id,e.target.value),'Socorro vinculado a acuerdo aprobado del Consejo.')}}><option value="">Vincular acuerdo del Consejo…</option>{matching.map(decision=><option key={decision.id} value={decision.id}>{formatDate(decision.sessionDate)} · {money.format(decision.amount??0)}</option>)}</select>}
        </div>
      })}
    </section>
    </WorkspacePanel>
    <WorkspacePanel id="movimientos" active={localTab==='movimientos'}>
    {localCreate&&<section className="panel">
      <p className="eyebrow">Registro reservado del Taller</p><h2>Movimiento del Tronco de Beneficencia</h2>
      <HelpNote>Registra aquí cada ingreso o socorro del Tronco de Beneficencia. Los socorros quedan esperando la autorización del Venerable Maestro o del Consejo.</HelpNote>
      <div className="action-bar treasury-action-bar"><ActionDrawer label="Registrar movimiento" description="Ingreso o socorro del Tronco de Beneficencia, con su respaldo." confirmMessage="Se registrará el movimiento. Si es un socorro, quedará pendiente de autorización."><form className="regularity-form hospitalaria-drawer-form" onSubmit={event=>{event.preventDefault();void createMovement()}}>
        <label className="regularity-field"><span>Tipo</span><select value={movementType} onChange={e=>{const next=e.target.value as 'income'|'expense';setMovementType(next);setCategory(next==='income'?'charity_bag':'charity_aid')}}><option value="income">Ingreso / aporte</option><option value="expense">Socorro / egreso</option></select></label>
        <label className="regularity-field"><span>Categoría</span><select value={category} onChange={e=>setCategory(e.target.value as HospitalariaMovementCategory)}>{movementType==='income'?<><option value="charity_bag">Tronco de Beneficencia</option><option value="voluntary_contribution">Aporte voluntario</option><option value="death_replenishment">Reposición por fallecimiento</option><option value="annual_replenishment_fund">Fondo anual/reposición</option><option value="initiation_fee">Aporte de iniciación</option></>:<><option value="charity_aid">Socorro / ayuda</option><option value="supplies">Insumos de beneficencia</option><option value="ceremony">Obra/actividad de beneficencia</option></>}</select></label>
        <label className="regularity-field"><span>Monto</span><input type="number" min="1" value={amount||''} onChange={e=>setAmount(Number(e.target.value))}/></label>
        <label className="regularity-field"><span>Fecha</span><input type="date" value={movementDate} onChange={e=>setMovementDate(e.target.value)}/></label>
        {movementType==='expense'&&<><label className="regularity-field"><span>Referencia reservada</span><input value={memberReference} onChange={e=>setMemberReference(e.target.value)} placeholder="ID interno o referencia; evitar diagnóstico"/></label><label className="regularity-field"><span>Destino resumido</span><input value={destination} onChange={e=>setDestination(e.target.value)} placeholder="Socorro / obra"/></label></>}
        <label className="regularity-field"><span>Respaldo</span><input value={evidenceReference} onChange={e=>setEvidenceReference(e.target.value)} placeholder="Acta, comprobante o referencia"/></label>
        <label className="regularity-field"><span>Observación reservada</span><input value={observation} onChange={e=>setObservation(e.target.value)}/></label>
        
<button type="submit" className="regularity-primary" disabled={busy||amount<=0||(movementType==='expense'&&!evidenceReference.trim())}>Registrar movimiento</button></form></ActionDrawer>      </div>
    </section>}
    <section className="panel">
      <p className="eyebrow">Libro reservado Hospitalaria</p><h2>Movimientos del período</h2>
      {summary?.items.length?<div className="table-scroll"><table className="treasury-table"><thead><tr><th>Fecha</th><th>Tipo</th><th>Categoría</th><th>Monto</th><th>Autorización</th><th>Respaldo</th></tr></thead><tbody>{summary.items.map(item=><tr key={item.id}><td>{formatDate(item.movementDate)}</td><td>{item.movementType==='income'?'Ingreso':'Egreso'}</td><td>{categoryLabel(item.category)}</td><td>{money.format(item.amount)}</td><td>{approvalLabel(item)}</td><td>{item.evidenceReference??'—'}</td></tr>)}</tbody></table></div>:<p>No existen movimientos para el período.</p>}
    </section>
    </WorkspacePanel>
    <WorkspacePanel id="reposiciones" active={localTab==='reposiciones'}>
    {canManageLocal&&localReplenishments&&<section className="panel">
      <p className="eyebrow">Hospitalaria del Taller · obligaciones individuales</p><h2>Reposiciones por fallecimiento</h2>{localCreate&&<RegisterHospitalariaDeath key={`${accessKey}:defuncion`} api={api} organizationId={organizationId} onRecorded={refreshLocal} />}<p>El cobro se genera por cada hermano activo del Taller. Registra cada abono con su comprobante; al pagarse todo el caso, se habilita la transferencia a Gran Hospitalaria.</p><div className="action-bar"><button type="button" className="regularity-secondary" aria-expanded={showDebtReport} onClick={()=>setShowDebtReport(v=>!v)}>{showDebtReport?'Ocultar reporte de cobro':'Reporte de cobro por hermano'}</button></div>{showDebtReport&&<DebtCollectionReport title="Reposiciones pendientes por hermano" organizationName={organizations.find(x=>x.id===organizationId)?organizationDisplayName(organizations.find(x=>x.id===organizationId)!.name,organizations.find(x=>x.id===organizationId)!.number):'Taller'} periodLabel={`Al ${formatDate(todayInChile())}`} itemsLabel="Reposiciones pendientes" totalLabel="Total por reposición" note="Solo se incluyen hermanos con deuda en las reposiciones de esta página." {...hospitalariaDebtMatrix(localReplenishments.items)} emptyText="No hay reposiciones pendientes de cobro." />}
      {localReplenishments.cases.map(item=><article className="hospitalaria-submission-card" key={item.caseId}><div><h3>{item.deceasedDisplayName}</h3><p>Defunción {formatDate(item.deathDate)}</p></div><div><strong>{money.format(item.paidAmount)} / {money.format(item.dueAmount)}</strong><small>{item.allPaid?'Cobro completo':'Cobro pendiente'}</small></div>{localWrite&&item.allPaid&&(!item.transfer||item.transfer.status==='observed')&&<TransferForm busy={busy} amount={item.dueAmount} onSubmit={payload=>void execute(()=>api.submitDeathReplenishmentTransfer(item.caseId,organizationId,payload),'Transferencia enviada a Gran Hospitalaria para conciliación.')} />}{item.transfer&&<small>Última transferencia: {money.format(item.transfer.amount)} · {item.transfer.reference} · {statusLabel(item.transfer.status)}{item.transfer.status==='observed'?' · Puede registrar una nueva transferencia corregida.':''}</small>}</article>)}
      <div className="table-scroll"><table className="treasury-table"><thead><tr><th>Hermano obligado</th><th>Hermano fallecido</th><th>Reposición</th><th>Pagado</th><th>Saldo / registro</th></tr></thead><tbody>{localReplenishments.items.map(item=><tr key={item.id}><td>{item.memberDisplayName}</td><td>{item.deceasedDisplayName}</td><td>{money.format(item.amountDue)}</td><td>{money.format(item.paidAmount)}</td><td>{item.balance>0&&localWrite?<ReplenishmentPaymentForm item={item} busy={busy} onSubmit={payload=>void execute(()=>api.addDeathReplenishmentPayment(item.id,organizationId,payload),'Pago de reposición registrado y asociado al hermano fallecido.')}/>:<span>{item.balance>0?'Pendiente':'Pagado'} · {item.payments.map(x=>x.receiptNumber).join(', ')}</span>}</td></tr>)}</tbody></table></div>
    </section>}
    </WorkspacePanel>
    <WorkspacePanel id="rendicion" active={localTab==='rendicion'}>
      <WorkshopContributions key={`${accessKey}:aportes`} api={api} organizationId={organizationId} period={period} grand={false} canCreate={false} canWrite={localWrite} />
    {canManageLocal&&<section className="panel">
      <p className="eyebrow">Estado mensual al Consejo / Gran Hospitalaria</p><h2>Rendición agregada {period}</h2>
      <p>El sistema recalcula ingresos y egresos aprobados. La rendición no contiene beneficiarios ni observaciones privadas.</p>
      {localWrite&&<div className="action-bar treasury-action-bar"><ActionDrawer label="Preparar rendición" tone="secondary" description="Reposición del período, pago y revisión del Consejo." confirmMessage="Se guardará la rendición del período como borrador."><form className="regularity-form hospitalaria-drawer-form" onSubmit={event=>{event.preventDefault();void saveSubmission()}}>
        <label className="regularity-field"><span>Reposición/obligación del período</span><input type="number" min="0" value={replenishmentDue} onChange={e=>setReplenishmentDue(Number(e.target.value))}/></label>
        <label className="regularity-field"><span>Reposición pagada</span><input type="number" min="0" value={replenishmentPaid} onChange={e=>setReplenishmentPaid(Number(e.target.value))}/></label>
        <label className="regularity-field"><span>Referencia de pago</span><input value={paymentReference} onChange={e=>setPaymentReference(e.target.value)} placeholder="Comprobante / transferencia"/></label>
        <label className="regularity-field"><span>Revisión del Consejo</span><select value={councilReviewId} onChange={e=>setCouncilReviewId(e.target.value)}><option value="">Seleccione revisión mensual…</option>{councilReviews.map(x=><option key={x.id} value={x.id}>{formatDate(x.sessionDate)} · {x.periodLabel}</option>)}</select></label>
        <button type="submit" className="regularity-primary" disabled={busy||replenishmentPaid>0&&!paymentReference.trim()}>Guardar rendición</button></form></ActionDrawer><button type="button" className="regularity-primary" disabled={busy||!submission||submission.status!=='draft'||submission.pendingExpenseCount>0||!submission.councilFinancialReviewId} onClick={()=>void submit()}>Enviar a Gran Hospitalaria</button>      </div>}
      {submission&&<div className="payment-row"><span>Estado: {statusLabel(submission.status)}</span><strong>Diferencia reposición: {money.format(submission.differenceAmount)}</strong><small>Ingresos {money.format(submission.incomeAmount)} · Egresos aprobados {money.format(submission.approvedExpenseAmount)} · {submission.movementCount} movimientos agregados</small></div>}
    </section>}
    </WorkspacePanel>
    {regularitySlot&&grandWrite&&<WorkspacePanel id="regularidad" key={grandKey} active={localTab==='regularidad'}>{regularitySlot}</WorkspacePanel>}
  </>
}

function statusLabel(value:string){return value==='draft'?'Borrador':value==='submitted'?'Enviada':value==='observed'?'Observada':value==='reconciled'?'Conciliada':value==='pending'?'Pendiente':value==='partial'?'Pago parcial':value}
function categoryLabel(value:string){return value==='charity_bag'?'Tronco de Beneficencia':value==='voluntary_contribution'?'Aporte voluntario':value==='death_replenishment'?'Reposición por fallecimiento':value==='annual_replenishment_fund'?'Fondo/reposición anual':value==='initiation_fee'?'Aporte iniciación':value==='charity_aid'?'Socorro/ayuda':value==='supplies'?'Insumos':'Obra/actividad'}
function approvalLabel(item:{approvalStatus:string;approvalSource:string|null}){if(item.approvalStatus==='not_required')return'No requerida';if(item.approvalStatus==='pending_approval')return'Pendiente';return item.approvalSource==='lodge_council'?'Consejo':'Venerable'}
function todayInChile(){return new Intl.DateTimeFormat('en-CA',{timeZone:'America/Santiago',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date())}
function currentPeriodInChile(){return todayInChile().slice(0,7)}
function monthEnd(year:number,month:number){return `${year}-${String(month).padStart(2,'0')}-${String(new Date(Date.UTC(year,month,0)).getUTCDate()).padStart(2,'0')}`}
function formatDate(value:string){const [y,m,d]=value.split('-').map(Number);return y&&m&&d?new Intl.DateTimeFormat('es-CL',{dateStyle:'medium',timeZone:'America/Santiago'}).format(new Date(Date.UTC(y,m-1,d,12))):value}
function toMessage(reason:unknown){return reason instanceof Error?reason.message:'No fue posible completar la operación de Hospitalaria.'}

function ReplenishmentPaymentForm({item,busy,onSubmit}:{item:WorkshopDeathReplenishments['items'][number];busy:boolean;onSubmit:(payload:{amount:number;paymentMethod:string;paymentDate:string;reference:string})=>void}){
  const [amount,setAmount]=useState(item.balance);const [paymentMethod,setPaymentMethod]=useState('transfer');const [paymentDate,setPaymentDate]=useState(todayInChile());const [reference,setReference]=useState('')
  return <ActionDrawer label="Registrar pago" tone="secondary" description="Monto, medio y fecha del pago de reposición del hermano." confirmMessage="Se registrará el pago de reposición."><form className="replenishment-inline-form" onSubmit={event=>{event.preventDefault();onSubmit({amount,paymentMethod,paymentDate,reference})}}><input aria-label={`Monto de reposición de ${item.memberDisplayName}`} type="number" min="1" max={item.balance} value={amount} onChange={e=>setAmount(Number(e.target.value))}/><select aria-label="Medio de pago de reposición" value={paymentMethod} onChange={e=>setPaymentMethod(e.target.value)}><option value="transfer">Transferencia</option><option value="deposit">Depósito</option><option value="cash">Efectivo</option></select><input aria-label="Fecha de pago de reposición" type="date" value={paymentDate} onChange={e=>setPaymentDate(e.target.value)}/><input aria-label="Comprobante de pago de reposición" required value={reference} onChange={e=>setReference(e.target.value)} placeholder="Comprobante / referencia"/><button className="regularity-primary" disabled={busy||amount<=0||amount>item.balance||!reference.trim()}>Registrar pago</button></form></ActionDrawer>
}

function TransferForm({busy,amount,onSubmit}:{busy:boolean;amount:number;onSubmit:(payload:{amount:number;transferDate:string;reference:string})=>void}){
  const [transferDate,setTransferDate]=useState(todayInChile());const [reference,setReference]=useState('')
  return <ActionDrawer label="Registrar transferencia" tone="secondary" description="Transferencia del total de reposiciones a Gran Hospitalaria." confirmMessage="Se registrará la transferencia a Gran Hospitalaria."><form className="replenishment-inline-form" onSubmit={event=>{event.preventDefault();onSubmit({amount,transferDate,reference})}}><strong>Transferir {money.format(amount)} a Gran Hospitalaria</strong><input aria-label="Fecha de transferencia" type="date" value={transferDate} onChange={e=>setTransferDate(e.target.value)}/><input aria-label="Comprobante transferencia a Gran Hospitalaria" required value={reference} onChange={e=>setReference(e.target.value)} placeholder="Referencia de transferencia"/><button className="regularity-primary" disabled={busy||!reference.trim()}>Enviar transferencia para visto bueno</button></form></ActionDrawer>
}

/** Reposiciones por fallecimiento con saldo: columnas = hermanos fallecidos, filas = hermanos obligados. */
function hospitalariaDebtMatrix(items:{memberId:string;memberDisplayName:string;caseId:string;deceasedDisplayName:string;deathDate:string;balance:number}[]):{columns:DebtColumn[];rows:DebtRow[]}{
  const columns=new Map<string,{column:DebtColumn;date:string}>()
  const rows=new Map<string,DebtRow>()
  for(const item of items){
    if(item.balance<=0)continue
    if(!columns.has(item.caseId))columns.set(item.caseId,{column:{key:item.caseId,label:item.deceasedDisplayName,sublabel:formatDate(item.deathDate)},date:item.deathDate})
    const row=rows.get(item.memberId)??{id:item.memberId,name:item.memberDisplayName,amounts:{}}
    row.amounts[item.caseId]=(row.amounts[item.caseId]??0)+item.balance
    rows.set(item.memberId,row)
  }
  return{columns:[...columns.values()].sort((a,b)=>b.date.localeCompare(a.date)).map(x=>x.column),rows:[...rows.values()]}
}
