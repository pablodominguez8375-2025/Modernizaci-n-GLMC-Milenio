// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, expect, it } from 'vitest'
import MemberDirectoryPage from './MemberDirectoryPage'
import { MembershipApiClient, type MemberProfile } from './api/membershipApi'
import { PmgmApiClient } from './api/pmgmApi'

;(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true
let root: Root | null = null
afterEach(() => { act(() => root?.unmount()); document.body.innerHTML = ''; root = null })

/** Hermano tal como lo deja la Carga inicial: sin eventos de grado ni de estado, con el cargo vigente del archivo. */
it('muestra la ficha de un Hermano cargado por la Carga inicial sin romper la pantalla', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const membershipApi = new MembershipApiClient({ useMocks: true })
  const org = (await api.getOrganizationOptions()).items[0]
  const id = '11111111-1111-1111-1111-111111111111'
  membershipApi.getMembers = async () => ({
    organization: { id: org.id, name: org.name, number: org.number, type: 'workshop' }, total: 1, returned: 1,
    items: [{ memberId: id, displayName: 'Hermano Cargado', institutionalNumber: 'GLMCH-2026-0001', membershipStatus: 'active', membershipType: 'regular', startDate: '2026-12-01', endDate: null, currentDegree: '3', institutionalStatus: null }],
  })
  const profile: MemberProfile = {
    member: { id, personId: id, institutionalNumber: 'GLMCH-2026-0001', firstNames: 'Hermano', lastNames: 'Cargado', createdAtUtc: '2026-12-01T00:00:00Z', rutMasked: '**.***.678-5', hasPhoto: false },
    contactVisible: false, contact: null, scope: 'authorized_organizations',
    current: {
      membership: { id: 'm1', organizationId: org.id, organization: org.name, organizationNumber: '23', organizationType: 'workshop', membershipType: 'regular', startDate: '2026-12-01', endDate: null, status: 'active', endReason: null } as never,
      degree: null, institutionalStatus: null,
      offices: [{ id: 'o1', officeType: 'worshipful_master', period: '2026', organizationId: org.id, organization: org.name, startDate: '2026-01-01', endDate: null, evidenceReference: 'initial_load' }],
    },
    memberships: [], degreeEvents: [], statusEvents: [], transfers: [],
    offices: [{ id: 'o1', officeType: 'worshipful_master', period: '2026', organizationId: org.id, organization: org.name, startDate: '2026-01-01', endDate: null, evidenceReference: 'initial_load' }],
    regularity: null,
  }
  membershipApi.getProfile = async () => profile
  const errors: unknown[] = []
  const host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host)
  const onError = (event: ErrorEvent) => { errors.push(event.error ?? event.message) }
  window.addEventListener('error', onError)
  await act(async () => { root!.render(<MemberDirectoryPage api={api} membershipApi={membershipApi} canProposeHistory />) })
  for (let i = 0; i < 8; i++) await act(async () => { await new Promise(resolve => setTimeout(resolve, 200)) })
  window.removeEventListener('error', onError)
  expect(errors).toEqual([])
  expect(host.textContent).toContain('Hermano Cargado')
  expect(host.textContent).toContain('Ficha institucional')
})

it('Gran Secretaría ve solo el correo del Hermano en su ficha, sin teléfono ni dirección', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const membershipApi = new MembershipApiClient({ useMocks: true })
  const org = (await api.getOrganizationOptions()).items[0]
  const id = '11111111-1111-1111-1111-111111111111'
  membershipApi.getMembers = async () => ({
    organization: { id: org.id, name: org.name, number: org.number, type: 'workshop' }, total: 1, returned: 1,
    items: [{ memberId: id, displayName: 'Hermano Cargado', institutionalNumber: 'GLMCH-2026-0001', membershipStatus: 'active', membershipType: 'regular', startDate: '2026-12-01', endDate: null, currentDegree: '3', institutionalStatus: null }],
  })
  const profile: MemberProfile = {
    member: { id, personId: id, institutionalNumber: 'GLMCH-2026-0001', firstNames: 'Hermano', lastNames: 'Cargado', createdAtUtc: '2026-12-01T00:00:00Z', rutMasked: '**.***.678-5', hasPhoto: false },
    contactVisible: true, contactEmailOnly: true, contact: { email: 'hermano.correo@example.org', phone: null, address: null }, scope: 'authorized_organizations',
    current: {
      membership: { id: 'm1', organizationId: org.id, organization: org.name, organizationNumber: '23', organizationType: 'workshop', membershipType: 'regular', startDate: '2026-12-01', endDate: null, status: 'active', endReason: null } as never,
      degree: null, institutionalStatus: null,
      offices: [{ id: 'o1', officeType: 'worshipful_master', period: '2026', organizationId: org.id, organization: org.name, startDate: '2026-01-01', endDate: null, evidenceReference: 'initial_load' }],
    },
    memberships: [], degreeEvents: [], statusEvents: [], transfers: [],
    offices: [{ id: 'o1', officeType: 'worshipful_master', period: '2026', organizationId: org.id, organization: org.name, startDate: '2026-01-01', endDate: null, evidenceReference: 'initial_load' }],
    regularity: null,
  }
  membershipApi.getProfile = async () => profile
  const errors: unknown[] = []
  const host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host)
  const onError = (event: ErrorEvent) => { errors.push(event.error ?? event.message) }
  window.addEventListener('error', onError)
  await act(async () => { root!.render(<MemberDirectoryPage api={api} membershipApi={membershipApi} canProposeHistory />) })
  for (let i = 0; i < 8; i++) await act(async () => { await new Promise(resolve => setTimeout(resolve, 200)) })
  window.removeEventListener('error', onError)
  expect(errors).toEqual([])
  expect(host.textContent).toContain('Hermano Cargado')
  expect(host.textContent).toContain('Correo')
  expect(host.textContent).toContain('hermano.correo@example.org')
  expect(host.textContent).not.toContain('Teléfono')
  expect(host.textContent).not.toContain('Dirección')
})

it('muestra la ficha aunque un cargo, grado o afiliación traiga fecha vacía o con hora', async () => {
  const api = new PmgmApiClient({ useMocks: true })
  const membershipApi = new MembershipApiClient({ useMocks: true })
  const org = (await api.getOrganizationOptions()).items[0]
  const id = '22222222-2222-2222-2222-222222222222'
  const office = { id: 'o1', officeType: 'worshipful_master', period: '2026', organizationId: org.id, organization: org.name, startDate: null as unknown as string, endDate: '2026-12-01T00:00:00Z', evidenceReference: 'initial_load' }
  membershipApi.getMembers = async () => ({
    organization: { id: org.id, name: org.name, number: org.number, type: 'workshop' }, total: 1, returned: 1,
    items: [{ memberId: id, displayName: 'Hermano Fecha', institutionalNumber: 'GLMCH-2026-0002', membershipStatus: 'active', membershipType: 'regular', startDate: '2026-12-01', endDate: null, currentDegree: '3', institutionalStatus: 'active', offices: [] } as never],
  })
  membershipApi.getProfile = async () => ({
    member: { id, personId: id, institutionalNumber: 'GLMCH-2026-0002', firstNames: 'Hermano', lastNames: 'Fecha', createdAtUtc: '2026-12-01T00:00:00Z', rutMasked: '**.***.678-5', hasPhoto: false },
    contactVisible: false, contact: null, scope: 'authorized_organizations',
    current: { membership: { id: 'm1', organizationId: org.id, organization: org.name, organizationNumber: '23', organizationType: 'workshop', membershipType: 'regular', startDate: null as unknown as string, endDate: null, status: 'active' } as never, degree: null, institutionalStatus: null, offices: [office] },
    memberships: [], degreeEvents: [{ id: 'd1', degree: 'master', effectiveDate: '2026-01-01T00:00:00Z' } as never], statusEvents: [], transfers: [], offices: [office], regularity: null,
  })
  const errors: unknown[] = []
  const host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host)
  const onError = (event: ErrorEvent) => { errors.push(event.error ?? event.message) }
  window.addEventListener('error', onError)
  await act(async () => { root!.render(<MemberDirectoryPage api={api} membershipApi={membershipApi} canProposeHistory />) })
  for (let i = 0; i < 8; i++) await act(async () => { await new Promise(resolve => setTimeout(resolve, 200)) })
  window.removeEventListener('error', onError)
  expect(errors).toEqual([])
  expect(host.textContent).toContain('Hermano Fecha')
  expect(host.textContent).toContain('Ficha institucional')
})
