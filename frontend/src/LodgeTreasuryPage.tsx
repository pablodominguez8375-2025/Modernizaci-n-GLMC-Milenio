import { useTreasuryAccess } from './useTreasuryAccess'
import { useEffect, useState } from 'react'
import { type OrganizationOption, type PmgmApiClient, type TreasuryTerritory } from './api/pmgmApi'
import LodgeTreasuryPanel from './LodgeTreasuryPanel'
import TreasuryRoleNavigation from './TreasuryRoleNavigation'
import TreasuryStatementPage from './TreasuryStatementPage'
import { organizationDisplayName } from './displayFormat'

type LocalSection = 'summary' | 'collection' | 'movements' | 'statement' | 'settings' | 'reports'

export default function LodgeTreasuryPage({api,canManage,canApproveExpenses,canRead=false}:{api:PmgmApiClient;canManage:boolean;canApproveExpenses:boolean;canRead?:boolean}){
 const [organizations,setOrganizations]=useState<OrganizationOption[]>([]);const [organizationId,setOrganizationId]=useState('')
 const {access,error}=useTreasuryAccess(api,organizationId)
 const allowed=access?.actions??[]
 // Auditoría (Sponsor 16-dic): el Venerable y el Orador ven toda la Tesorería del Taller en solo lectura; el Venerable además autoriza egresos.
 const readOnly=!canManage&&canRead
 const [section,setSection]=useState<LocalSection>(canManage||readOnly?'summary':'movements')
 useEffect(()=>{void api.getOrganizationOptions().then(response=>{setOrganizations(response.items);setOrganizationId(current=>current||response.items[0]?.id||'')})},[api])
 const [territories,setTerritories]=useState<Record<string,TreasuryTerritory|null>>({})
 useEffect(()=>{if(organizationId)void api.getTreasuryTerritory(organizationId).then(result=>setTerritories(current=>({...current,[organizationId]:result.territory}))).catch(()=>setTerritories(current=>({...current,[organizationId]:null})))},[api,organizationId])
 const sections = canManage
  ? [
    {id:'summary',label:'Resumen',description:'Estado del mes y cuotas vigentes',icon:'report' as const},
    {id:'collection',label:'Cuotas y Cobranzas',description:'Saldos individuales y pagos',icon:'members' as const},
    {id:'movements',label:'Ingresos y Egresos',description:'Caja local y aprobación de egresos',icon:'treasury' as const},
    {id:'statement',label:'Cuadro mensual',description:'Pago y envío a Gran Tesorería',icon:'documents' as const},
    {id:'settings',label:'Configuraciones',description:'Cuotas, categorías y parámetros',icon:'settings' as const},
    {id:'reports',label:'Reportes',description:'Libro de movimientos y cuadratura',icon:'dataQuality' as const},
   ]
  : readOnly
  ? [
    {id:'summary',label:'Resumen',description:'Estado del mes y cuotas vigentes',icon:'report' as const},
    {id:'collection',label:'Cuotas y Cobranzas',description:'Saldos individuales y pagos (solo lectura)',icon:'members' as const},
    {id:'movements',label:canApproveExpenses?'Ingresos y Egresos (autorizar)':'Ingresos y Egresos',description:canApproveExpenses?'Caja local y autorización de egresos':'Caja local (solo lectura)',icon:'treasury' as const},
    {id:'statement',label:'Cuadro mensual',description:'Pago y envío a Gran Tesorería (solo lectura)',icon:'documents' as const},
    {id:'settings',label:'Configuraciones',description:'Cuotas, categorías y parámetros (solo lectura)',icon:'settings' as const},
    {id:'reports',label:'Reportes',description:'Libro de movimientos y cuadratura',icon:'dataQuality' as const},
   ]
  : [{id:'movements',label:'Egresos por autorizar',description:'Revisión exclusiva del Venerable Maestro',icon:'check' as const}]
 return <div className="lodge-product-page"><section className="lodge-product-heading"><div><p className="lodge-product-breadcrumb">Taller <span>›</span> Tesorería</p><h1>{canManage||readOnly?'Tesorería del Taller':'Revisión de egresos de Tesorería'}</h1><p>{canManage?'Todo lo necesario para recaudar, registrar y rendir la Tesorería del Taller.':readOnly?(canApproveExpenses?'Vista de auditoría: usted ve todos los movimientos y reportes, y autoriza los egresos. No modifica cuotas ni pagos.':'Vista de consulta: ve los mismos movimientos y reportes de Tesorería, sin modificar nada.'):'El Venerable Maestro revisa y autoriza egresos, sin modificar cuotas ni pagos.'}</p></div>{organizations.length===1?<div className="lodge-organization-select single-organization"><span>Taller</span><strong>{organizationDisplayName(organizations[0].name, organizations[0].number)}</strong></div>:<label className="lodge-organization-select"><span>Taller</span><select value={organizationId} onChange={e=>setOrganizationId(e.target.value)}><option value="">Seleccione…</option>{organizations.map(x=><option key={x.id} value={x.id}>{organizationDisplayName(x.name, x.number)}</option>)}</select></label>}</section>
 <TreasuryRoleNavigation title={canManage||readOnly?'Tesorería del Taller':'Autorizaciones del Venerable'} sections={sections} active={section} onChange={id=>setSection(id as LocalSection)}/>
 {error&&<p role="alert">{error}</p>}
 {organizationId&&!access&&!error&&<p role="status">Comprobando acceso…</p>}
 {access&&!allowed.includes('view')&&<p role="alert">No tiene acceso a Tesorería en este Taller.</p>}
 {allowed.includes('view')&&organizationId&&section!=='statement'&&<LodgeTreasuryPanel api={api} organizationId={organizationId} organizationName={(()=>{const o=organizations.find(x=>x.id===organizationId);return o?organizationDisplayName(o.name,o.number):undefined})()} treasuryTerritory={territories[organizationId]??null} canManage={canManage} readOnly={readOnly} canApproveExpenses={canApproveExpenses} actions={allowed} section={section}/>}
 {allowed.includes('view')&&(canManage||readOnly)&&section==='statement'&&<TreasuryStatementPage api={api} canPrepare={canManage} actions={readOnly?['view','print'] as typeof allowed:allowed} canReview={false} organizationId={organizationId}/>}</div>
}
