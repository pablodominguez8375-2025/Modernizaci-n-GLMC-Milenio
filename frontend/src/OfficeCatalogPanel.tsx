import { useEffect, useState } from 'react'
import type { BootstrapApiClient, OfficeDefinition } from './api/bootstrapApi'

export default function OfficeCatalogPanel({ api }: { api: BootstrapApiClient }) {
  const [items,setItems]=useState<OfficeDefinition[]>([])
  const [name,setName]=useState(''); const [code,setCode]=useState(''); const [adjunct,setAdjunct]=useState(false)
  const [message,setMessage]=useState<string|null>(null); const [error,setError]=useState<string|null>(null)
  const load=()=>api.catalog().then(x=>setItems(x.officeDefinitions)).catch(e=>setError(e instanceof Error?e.message:'No fue posible cargar el catálogo.'))
  useEffect(()=>{void load()},[])
  async function create(){setError(null);setMessage(null);try{await api.createOffice({code,name,isAdjunct:adjunct,isPrimary:false,category:'administrative'});setName('');setCode('');setMessage('Cargo creado.');await load()}catch(e){setError(e instanceof Error?e.message:'No fue posible crear el cargo.')}}
  async function toggle(item:OfficeDefinition){try{await api.updateOffice(item.code,{isActive:!item.isActive});await load()}catch(e){setError(e instanceof Error?e.message:'No fue posible actualizar el cargo.')}}
  return <section className="workspace-card" aria-label="Catálogo institucional de cargos"><header><p className="eyebrow">Sistema · Catálogos</p><h2>Cargos institucionales por Taller</h2><p>Los cargos se asignan por separado de los perfiles técnicos. Los adjuntos no heredan permisos automáticamente.</p></header>
    {message&&<div className="regularity-success" role="status">{message}</div>}{error&&<div className="error-banner" role="alert">{error}</div>}
    <div className="form-grid"><label>Código<input value={code} onChange={e=>setCode(e.target.value)} placeholder="treasurer_deputy"/></label><label>Nombre visible<input value={name} onChange={e=>setName(e.target.value)} placeholder="Tesorero Adjunto"/></label><label className="checkbox-label"><input type="checkbox" checked={adjunct} onChange={e=>setAdjunct(e.target.checked)}/> Cargo adjunto</label><button type="button" onClick={()=>void create()} disabled={!code.trim()||!name.trim()}>Crear cargo</button></div>
    <div className="table-scroll"><table><thead><tr><th>Código</th><th>Cargo</th><th>Tipo</th><th>Estado</th><th>Acción</th></tr></thead><tbody>{items.map(item=><tr key={item.code}><td><code>{item.code}</code></td><td>{item.name}</td><td>{item.isAdjunct?'Adjunto':item.isPrimary?'Base':'Institucional'}</td><td>{item.isActive?'Vigente':'Inactivo'}</td><td><button type="button" onClick={()=>void toggle(item)}>{item.isActive?'Desactivar':'Activar'}</button></td></tr>)}</tbody></table></div>
  </section>
}
