import { createHash } from 'node:crypto'
import { readFile, readdir, rm, writeFile } from 'node:fs/promises'
import { join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = fileURLToPath(new URL('../', import.meta.url))
const types = {
  '.js': { destination: 'script', mime: ['application/javascript', 'text/javascript'] },
  '.css': { destination: 'style', mime: ['text/css'] },
  '.woff2': { destination: 'font', mime: ['font/woff2', 'application/font-woff2', 'application/octet-stream'] },
  '.woff': { destination: 'font', mime: ['font/woff', 'application/font-woff', 'application/octet-stream'] },
  '.ttf': { destination: 'font', mime: ['font/ttf', 'application/x-font-ttf', 'application/octet-stream'] },
  '.otf': { destination: 'font', mime: ['font/otf', 'application/x-font-opentype', 'application/octet-stream'] },
}
const icons = ['pwa-192.png', 'pwa-512.png', 'pwa-maskable-512.png', 'apple-touch-icon.png', 'favicon-32.png']

export async function buildPwa(dist = join(root, 'dist'), base = process.env.VITE_BASE_PATH || '/') {
  // Pages exige id, start_url y scope propios del proyecto, nunca del dominio entero.
  if (!/^\/(?:[A-Za-z0-9_-]+\/)*$/.test(base)) throw new Error('VITE_BASE_PATH no válido para PWA')
  const manifest = JSON.parse(await readFile(join(root, 'public/manifest.webmanifest'), 'utf8'))
  Object.assign(manifest, { id: base, start_url: base, scope: base })
  await writeFile(join(dist, 'manifest.webmanifest'), JSON.stringify(manifest, null, 2) + '\n')
  const entry = join(dist, 'index.html')
  let html = await readFile(entry, 'utf8')
  // Enlaces públicos de Vite: se conserva la base que ya haya aplicado;
  // también se corrige el enlace si el bundler lo dejó relativo a la raíz.
  html = html.replace('href="/manifest.webmanifest"', 'href="' + base + 'manifest.webmanifest"')
  if (!html.includes('href="' + base + 'manifest.webmanifest"')) throw new Error('El HTML no enlaza el manifiesto PWA')
  if (base !== '/') {
    html = html.replace(/<script\b[^>]*\bsrc="[^"]*\/pwa-register\.js"[^>]*>\s*<\/script>/g, '')
    if (html.includes('pwa-register.js')) throw new Error('Pages no debe registrar service worker')
  } else if (!html.includes('src="/pwa-register.js"')) {
    throw new Error('El HTML de la intranet no enlaza el registro PWA')
  }
  await writeFile(entry, html)
  const worker = join(dist, 'service-worker.js')
  // La demo en Pages tiene manifiesto, pero deliberadamente no tiene worker ni caché.
  if (base !== '/') {
    await rm(worker, { force: true })
    return
  }
  const files = {}
  for (const name of (await readdir(join(dist, 'assets'))).sort()) {
    // Solo nombres emitidos por la compilación con fingerprint, no fuentes,
    // imágenes de datos personales, mapas de código, documentos ni descargas.
    const match = /^[A-Za-z0-9_.-]+-[A-Za-z0-9_-]{6,}(\.(?:js|css|woff2?|ttf|otf))$/.exec(name)
    if (match) files['/assets/' + name] = types[match[1]]
  }
  if (!Object.values(files).some(file => file.destination === 'script') ||
      !Object.values(files).some(file => file.destination === 'style')) throw new Error('No se encontraron JS/CSS con fingerprint en el build PWA')
  for (const name of icons) files['/brand/' + name] = { destination: 'image', mime: ['image/png'] }
  files['/brand/favicon-glmch.svg'] = { destination: 'image', mime: ['image/svg+xml'] }
  const template = await readFile(join(root, 'pwa/service-worker.template.js'), 'utf8')
  const hash = createHash('sha256').update(template).update(JSON.stringify(files))
  for (const path of [...Object.keys(files), '/pwa-offline.html', '/manifest.webmanifest', '/pwa-register.js', '/index.html']) {
    hash.update(path).update(await readFile(join(dist, path.slice(1))))
  }
  const version = hash.digest('hex')
  await writeFile(worker, template.replace('__PWA_VERSION__', JSON.stringify(version))
    .replace('__PWA_STATIC_FILES__', JSON.stringify(files)))
}
if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await buildPwa()
