import { useEffect, useState } from 'react'
import type { BootstrapApiClient, OfficeDefinition } from './api/bootstrapApi'

type OfficeCategory = 'administrative' | 'ritual'

export default function OfficeCatalogPanel({ api }: { api: BootstrapApiClient }) {
  const [items, setItems] = useState<OfficeDefinition[]>([])
  const [name, setName] = useState('')
  const [code, setCode] = useState('')
  const [category, setCategory] = useState<OfficeCategory>('administrative')
  const [description, setDescription] = useState('')
  const [adjunct, setAdjunct] = useState(false)
  const [editingCode, setEditingCode] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = () => api.catalog().then(x => setItems(x.officeDefinitions)).catch(e => setError(e instanceof Error ? e.message : 'No fue posible cargar el catálogo.'))
  useEffect(() => { void load() }, [])

  async function mutate(codeValue: string, body: Record<string, unknown>) {
    if (api.useMocks) {
      const catalog = await api.catalog()
      const item = catalog.officeDefinitions.find(x => x.code === codeValue)
      if (item) Object.assign(item, body)
      return
    }
    const token = await api.getAccessToken?.()
    if (!token) throw new Error('Debe ingresar como Superadmin.')
    const response = await fetch(api.baseUrl + '/api/platform/bootstrap/catalog/offices/' + encodeURIComponent(codeValue), { method: 'PATCH', headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + token }, body: JSON.stringify({ code: codeValue, ...body }), credentials: 'omit', cache: 'no-store' })
    if (!response.ok) throw new Error('La API respondió ' + response.status + '.')
  }

  function resetForm() { setName(''); setCode(''); setCategory('administrative'); setDescription(''); setAdjunct(false); setEditingCode(null) }

  async function save() {
    setError(null); setMessage(null)
    try {
      const payload = { name: name.trim(), category, description: description.trim() || null, isAdjunct: adjunct }
      if (editingCode) {
        await mutate(editingCode, payload); resetForm(); setMessage('Cargo actualizado.')
      } else if (api.useMocks) {
        const catalog = await api.catalog(); catalog.officeDefinitions.push({ code: code.trim(), ...payload, isPrimary: false, isActive: true, aliasesJson: null }); resetForm(); setMessage('Cargo creado.')
      } else {
        const token = await api.getAccessToken?.(); if (!token) throw new Error('Debe ingresar como Superadmin.')
        const response = await fetch(api.baseUrl + '/api/platform/bootstrap/catalog/offices', { method: 'POST', headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + token }, body: JSON.stringify({ code: code.trim(), ...payload, isPrimary: false }), credentials: 'omit', cache: 'no-store' })
        if (!response.ok) throw new Error('La API respondió ' + response.status + '.')
        resetForm(); setMessage('Cargo creado.')
      }
      await load()
    } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible guardar el cargo.') }
  }

  function startEditing(item: OfficeDefinition) {
    setEditingCode(item.code); setCode(item.code); setName(item.name); setCategory(item.category === 'ritual' ? 'ritual' : 'administrative'); setDescription(item.description ?? ''); setAdjunct(item.isAdjunct ?? false); setMessage(null); setError(null); window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  async function toggle(item: OfficeDefinition) { try { await mutate(item.code, { isActive: !item.isActive }); await load() } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible actualizar el cargo.') } }

  async function exportCsv() {
    setError(null)
    try {
      if (api.useMocks) {
        const header = 'code,name,category,description,isAdjunct,isPrimary,isActive,sortOrder'; const csv = [header, ...items.map(x => [x.code, x.name, x.category, x.description ?? '', x.isAdjunct ?? false, x.isPrimary, x.isActive, 0].map(v => `"${String(v).replaceAll('"', '""')}"`).join(','))].join('\r\n') + '\r\n'; const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' })); const link = document.createElement('a'); link.href = url; link.download = 'catalogo-cargos.csv'; link.click(); URL.revokeObjectURL(url); return
      }
      const token = await api.getAccessToken?.(); if (!token) throw new Error('Debe ingresar como Superadmin.')
      const response = await fetch(api.baseUrl + '/api/platform/bootstrap/catalog/offices.csv', { headers: { Authorization: 'Bearer ' + token }, credentials: 'omit', cache: 'no-store' }); if (!response.ok) throw new Error('La API respondió ' + response.status + '.'); const blob = await response.blob(); const url = URL.createObjectURL(blob); const link = document.createElement('a'); link.href = url; link.download = 'catalogo-cargos.csv'; link.click(); URL.revokeObjectURL(url)
    } catch (e) { setError(e instanceof Error ? e.message : 'No fue posible exportar el catálogo.') }
  }

  const isEditing = editingCode !== null
  return <section className="workspace-card" aria-label="Catálogo institucional de cargos"><header><p className="eyebrow">Sistema · Catálogos</p><h2>Cargos institucionales por Taller</h2><p>Los cargos se asignan por separado de los perfiles técnicos. Un cargo adjunto es un apoyo del cargo principal y no hereda permisos automáticamente.</p></header>
    {message && <div className="regularity-success" role="status">{message}</div>}{error && <div className="error-banner" role="alert">{error}</div>}
    <div className="form-grid office-catalog-form"><label>Código<input value={code} readOnly={isEditing} onChange={e => setCode(e.target.value)} placeholder="treasurer_deputy" /></label><label>Nombre visible<input value={name} onChange={e => setName(e.target.value)} placeholder="Tesorero Adjunto" /></label><label>Categoría<select value={category} onChange={e => setCategory(e.target.value as OfficeCategory)}><option value="administrative">Administrativo</option><option value="ritual">Ritual</option></select></label><label>Descripción <span className="field-hint">Opcional</span><input value={description} maxLength={1200} onChange={e => setDescription(e.target.value)} placeholder="Función o alcance del cargo" /></label><label className="office-catalog-checkbox"><input type="checkbox" checked={adjunct} onChange={e => setAdjunct(e.target.checked)} /><span>Cargo adjunto <small>(apoyo; no hereda permisos)</small></span></label><div className="office-catalog-actions"><button type="button" onClick={() => void save()} disabled={!name.trim() || (!isEditing && !code.trim())}>{isEditing ? 'Guardar cambios' : 'Crear cargo'}</button>{isEditing && <button type="button" className="secondary" onClick={resetForm}>Cancelar edición</button>}<button type="button" className="secondary" onClick={() => void exportCsv()}>Exportar CSV</button></div></div>
    <div className="table-scroll"><table><thead><tr><th>Código</th><th>Cargo</th><th>Categoría</th><th>Descripción</th><th>Tipo</th><th>Estado</th><th>Acción</th></tr></thead><tbody>{items.map(item => <tr key={item.code}><td><code>{item.code}</code></td><td>{item.name}</td><td>{item.category === 'ritual' ? 'Ritual' : 'Administrativo'}</td><td>{item.description || '—'}</td><td>{item.isAdjunct ? 'Adjunto' : item.isPrimary ? 'Base' : 'Institucional'}</td><td>{item.isActive ? 'Vigente' : 'Inactivo'}</td><td><button type="button" onClick={() => startEditing(item)}>Editar</button>{!item.isPrimary && <button type="button" onClick={() => void toggle(item)}>{item.isActive ? 'Desactivar' : 'Activar'}</button>}</td></tr>)}</tbody></table></div>
  </section>
}
