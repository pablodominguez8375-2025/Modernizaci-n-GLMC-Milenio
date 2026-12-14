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
