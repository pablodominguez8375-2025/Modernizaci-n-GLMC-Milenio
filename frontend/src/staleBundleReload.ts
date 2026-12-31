/* Tras una actualización de la plataforma, una página que ya estaba abierta pide archivos que ya no existen:
   se recarga una sola vez (con su sesión) en vez de dejar la pantalla en blanco.
   Vite también emite este evento cuando falla lo que se ejecuta después de cargar el archivo (por ejemplo, un dato rechazado
   en `import('…').then(…)`): eso no es un archivo faltante y su mensaje debe llegar a la pantalla. */
const MISSING_FILE = /dynamically imported module|Importing a module script failed|Unable to preload CSS|is not a valid JavaScript MIME type/i
export const isMissingFile = (reason: unknown) => reason instanceof Error && MISSING_FILE.test(reason.message)

window.addEventListener('vite:preloadError', event => {
  if (!isMissingFile((event as Event & { payload?: unknown }).payload)) return
  try {
    if (window.sessionStorage.getItem('pmgm-preload-reload') === '1') return
    window.sessionStorage.setItem('pmgm-preload-reload', '1')
  } catch { return }
  event.preventDefault()
  window.location.reload()
})
