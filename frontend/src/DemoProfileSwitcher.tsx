import type { DemoProfileKey } from './demoProfiles'
import './demoProfileSwitcher.css'

interface DemoProfileSwitcherProps {
  value: DemoProfileKey
  onChange: (value: DemoProfileKey) => void
}

export default function DemoProfileSwitcher({ value, onChange }: DemoProfileSwitcherProps) {
  const showcaseSha = (import.meta.env.VITE_SHOWCASE_SHA ?? '').trim()
  const shortSha = showcaseSha ? showcaseSha.slice(0, 7) : ''

  return <label
    className="demo-profile-switcher"
    data-showcase-sha={showcaseSha || undefined}
    title="Demo pública de Proyecto Centenario. Usa exclusivamente datos ficticios y no está conectada a la VM institucional."
  >
    <span className="demo-public-label">
      <span className="demo-public-long">Demo pública · datos ficticios</span>
      <span className="demo-public-short">Demo</span>
      {shortSha && <span className="demo-public-sha"> · {shortSha}</span>}
    </span>
    <span className="demo-profile-label">Perfil QA</span>
    <select value={value} onChange={event => onChange(event.target.value as DemoProfileKey)} aria-label="Seleccionar perfil de demostración">
      <option value="brother">Hermano</option>
      <option value="lodge">Venerable Maestro</option>
      <option value="lodgeTreasurer">Tesorero del Taller</option>
      <option value="lodgeSecretary">Secretaría del Taller</option>
      <option value="lodgeHospitalaria">Hospitalaria del Taller</option>
      <option value="lodgeOrator">Orador del Taller</option>
      <option value="lodgeMasterOfCeremonies">Maestro de Ceremonias</option>
      <option value="lodgeFirstWarden">Primer Vigilante</option>
      <option value="lodgeSecondWarden">Segundo Vigilante</option>
      <option value="lodgePastMaster">Ex Venerable Maestro</option>
      <option value="grandFirstWarden">Gran Primer Vigilante</option>
      <option value="grandSecondWarden">Gran Segundo Vigilante</option>
      <option value="grandOrator">Gran Orador</option>
      <option value="immediatePastGrandMaster">Inmediato Ex Gran Maestro</option>
      <option value="instructionDepartmentHead">Jefatura de Docencia</option>
      <option value="grandArchivist">Gran Archivero</option>
      <option value="librarian">Bibliotecario</option>
      <option value="communications">Comunicaciones</option>
      <option value="museum">Administración de Museo</option>
      <option value="regionalDelegate">Delegado Regional</option>
      <option value="regimen">Régimen Interior</option>
      <option value="treasury">Gran Tesorero</option>
      <option value="hospitalaria">Gran Hospitalaria</option>
      <option value="secretariat">Gran Secretaría</option>
      <option value="grandMaster">Gran Maestra</option>
      <option value="systemAdmin">Administrador del Sistema</option>
      <option value="supportUser">Superusuario de soporte</option>
      <option value="grandLodge">Autoridad de Gran Logia</option>
    </select>
  </label>
}
