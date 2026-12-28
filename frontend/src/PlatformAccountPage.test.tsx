import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import OwnEmailForm from './OwnEmailForm'
import { PmgmApiClient } from './api/pmgmApi'
import { helpGuides } from './help/helpGuides'

const demoApi = () => new PmgmApiClient({ baseUrl: '', useMocks: true })

describe('Mi cuenta de plataforma', () => {
  it('el formulario del Máster explica que el usuario de ingreso no cambia', () => {
    const html = renderToStaticMarkup(<OwnEmailForm api={demoApi()} currentEmail="admin@pmgm.invalid" keepsLoginName loginName="admin" />)
    expect(html).toContain('admin@pmgm.invalid')
    expect(html).toContain('no cambia')
    expect(html).toContain('«admin»')
  })
  it('el del Superusuario avisa que el correo es su usuario', () => {
    const html = renderToStaticMarkup(<OwnEmailForm api={demoApi()} />)
    expect(html).toContain('Tu correo es tu usuario para ingresar')
  })
  it('tiene su ficha en el Centro de ayuda apuntando a la vista propia', () => {
    const guide = helpGuides.find(g => g.id === 'cambiar-mi-correo-soporte')
    expect(guide?.target?.view).toBe('platformAccount')
    expect(guide?.novelty).toBe('2026-12-28')
  })
})
