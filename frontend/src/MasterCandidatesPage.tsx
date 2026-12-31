import './museum.css'
import { useState } from 'react'
import CandidateProfilePage from './CandidateProfilePage'
import CandidateWorkshopIntakePage from './CandidateWorkshopIntakePage'
import type { CandidateIntakeApiClient } from './api/candidateIntakeApi'
import type { MembershipApiClient } from './api/membershipApi'

type Tab = 'ficha' | 'revision'

/**
 * Insinuados para el Máster (Sponsor, 31-12-2026): antes de la salida a producción edita las fichas de los postulantes y corrige el inicio de su
 * publicación para cumplir los plazos. No aprueba ni rechaza publicaciones: eso sigue siendo de Gran Secretaría.
 */
export default function MasterCandidatesPage({ api, membershipApi, onBack }: { api: CandidateIntakeApiClient; membershipApi: MembershipApiClient; onBack?: () => void }) {
  const [tab, setTab] = useState<Tab>('ficha')
  return <div>
    <div className="museum-tabs" role="tablist" aria-label="Insinuados del Máster">
      <button type="button" role="tab" aria-selected={tab === 'ficha'} className={tab === 'ficha' ? 'active' : ''} onClick={() => setTab('ficha')}>Fichas de insinuados</button>
      <button type="button" role="tab" aria-selected={tab === 'revision'} className={tab === 'revision' ? 'active' : ''} onClick={() => setTab('revision')}>Publicación y plazos</button>
    </div>
    {tab === 'ficha'
      ? <CandidateWorkshopIntakePage api={api} membershipApi={membershipApi} onBack={onBack} />
      : <CandidateProfilePage api={api} canReview={false} canMaster onBack={onBack} />}
  </div>
}
