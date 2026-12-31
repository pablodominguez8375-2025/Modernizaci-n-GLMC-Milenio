import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import MasterCandidatesPage from './MasterCandidatesPage'
import CandidateProfilePage from './CandidateProfilePage'
import type { CandidateIntakeApiClient } from './api/candidateIntakeApi'
import type { MembershipApiClient } from './api/membershipApi'

describe('Insinuados del Máster', () => {
  it('ofrece fichas y plazos, sin acciones de aprobación', () => {
    const api = { useMocks: true, getWorkshopQueue: () => new Promise(() => undefined), getGrandSecretariatQueue: () => new Promise(() => undefined) } as unknown as CandidateIntakeApiClient
    const html = renderToStaticMarkup(<MasterCandidatesPage api={api} membershipApi={{} as MembershipApiClient} />)
    expect(html).toContain('Fichas de insinuados')
    expect(html).toContain('Publicación y plazos')
    expect(html).not.toContain('Aprobar')
  })

  it('el Máster abre la bandeja de revisión sin ver la resolución de Gran Secretaría', () => {
    const api = { useMocks: false, getGrandSecretariatQueue: () => new Promise(() => undefined) } as unknown as CandidateIntakeApiClient
    const html = renderToStaticMarkup(<CandidateProfilePage api={api} canReview={false} canMaster />)
    expect(html).toContain('Bandeja de Gran Secretaría')
    expect(html).not.toContain('Resolución de Gran Secretaría')
  })

  it('sin Máster ni Gran Secretaría la bandeja sigue protegida', () => {
    const api = { useMocks: false } as unknown as CandidateIntakeApiClient
    const html = renderToStaticMarkup(<CandidateProfilePage api={api} canReview={false} />)
    expect(html).toContain('exclusiva de Gran Secretaría')
  })
})
