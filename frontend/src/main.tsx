import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import AuthRoot from './auth/AuthRoot'
import './styles.css'
import './calendar.css'
import './showcase.css'
import './member-portal.css'
import './candidate-profile.css'
import './ppt-fidelity.css'
import './archive-ppt-fidelity.css'
import './regularity-ppt-fidelity.css'
import './dashboard-ppt-fidelity.css'
import './secretariat-ppt-fidelity.css'
import './member-responsive-fix.css'
import './mobile-nav-compact.css'
import './institutional-theme.css'
import './role-navigation.css'
import './header-p2.css'
import './listing.css'
import './action-kit.css'
import './accessibility.css'
import './home-consistency.css'
import './common-views.css'
import './desktop-density.css'
import { applyTextSize, readTextSize } from './textSize'
import { installSupportViewAsFetch } from './api/supportViewAs'
import './support-view-as.css'
import './support-view-profile.css'
import './lodge-data-health.css'
import './initial-load.css'
import './help-center.css'
import './account-inventory.css'
import './candidate-print.css'

installSupportViewAsFetch()

const root = document.getElementById('root')

if (!root) {
  throw new Error('No se encontró el elemento raíz de la aplicación.')
}

applyTextSize(readTextSize())

createRoot(root).render(
  <StrictMode>
    <AuthRoot />
  </StrictMode>,
)

/* Tras una actualización de la plataforma, una página que ya estaba abierta pide archivos que ya no existen:
   se recarga una sola vez (con su sesión) en vez de dejar la pantalla en blanco. */
window.addEventListener('vite:preloadError', event => {
  try {
    if (window.sessionStorage.getItem('pmgm-preload-reload') === '1') return
    window.sessionStorage.setItem('pmgm-preload-reload', '1')
  } catch { return }
  event.preventDefault()
  window.location.reload()
})
