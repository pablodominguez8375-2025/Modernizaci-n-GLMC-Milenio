// Solo CI sintético, navegador Chrome completo sobre Xvfb. Sin dependencia npm adicional.
// Instala y lanza la aplicación vía CDP PWA (no simula display-mode).
import assert from 'node:assert/strict'
import { spawn, execFileSync } from 'node:child_process'
import { mkdtemp, mkdir, readFile, rm } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { setTimeout as delay } from 'node:timers/promises'

const origin = process.argv[2]
const password = process.env.PWA_TEST_PASSWORD
const username = process.env.PWA_TEST_USERNAME || 'qa.hermano1'
const ca = process.env.PWA_TEST_CA_CERT
assert(/^https:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/.test(origin), 'Solo servidor de ensayo local HTTPS')
assert(password && ca, 'Se exige cuenta sintética y CA de ensayo')
const dir = await mkdtemp(join(tmpdir(), 'glmch-pwa-browser-'))
let browser, ws, stage = 'iniciar Chrome'
const pending = new Map()
const seen = { api: 0, identity: 0, intercepted: false }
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
    pending.set(current, { resolve, reject, timer })
    ws.send(JSON.stringify({ id: current, method, params, ...(sessionId ? { sessionId } : {}) }))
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
      for (const r of await (await caches.open(name)).keys()) keys.push(new URL(r.url).pathname)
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
  browser = spawn(process.env.BROWSER || 'google-chrome', [
    '--user-data-dir=' + join(dir, 'profile'), '--remote-debugging-port=0',
    '--no-first-run', '--disable-default-apps', '--disable-background-networking',
    '--disable-dev-shm-usage', '--no-sandbox', 'about:blank',
  ], { env, stdio: 'ignore' })
  browser.on('error', () => {})
  const portFile = join(dir, 'profile', 'DevToolsActivePort')
  const [port, endpoint] = (await until(() => readFile(portFile, 'utf8'))).trim().split('\n')
  ws = new WebSocket('ws://127.0.0.1:' + port + endpoint)
  await new Promise((resolve, reject) => {
    ws.addEventListener('open', resolve, { once: true })
    ws.addEventListener('error', reject, { once: true })
  })
  ws.addEventListener('message', event => {
    const data = JSON.parse(event.data)
    if (data.id && pending.has(data.id)) {
      const p = pending.get(data.id)
      pending.delete(data.id)
      clearTimeout(p.timer)
      if (data.error) p.reject(new Error('CDP error'))
      else p.resolve(data.result)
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
    }
  })
  stage = 'instalabilidad en navegador'
  const targets = await send('Target.getTargets')
  const tab = await attach(targets.targetInfos.find(t => t.type === 'page').targetId)
  await send('Page.navigate', { url: origin + '/' }, tab)
  await until(() => evaluate(tab, 'window.isSecureContext && !!navigator.serviceWorker?.controller'))
  const assessment = await send('Page.getInstallabilityErrors', {}, tab)
  assert.deepEqual(assessment.installabilityErrors, [])
  console.log('PWA_INSTALABLE_OK')
  stage = 'instalación y lanzamiento standalone CDP'
  const manifestId = origin + '/'
  await send('PWA.install', { manifestId, installUrlOrBundleUrl: origin + '/' })
  const { targetId } = await send('PWA.launch', { manifestId })
  const app = await attach(targetId)
  await until(() => evaluate(app, "matchMedia('(display-mode: standalone)').matches && !!navigator.serviceWorker?.controller"))
  await checkCache(app)
  console.log('PWA_STANDALONE_OK')
  stage = 'ingreso con Keycloak en aplicación instalada'
  await until(() => evaluate(app, "!!document.querySelector('.access-button:not([disabled])')"))
  await evaluate(app, "document.querySelector('.access-button').click(); true")
  await until(() => evaluate(app, "location.pathname.startsWith('/identity/') && !!document.querySelector('input[name=username]') && !!document.querySelector('input[name=password]')"))
  await evaluate(app, `(() => {
    document.querySelector('input[name=username]').value = ${JSON.stringify(username)};
    document.querySelector('input[name=password]').value = ${JSON.stringify(password)};
    const submit = document.querySelector('#kc-login, button[type=submit], input[type=submit]');
    if (!submit) return false; submit.click(); return true;
  })()`)
  await until(() => evaluate(app, `location.origin === ${JSON.stringify(origin)} && location.pathname === '/' &&
    (!!document.querySelector('.user-menu-trigger') || [...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Cerrar sesión')) &&
    matchMedia('(display-mode: standalone)').matches`))
  await checkCache(app)
  assert(seen.identity > 0 && seen.api > 0 && !seen.intercepted)
  console.log('PWA_OIDC_INGRESO_OK')
  stage = 'cierre de sesión en aplicación instalada'
  await evaluate(app, "document.querySelector('.user-menu-trigger')?.click(); true")
  await until(() => evaluate(app, "[...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Cerrar sesión')"))
  await evaluate(app, "[...document.querySelectorAll('button')].find(b => b.textContent.trim() === 'Cerrar sesión').click(); true")
  await until(() => evaluate(app, `(() => {
    if (location.pathname.startsWith('/identity/')) {
      document.querySelector('#kc-logout, #kc-logout-confirm')?.click(); return false;
    }
    return location.pathname === '/' && !!document.querySelector('.access-button:not([disabled])') &&
      matchMedia('(display-mode: standalone)').matches;
  })()`))
  await checkCache(app)
  assert(!seen.intercepted)
  console.log('PWA_OIDC_SALIDA_OK; API e identidad nunca desde service worker')
  stage = 'página sin conexión'
  await send('Network.emulateNetworkConditions', { offline: true, latency: 0, downloadThroughput: 0, uploadThroughput: 0 }, app)
  await send('Page.navigate', { url: origin + '/' }, app)
  await until(() => evaluate(app, "document.querySelector('h1')?.textContent === 'Sin conexión'"))
  console.log('PWA_OFFLINE_OK')
} catch {
  // No registrar expresiones CDP, URLs de autorización, contraseñas ni tokens.
  console.error('PWA_BROWSER_FALLA: ' + stage)
  process.exitCode = 1
} finally {
  ws?.close()
  browser?.kill()
  for (const p of pending.values()) clearTimeout(p.timer)
  // Chrome puede tener procesos auxiliares cerrando archivos en el perfil.
  await delay(1000)
  await rm(dir, { recursive: true, force: true, maxRetries: 5, retryDelay: 300 }).catch(() => {})
}
