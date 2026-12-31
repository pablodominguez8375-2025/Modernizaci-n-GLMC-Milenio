// Solo CI sintético, navegador Chrome completo sobre Xvfb. Sin dependencia npm adicional.
// Instala y lanza la aplicación vía CDP PWA (no simula display-mode).
import assert from 'node:assert/strict'
import { spawn, execFileSync } from 'node:child_process'
import { mkdtemp, mkdir, rm } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { setTimeout as delay } from 'node:timers/promises'

const origin = process.argv[2]
const password = process.env.PWA_TEST_PASSWORD
const username = process.env.PWA_TEST_USERNAME || 'qa.hermano1'
const ca = process.env.PWA_TEST_CA_CERT
assert(/^https:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/.test(origin), 'Solo servidor de ensayo local HTTPS')
assert(password && ca, 'Se exige cuenta sintética y CA de ensayo')
assert(process.env.GITHUB_ACTIONS === 'true' && process.env.PWA_TEST_CI_GATEWAY === 'true' &&
  origin === 'https://127.0.0.1', 'El corte real de conectividad solo se prueba en runner CI sintético local')
function gateway(action) {
  execFileSync('sudo', ['docker', 'compose', '-p', 'centenario-real', '--env-file', '/etc/pmgm/real.env',
    '-f', 'infrastructure/real/docker-compose.real.yml', action, ...(action === 'stop' ? ['-t', '5'] : []), 'gateway'],
  { stdio: 'ignore', timeout: 40_000 })
}
const dir = await mkdtemp(join(tmpdir(), 'glmch-pwa-browser-'))
let browser, gatewayInterrupted = false, stage = 'iniciar Chrome'
const pending = new Map()
const seen = { api: 0, identity: 0, intercepted: false, loginAuthorize: false, loginCallback: false, logoutIdentity: false, logoutCallback: false, offlineServed: false }
let observedSession
let id = 0
const until = async (fn, timeout = 60_000) => {
  const end = Date.now() + timeout
  while (Date.now() < end) {
    try { const result = await fn(); if (result) return result } catch { /* durante redirects puede destruirse el contexto JS */ }
    await delay(300)
  }
  throw new Error('Tiempo de espera excedido')
}
function send(method, params = {}, sessionId) {
  const current = ++id
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => { pending.delete(current); reject(new Error('CDP timeout ' + method)) }, 40_000)
    pending.set(current, { resolve, reject, timer, method })
    browser.stdio[3].write(JSON.stringify({ id: current, method, params, ...(sessionId ? { sessionId } : {}) }) + '\0')
  })
}
async function attach(targetId) {
  const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true })
  await send('Page.enable', {}, sessionId)
  await send('Network.enable', {}, sessionId)
  return sessionId
}
async function evaluate(session, expression) {
  const result = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, session)
  if (result.exceptionDetails) throw new Error('Evaluación CDP falló')
  return result.result.value
}
async function checkCache(session) {
  const paths = await evaluate(session, `(async () => {
    const keys = []
    for (const name of await caches.keys()) {
      if (!name.startsWith('glmch-intranet-static-')) continue
      for (const r of await (await caches.open(name)).keys()) {
        const url = new URL(r.url)
        keys.push(url.origin === location.origin ? url.pathname + url.search : 'origen-ajeno')
      }
    }
    return keys
  })()`)
  assert(paths.includes('/pwa-offline.html'))
  assert(paths.every(p => p === '/pwa-offline.html' ||
    /^\/assets\/[A-Za-z0-9_.-]+-[A-Za-z0-9_-]{6,}\.(js|css|woff2?|ttf|otf)$/.test(p) ||
    /^\/brand\/(pwa-192\.png|pwa-512\.png|pwa-maskable-512\.png|apple-touch-icon\.png|favicon-32\.png|favicon-glmch\.svg)$/.test(p)))
}
try {
  // Certificado local de Caddy: CA aislada de Chrome, no desactivar validación TLS.
  const home = join(dir, 'home')
  const nss = join(home, '.pki/nssdb')
  await mkdir(nss, { recursive: true })
  execFileSync('certutil', ['-N', '--empty-password', '-d', 'sql:' + nss], { stdio: 'ignore' })
  execFileSync('certutil', ['-A', '-d', 'sql:' + nss, '-n', 'GLMCH CI local', '-t', 'C,,', '-i', ca], { stdio: 'ignore' })
  const env = { ...process.env, HOME: home }
  delete env.PWA_TEST_PASSWORD
  // Los comandos PWA privilegiados no se permiten por el puerto WebSocket
  // remoto. Usar el pipe local de DevTools, como recomienda Chromium.
  browser = spawn(process.env.BROWSER || 'google-chrome', [
    '--user-data-dir=' + join(dir, 'profile'), '--remote-debugging-pipe',
    '--no-first-run', '--disable-default-apps', '--disable-background-networking',
    '--disable-dev-shm-usage', '--no-sandbox', 'about:blank',
  ], { env, stdio: ['ignore', 'ignore', 'ignore', 'pipe', 'pipe'] })
  browser.on('error', () => {})
  browser.stdio[3].on('error', () => {})
  browser.stdio[4].on('error', () => {})
  const receive = data => {
    if (data.id && pending.has(data.id)) {
      const p = pending.get(data.id)
      pending.delete(data.id)
      clearTimeout(p.timer)
      // Método y código numérico son diagnósticos seguros; nunca registrar params.
      if (data.error) p.reject(new Error('CDP ' + p.method + ' ' + data.error.code))
      else p.resolve(data.result)
    }
    // Solo la sesión CDP elegida de la PWA instalada (no una pestaña normal).
    if (!observedSession || data.sessionId !== observedSession) return
    if (data.method === 'Network.requestWillBeSent') {
      const u = new URL(data.params.request.url)
      if (u.origin !== origin) return
      if (/^\/identity\/.*\/protocol\/openid-connect\/auth$/.test(u.pathname)) seen.loginAuthorize = true
      if (u.pathname === '/auth/callback') seen.loginCallback = true
      if (/^\/identity\/.*\/protocol\/openid-connect\/logout$/.test(u.pathname)) seen.logoutIdentity = true
      if (u.pathname === '/auth/logout') seen.logoutCallback = true
      const redirect = data.params.redirectResponse
      if (redirect?.fromServiceWorker) {
        const from = new URL(redirect.url)
        if (from.origin === origin && /^\/(api|identity|auth)(?:\/|$)/.test(from.pathname)) seen.intercepted = true
      }
    }
    if (data.method === 'Network.responseReceived') {
      const response = data.params.response
      const u = new URL(response.url)
      if (u.origin !== origin) return
      const api = /^\/api(?:\/|$)/.test(u.pathname)
      const identity = /^\/(?:identity|auth)(?:\/|$)/.test(u.pathname)
      if (api) seen.api++
      if (identity) seen.identity++
      if ((api || identity) && response.fromServiceWorker) seen.intercepted = true
      if (response.fromServiceWorker && data.params.type === 'Document' &&
          (u.pathname === '/' || u.pathname === '/pwa-offline.html')) seen.offlineServed = true
    }
  }
  let buffered = Buffer.alloc(0)
  browser.stdio[4].on('data', chunk => {
    buffered = Buffer.concat([buffered, chunk])
    let boundary
    while ((boundary = buffered.indexOf(0)) !== -1) {
      const raw = buffered.subarray(0, boundary)
      buffered = buffered.subarray(boundary + 1)
      if (raw.length) receive(JSON.parse(raw.toString('utf8')))
    }
  })
  const { product } = await send('Browser.getVersion')
  console.log('PWA_NAVEGADOR: ' + product)
  stage = 'instalabilidad en navegador'
  const targets = await send('Target.getTargets')
  const originalTarget = targets.targetInfos.find(t => t.type === 'page').targetId
  const tab = await attach(originalTarget)
  await send('Page.navigate', { url: origin + '/' }, tab)
  await until(() => evaluate(tab, 'window.isSecureContext && !!navigator.serviceWorker?.controller'))
  const assessment = await send('Page.getInstallabilityErrors', {}, tab)
  assert.deepEqual(assessment.installabilityErrors, [])
  console.log('PWA_INSTALABLE_OK')
  stage = 'instalar PWA vía CDP pipe'
  const manifestId = origin + '/'
  await send('PWA.install', { manifestId, installUrlOrBundleUrl: origin + '/' })
  // La instalación mediante CDP tiene por defecto modo navegador (preferencia de usuario).
  console.log('PWA_INSTALADA_OK')
  stage = 'seleccionar ventana standalone instalada'
  await send('PWA.changeAppUserSettings', { manifestId, displayMode: 'standalone' })
  stage = 'lanzar PWA instalada'
  const { targetId } = await send('PWA.launch', { manifestId })
  console.log('PWA_LANZAMIENTO_OK')
  // Chrome recientes pueden devolver el destino contenedor tab, no la página
  // debajo de ese tab (Page.enable no existe en el contenedor). Enumerar los
  // destinos page y comprobar el modo standalone REAL antes de elegir uno.
  stage = 'localizar página de la aplicación instalada'
  const sessions = new Map([[originalTarget, tab]])
  const standalone = "location.origin === " + JSON.stringify(origin) + " && matchMedia('(display-mode: standalone)').matches && !!navigator.serviceWorker?.controller"
  const findApp = async () => {
    const { targetInfos } = await send('Target.getTargets', { filter: [{ type: 'page', exclude: false }] })
    const candidates = targetInfos.filter(t => t.type === 'page' && (t.targetId === targetId || t.url.startsWith(origin + '/')))
    // No adjuntar a tab/worker. Si el target tiene URL de inicio en blanco,
    // se vuelve a intentar cuando termina la navegación.
    for (const candidate of candidates) {
      try {
        let session = sessions.get(candidate.targetId)
        if (!session) {
          session = await attach(candidate.targetId)
          sessions.set(candidate.targetId, session)
        }
        if (await evaluate(session, standalone)) return session
      } catch { /* el destino puede estar cambiando durante el lanzamiento */ }
    }
    return null
  }
  let app
  try { app = await until(findApp, 15_000) }
  catch {
    // Alternativa documentada del propio PWA CDP: mover la página actual a
    // la app YA instalada. Se exige igualmente la ventana standalone.
    stage = 'abrir página actual en la PWA instalada'
    await send('PWA.openCurrentPageInApp', { manifestId }, tab)
    app = await until(findApp, 60_000)
  }
  assert(await evaluate(app, standalone))
  observedSession = app
  await checkCache(app)
  console.log('PWA_STANDALONE_OK')
  stage = 'ingreso con Keycloak en aplicación instalada (botón Ingresar)'
  await until(() => evaluate(app, "!!document.querySelector('.access-button:not([disabled])')"))
  await evaluate(app, "document.querySelector('.access-button').click(); true")
  stage = 'ingreso con Keycloak en aplicación instalada (formulario de Keycloak)'
  await until(() => evaluate(app, "location.pathname.startsWith('/identity/') && !!document.querySelector('input[name=username]') && !!document.querySelector('input[name=password]')"))
  stage = 'ingreso con Keycloak en aplicación instalada (enviar formulario)'
  await evaluate(app, `(() => {
    document.querySelector('input[name=username]').value = ${JSON.stringify(username)};
    document.querySelector('input[name=password]').value = ${JSON.stringify(password)};
    const submit = document.querySelector('#kc-login, button[type=submit], input[type=submit]');
    if (!submit) return false; submit.click(); return true;
  })()`)
  stage = 'ingreso con Keycloak en aplicación instalada (volver a la intranet con sesión)'
  await until(() => evaluate(app, `location.origin === ${JSON.stringify(origin)} && location.pathname === '/' &&
    (!!document.querySelector('.user-menu-trigger') || [...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Cerrar sesión')) &&
    matchMedia('(display-mode: standalone)').matches`))
  stage = 'ingreso con Keycloak en aplicación instalada (caché sin datos)'
  await checkCache(app)
  stage = 'ingreso con Keycloak en aplicación instalada (tráfico de identidad y API)'
  // La primera llamada a /api puede salir unos instantes después de pintar el menú del usuario.
  try { await until(() => seen.api > 0, 15_000) } catch { /* se informa abajo */ }
  if (!(seen.loginAuthorize && seen.loginCallback && seen.identity > 0 && seen.api > 0 && !seen.intercepted)) {
    // Solo booleanos y contadores: nada de URLs, tokens ni contraseñas.
    console.error('PWA_INGRESO_DETALLE autorize=' + seen.loginAuthorize + ' callback=' + seen.loginCallback +
      ' identity=' + seen.identity + ' api=' + seen.api + ' interceptado=' + seen.intercepted)
    throw new Error('Tráfico de ingreso incompleto')
  }
  console.log('PWA_OIDC_INGRESO_OK')
  stage = 'cierre de sesión en aplicación instalada'
  await evaluate(app, "document.querySelector('.user-menu-trigger')?.click(); true")
  await until(() => evaluate(app, "[...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Cerrar sesión')"))
  await evaluate(app, "[...document.querySelectorAll('button')].find(b => b.textContent.trim() === 'Cerrar sesión').click(); true")
  await until(async () => {
    const ready = await evaluate(app, `(() => {
    if (location.pathname.startsWith('/identity/')) {
      document.querySelector('#kc-logout, #kc-logout-confirm')?.click(); return false;
    }
    return location.pathname === '/' && !!document.querySelector('.access-button:not([disabled])') &&
      document.querySelector('.access-message.info')?.textContent.trim() === 'Ingrese con su cuenta institucional.' &&
      matchMedia('(display-mode: standalone)').matches;
    })()`)
    // La sesión local se invalida antes del redirect. Exigir también el logout
    // del proveedor y el callback real para no aprobar una salida solo local.
    return ready && seen.logoutIdentity && seen.logoutCallback
  })
  await checkCache(app)
  assert(seen.logoutIdentity && seen.logoutCallback && !seen.intercepted)
  console.log('PWA_OIDC_SALIDA_OK; API e identidad nunca desde service worker')
  // No emular solo la red de una página: el SW tiene su propio contexto
  // de red. Cortar la puerta de entrada REAL del runner local desechable.
  // Se restablece en finally y también por trap en el workflow.
  stage = 'interrumpir gateway del runner CI sintético'
  gatewayInterrupted = true
  gateway('stop')
  console.log('PWA_CI_GATEWAY_STOPPED')
  stage = 'página sin conexión'
  seen.offlineServed = false
  await send('Page.reload', { ignoreCache: false }, app)
  await until(() => evaluate(app, "document.querySelector('h1')?.textContent === 'Sin conexión'"))
  assert(seen.offlineServed)
  console.log('PWA_OFFLINE_OK')
} catch (error) {
  // No registrar expresiones CDP, URLs de autorización, contraseñas ni tokens.
  const diagnostic = /^CDP [A-Za-z.]+ -?\d+$/.test(error?.message || '') ? ' (' + error.message + ')' : ''
  console.error('PWA_BROWSER_FALLA: ' + stage + diagnostic)
  process.exitCode = 1
} finally {
  if (gatewayInterrupted) {
    try {
      gateway('start')
      console.log('PWA_CI_GATEWAY_RESTORED')
    } catch {
      console.error('PWA_CI_GATEWAY_RESTART_FALLA')
      process.exitCode = 1
    }
  }
  browser?.stdio[3]?.end()
  browser?.kill()
  for (const p of pending.values()) clearTimeout(p.timer)
  // Chrome puede tener procesos auxiliares cerrando archivos en el perfil.
  await delay(1000)
  await rm(dir, { recursive: true, force: true, maxRetries: 5, retryDelay: 300 }).catch(() => {})
}
