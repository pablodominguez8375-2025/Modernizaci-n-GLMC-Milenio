/* Generado por build-pwa.mjs. No incorporar rutas por prefijo de forma dinámica. */
const VERSION = __PWA_VERSION__
const STATIC_FILES = __PWA_STATIC_FILES__
const CACHE_PREFIX = 'glmch-intranet-static-'
const CACHE_NAME = CACHE_PREFIX + VERSION
const OFFLINE = '/pwa-offline.html'
const staticFiles = new Map(Object.entries(STATIC_FILES))
const origin = self.location.origin

// Se reconstruye la petición sin cookies, Authorization ni cabeceras de usuario.
// Se rechaza cualquier redirección, respuesta privada o de tipo distinto al esperado.
async function fetchStatic(url, mime) {
  const response = await fetch(url, { credentials: 'omit', cache: 'no-store', redirect: 'error' })
  const type = (response.headers.get('content-type') || '').split(';')[0].trim().toLowerCase()
  const control = response.headers.get('cache-control') || ''
  const vary = response.headers.get('vary') || ''
  if (response.status !== 200 || response.redirected || response.url !== url ||
      /\b(private|no-store)\b/i.test(control) || /(?:^|,)\s*(?:cookie|authorization|\*)\s*(?:,|$)/i.test(vary) ||
      !mime.includes(type)) throw new Error('Recurso estático no apto para caché')
  return response
}

self.addEventListener('install', event => {
  event.waitUntil((async () => {
    const url = origin + OFFLINE
    const response = await fetchStatic(url, ['text/html'])
    const cache = await caches.open(CACHE_NAME)
    await cache.put(url, response)
    await self.skipWaiting()
  })())
})

self.addEventListener('activate', event => {
  event.waitUntil((async () => {
    for (const name of await caches.keys()) {
      if (name.startsWith(CACHE_PREFIX) && name !== CACHE_NAME) await caches.delete(name)
    }
    await self.clients.claim()
  })())
})

self.addEventListener('fetch', event => {
  const { request } = event
  const url = new URL(request.url)
  // No responder ni buscar en CacheStorage para ningún GET con parámetros,
  // mutación, URL externa, credenciales explícitas ni recursos fuera de lista.
  if (request.method !== 'GET' || url.origin !== origin || url.search ||
      request.headers.has('authorization') || request.headers.has('range')) return

  // Únicamente la navegación a la entrada pública puede recibir el aviso
  // genérico offline. Nunca se almacena index.html, un callback ni una pantalla.
  if (request.mode === 'navigate' && (url.pathname === '/' || url.pathname === '/index.html')) {
    event.respondWith((async () => {
      try {
        return await fetch(request, { cache: 'no-store' })
      } catch {
        try {
          const cache = await caches.open(CACHE_NAME)
          return (await cache.match(origin + OFFLINE)) || Response.error()
        } catch { return Response.error() }
      }
    })())
    return
  }

  const file = staticFiles.get(url.pathname)
  if (!file || request.destination !== file.destination) return
  event.respondWith((async () => {
    let cache
    try {
      cache = await caches.open(CACHE_NAME)
      const hit = await cache.match(url.href)
      if (hit) return hit
    } catch {
      // Safari/privacidad/cuota: la falta de CacheStorage no impide usar la web.
      return fetch(request, { cache: 'no-store' })
    }
    // Asegurar que el recurso previsto es el único que puede entrar en caché.
    // Si no es apto, no cachearlo: conservar el comportamiento normal de la red.
    let response
    try { response = await fetchStatic(url.href, file.mime) }
    catch { return fetch(request, { cache: 'no-store' }) }
    try { await cache.put(url.href, response.clone()) } catch { /* cuota/espacio del dispositivo */ }
    return response
  })())
})
