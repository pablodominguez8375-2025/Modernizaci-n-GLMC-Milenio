import assert from 'node:assert/strict'
import { cp, mkdtemp, mkdir, readFile, rm, writeFile } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { test } from 'node:test'
import { runInNewContext } from 'node:vm'
import { buildPwa } from './build-pwa.mjs'

const root = new URL('../', import.meta.url)
const origin = 'https://intranet.example.invalid'
const appAsset = '/assets/index-AbC123xyz.js'

async function fixture(t) {
  const dist = await mkdtemp(join(tmpdir(), 'glmch-pwa-'))
  t.after(() => rm(dist, { recursive: true, force: true }))
  await cp(new URL('public/', root), dist, { recursive: true })
  await mkdir(join(dist, 'assets'))
  await writeFile(join(dist, 'index.html'), '<!doctype html><title>Intranet sintética</title><link rel="manifest" href="/manifest.webmanifest"><script defer src="/pwa-register.js"></script>')
  for (const name of ['index-AbC123xyz.js', 'app-aBc123xyz.css', 'font-Zx987654.woff2', 'private.pdf', 'unfingerprinted.js'])
    await writeFile(join(dist, 'assets', name), name)
  await buildPwa(dist, '/')
  return dist
}

function worker(source) {
  const handlers = {}, stores = new Map(), requests = []
  let fail = false, privateResponse = false, wrongType = false, redirected = false, storageUnavailable = false, privateVary = false
  const caches = {
    keys: async () => [...stores.keys()],
    delete: async key => stores.delete(key),
    open: async key => {
      if (storageUnavailable) throw new Error('CacheStorage unavailable')
      if (!stores.has(key)) stores.set(key, new Map())
      const store = stores.get(key)
      return { put: async (url, response) => store.set(url, response),
        match: async url => store.get(url) }
    },
  }
  const self = {
    location: { origin }, clients: { claim: async () => {} },
    skipWaiting: async () => {},
    addEventListener: (name, handler) => { handlers[name] = handler },
  }
  const fetch = async (input, options) => {
    const url = typeof input === 'string' ? input : input.url
    requests.push({ url, options })
    if (fail) throw new Error('Simulated offline')
    const type = wrongType ? 'application/json' : url.endsWith('.js') ? 'text/javascript' : 'text/html'
    const response = new Response(url.endsWith('pwa-offline.html') ? 'Sin conexión' : 'sintético', {
      headers: { 'content-type': type, 'cache-control': privateResponse ? 'private, no-store' : 'public', ...(privateVary ? { vary: 'Accept-Encoding, Cookie' } : {}) },
    })
    Object.defineProperties(response, { url: { value: url }, redirected: { value: redirected } })
    return response
  }
  runInNewContext(source, { self, caches, fetch, URL, Map, Response })
  const event = (name, props = {}) => {
    let result
    handlers[name]({ ...props, waitUntil: value => { result = value }, respondWith: value => { result = value } })
    return result
  }
  const request = (path, props = {}) => event('fetch', {
    request: { url: new URL(path, origin).href, method: 'GET', mode: 'cors', destination: 'script', headers: new Headers(), ...props },
  })
  return { event, request, stores, requests, setOffline: value => { fail = value },
    setPrivate: value => { privateResponse = value }, setWrongType: value => { wrongType = value },
    setRedirect: value => { redirected = value }, setStorage: value => { storageUnavailable = value }, setVary: value => { privateVary = value } }
}

test('manifiesto instalable: alcance, tamaños reales PNG, máscara y versión por build', async t => {
  const dist = await fixture(t)
  const path = join(dist, 'manifest.webmanifest')
  const manifest = JSON.parse(await readFile(path, 'utf8'))
  assert.equal(manifest.display, 'standalone')
  assert.equal(manifest.start_url, '/')
  assert.equal(manifest.scope, '/')
  assert.equal(manifest.id, '/')
  assert.equal(manifest.name, 'Gran Logia Mixta de Chile · Intranet')
  assert.equal(manifest.short_name, 'GLMCH')
  assert.equal(manifest.lang, 'es-CL')
  assert.equal(manifest.theme_color, '#06148E')
  assert.equal(manifest.background_color, '#FFFFFF')
  for (const size of [192, 512]) {
    const icon = manifest.icons.find(i => i.sizes === size + 'x' + size && i.purpose === 'any')
    assert(icon)
    const png = await readFile(join(dist, icon.src))
    assert.equal(png.readUInt32BE(16), size)
    assert.equal(png.readUInt32BE(20), size)
  }
  const mask = manifest.icons.find(i => i.purpose === 'maskable')
  const png = await readFile(join(dist, mask.src))
  assert.equal(png.readUInt32BE(16), 512)
  assert.equal(png.readUInt32BE(20), 512)
  const swPath = join(dist, 'service-worker.js')
  const source = await readFile(swPath, 'utf8')
  assert(source.includes(appAsset))
  assert(!source.includes('private.pdf'))
  assert(!source.includes('unfingerprinted.js'))
  assert(!source.includes('__PWA_VERSION__'))
  await buildPwa(dist, '/')
  assert.equal(await readFile(swPath, 'utf8'), source)
  await writeFile(join(dist, 'assets', 'index-AbC123xyz.js'), 'nueva versión')
  await buildPwa(dist, '/')
  assert.notEqual(await readFile(swPath, 'utf8'), source)
  await buildPwa(dist, '/Modernizacion-GLMC-Centenario/')
  const pages = JSON.parse(await readFile(path, 'utf8'))
  assert.equal(pages.scope, '/Modernizacion-GLMC-Centenario/')
  assert.equal(pages.start_url, pages.scope)
  assert.equal(pages.id, pages.scope)
  const html = await readFile(join(dist, 'index.html'), 'utf8')
  assert(html.includes('/Modernizacion-GLMC-Centenario/manifest.webmanifest'))
  assert(!html.includes('pwa-register.js'))
  await assert.rejects(readFile(swPath), { code: 'ENOENT' })
})

test('worker: caché exclusivamente estática, sin identidad ni datos ni HTML de sesión', async t => {
  const dist = await fixture(t)
  const w = worker(await readFile(join(dist, 'service-worker.js'), 'utf8'))
  w.stores.set('otro-sitio', new Map())
  w.stores.set('glmch-intranet-static-antiguo', new Map())
  await w.event('install')
  await w.event('activate')
  assert(w.stores.has('otro-sitio'))
  assert(!w.stores.has('glmch-intranet-static-antiguo'))
  const current = [...w.stores.entries()].find(([name]) => name.startsWith('glmch-intranet-static-'))[1]
  assert.deepEqual([...current.keys()], [origin + '/pwa-offline.html'])
  for (const path of ['/api', '/api/session/me', '/api/documents/x', '/identity', '/identity/realms/pmgm/protocol/openid-connect/token', '/auth/callback?code=sintetico', '/auth/logout', '/documents/secret.pdf', '/silo/image.png', '/assets/private.pdf', '/assets/unfingerprinted.js', '/assets/unknown-AbC123xyz.js', appAsset + '?secret=synthetic', 'https://other.invalid/assets/index-AbC123xyz.js']) {
    assert.equal(w.request(path), undefined, path)
  }
  assert.equal(w.request(appAsset, { method: 'POST' }), undefined)
  assert.equal(w.request(appAsset, { destination: '' }), undefined)
  assert.equal(w.request(appAsset, { headers: new Headers({ Authorization: 'Bearer synthetic' }) }), undefined)
  assert.equal(w.request(appAsset, { headers: new Headers({ Range: 'bytes=0-42' }) }), undefined)
  assert.equal(w.requests.length, 1, 'solo página sin conexión')
  // Respuestas con cabeceras privadas, redirects o MIME incorrecto no se escriben.
  for (const toggle of [w.setPrivate, w.setRedirect, w.setWrongType, w.setVary]) {
    toggle(true)
    await w.request(appAsset)
    assert.equal(current.size, 1)
    toggle(false)
  }
  w.setStorage(true)
  assert(await w.request(appAsset))
  assert.equal(current.size, 1)
  w.setStorage(false)
  await w.request(appAsset)
  assert(current.has(origin + appAsset))
  assert(w.requests.some(r => r.url.endsWith(appAsset) && r.options.credentials === 'omit'))
  w.setOffline(true)
  assert(await w.request(appAsset))
  const offline = await w.request('/', { mode: 'navigate', destination: 'document' })
  assert.equal(await offline.text(), 'Sin conexión')
  assert.equal(w.request('/identity/realms/pmgm', { mode: 'navigate', destination: 'document' }), undefined)
  assert.equal(w.request('/auth/callback', { mode: 'navigate', destination: 'document' }), undefined)
  assert.equal(w.request('/?code=sintetico', { mode: 'navigate', destination: 'document' }), undefined)
  assert.equal(current.size, 2)
})

test('configuración nginx: no hay fallback de SPA en manifiesto ni worker', async () => {
  for (const name of ['nginx.conf', 'nginx.showcase.conf']) {
    const conf = await readFile(new URL(name, root), 'utf8')
    for (const [path, mime] of [['manifest.webmanifest', 'application/manifest+json'], ['service-worker.js', 'application/javascript']]) {
      const start = conf.indexOf('location = /' + path + ' {')
      assert(start > 0)
      const block = conf.slice(start, conf.indexOf('\n    }', start))
      assert(block.includes('try_files $uri =404;'))
      assert(block.includes('default_type ' + mime + ';'))
      assert(block.includes('Cache-Control "no-cache" always;'))
      assert(block.includes('X-Content-Type-Options "nosniff" always;'))
    }
  }
})
