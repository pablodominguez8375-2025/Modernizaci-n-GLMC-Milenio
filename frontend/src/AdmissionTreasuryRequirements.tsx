import { useEffect, useState } from 'react'
import { type CeremonyQueueRequirement, type PmgmApiClient } from './api/pmgmApi'

/** Códigos de los requisitos de Gran Tesorería de una solicitud de ceremonia (misma política que usa Gran Secretaría para autorizar). */
export const treasuryRequirementCodes = ['gran_tesoreria', 'ceremony_right_payment'] as const

export function treasuryRequirementsOf(requirements: CeremonyQueueRequirement[]) {
  return treasuryRequirementCodes.map(code => requirements.find(item => item.code === code)).filter((item): item is CeremonyQueueRequirement => Boolean(item))
}

function statusLabel(status: string) { return status === 'approved' ? 'Cumplido' : status === 'observed' ? 'Observado' : 'Pendiente' }

/** Muestra en el expediente de admisión lo que Tesorería exige para pedir la ceremonia: Taller a plomo y derecho de ceremonia pagado. */
export default function AdmissionTreasuryRequirements({ api, requestId }: { api: PmgmApiClient; requestId: string }) {
  const [items, setItems] = useState<CeremonyQueueRequirement[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let active = true
    api.getCeremonyEligibility(requestId)
      .then(response => { if (active) { setItems(treasuryRequirementsOf(response.requirements)); setError(null) } })
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No fue posible consultar los requisitos de Tesorería.') })
    return () => { active = false }
  }, [api, requestId])
  return <section className="panel admission-treasury-requirements" aria-labelledby="admission-treasury-title">
    <h3 id="admission-treasury-title">Requisitos de Tesorería para la ceremonia</h3>
    <p>Para pedir la ceremonia el Taller debe estar a plomo con el Gran Tesorero y tener pagado el derecho de ceremonia correspondiente.</p>
    {error && <p role="alert">{error}</p>}
    {!error && items === null && <p>Consultando requisitos…</p>}
    {items && <ul className="ceremony-requirements">{items.map(item => <li key={item.code}>
      <div><strong>{item.name}</strong><span className={item.status === 'approved' ? 'requirement-ok' : item.status === 'observed' ? 'requirement-observed' : 'requirement-blocked'}>{statusLabel(item.status)}</span></div>
      <small>{item.reason}</small>
    </li>)}</ul>}
  </section>
}
