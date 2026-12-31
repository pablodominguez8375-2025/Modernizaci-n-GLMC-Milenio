// Este archivo público no forma parte del grafo inicial de Vite.
// Pages, bajo un subdirectorio, ofrece el manifiesto pero no instala el worker.
if ('serviceWorker' in navigator && window.isSecureContext
    && document.currentScript && new URL(document.currentScript.src).pathname === '/pwa-register.js') {
  let hadController = !!navigator.serviceWorker.controller
  let notice
  navigator.serviceWorker.addEventListener('controllerchange', () => {
    if (hadController && !notice) {
      notice = document.createElement('aside')
      notice.setAttribute('aria-label', 'Actualización de la intranet')
      Object.assign(notice.style, {
        position: 'fixed', bottom: '16px', left: '16px', right: '16px', zIndex: '10000',
        maxWidth: '32rem', margin: 'auto', padding: '16px', borderRadius: '8px',
        background: '#06148E', color: '#FFFFFF', fontSize: '1rem', lineHeight: '1.5',
        boxShadow: '0 2px 12px #0005',
      })
      const message = document.createElement('p')
      message.setAttribute('role', 'status')
      message.textContent = 'Hay una versión nueva, recargue.'
      message.style.margin = '0 0 8px'
      const button = document.createElement('button')
      button.type = 'button'
      button.textContent = 'Recargar'
      Object.assign(button.style, { minHeight: '44px', padding: '8px 16px', fontSize: '1rem' })
      button.addEventListener('click', () => window.location.reload())
      notice.append(message, button)
      document.body.append(notice)
    }
    hadController = true
  })
  navigator.serviceWorker.register('/service-worker.js', { scope: '/', updateViaCache: 'none' })
    .then(registration => {
      // El worker se actualiza automáticamente. No recargar por la fuerza:
      // la sesión OIDC vive en memoria y puede haber un formulario pendiente.
      let lastCheck = 0
      const check = () => {
        if (Date.now() - lastCheck < 60_000) return
        lastCheck = Date.now()
        void registration.update().catch(() => {})
      }
      window.addEventListener('focus', check)
      document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible') check()
      })
    })
    .catch(() => { /* En contexto HTTP QA no seguro la intranet sigue funcionando. */ })
}
