import { gzipSync } from 'node:zlib'
import { fileURLToPath } from 'node:url'
import { build } from 'vite'
import { expect, it, vi } from 'vitest'

it('keeps internal views outside the initial static import graph and within the public-entry budget', async () => {
  const result = await (async () => {
    // Measure production React, not Vitest's development NODE_ENV.
    vi.stubEnv('NODE_ENV', 'production')
    try {
      return await build({
        root: fileURLToPath(new URL('../', import.meta.url)),
        configFile: fileURLToPath(new URL('../vite.config.ts', import.meta.url)),
        mode: 'production',
        logLevel: 'silent',
        build: { write: false, manifest: false },
      })
    } finally {
      vi.unstubAllEnvs()
    }
  })()
  const outputs = Array.isArray(result) ? result : [result]
  const styles = outputs.flatMap(output => 'output' in output ? output.output : [])
    .filter(output => output.type === 'asset' && output.fileName.endsWith('.css'))
  // Existing component rules stay in the initial global cascade, not a later
  // stylesheet that could override the institutional theme after sign-in.
  expect(styles).toHaveLength(1)
  const chunks = outputs.flatMap(output => 'output' in output ? output.output : [])
    .filter(output => output.type === 'chunk')
  const byFile = new Map(chunks.map(chunk => [chunk.fileName, chunk]))
  const initial = new Set<string>()
  const visit = (file: string) => {
    if (initial.has(file)) return
    initial.add(file)
    const chunk = byFile.get(file)
    expect(chunk).toBeDefined()
    for (const imported of chunk!.imports) visit(imported)
  }
  const entries = chunks.filter(chunk => chunk.isEntry)
  expect(entries).toHaveLength(1)
  entries.forEach(chunk => visit(chunk.fileName))

  const application = chunks.find(chunk => Object.keys(chunk.modules)
    .some(id => id.replaceAll('\\', '/').endsWith('/src/App.tsx')))
  expect(application).toBeDefined()
  expect(initial.has(application!.fileName)).toBe(false)
  expect(chunks.some(chunk => chunk.dynamicImports.includes(application!.fileName))).toBe(true)
  const compressedBytes = [...initial].reduce((total, file) => total + gzipSync(byFile.get(file)!.code).length, 0)
  // The public entry includes the compact visitor-attendance API contract.
  // Keep the budget bounded while allowing its small static route metadata.
  // 14-12-2026: +300 bytes por el perfil Gran Orador y la paridad demo = sistema
  // (demoProfiles.ts y supportViewProfiles.ts están en el grafo inicial).
  // 14-12-2026: +1,2 KB por el cliente del Inventario del Taller (demo y real) y el perfil Maestro de Ceremonias.
  // 14-12-2026: +0,3 KB por el registro/edición directa de cargos del Taller (cliente de membresía y demo).
  // 15-12-2026: +10 bytes de metadatos para la capacidad Cargos de la Orden; la vista se mantiene lazy.
  // 16-12-2026: +0,2 KB por buscar/editar/cerrar cargos de la Orden y su ficha de ayuda; la demo y la pantalla se cargan bajo demanda; +0,1 KB por rótulos de cargos de la Orden en la historia (CI mide ~20 bytes más que local).
  // 16-12-2026 (tarde): +0,3 KB por el cliente de la solicitud de Aumento de Salario/Exaltación y su ficha de ayuda; la demo y el panel se cargan bajo demanda.
  // 16-12-2026: +0,2 KB por las fichas de ayuda y contratos de revisión de ceremonias de ascenso; las vistas siguen fuera del grafo inicial.
  // 16-12-2026 (CI): se conserva el aumento de dev (183_100) y se amplía 250 bytes para el contrato de verificación de anexos.
  // 22-12-2026: +0,3 KB por el cliente de «Ver» y portada personalizada de la Biblioteca (contrato real); los medios de ejemplo de la demo van en un módulo bajo demanda.
  // 22-12-2026: +1 KB por la reserva automática de templo al registrar la Tenida (cliente y demo de disponibilidad/reservas).
  // 22-12-2026: +0,3 KB por la subida/descarga de la Plancha de Autorización firmada (PDF) de Gran Secretaría.
  // 23-12-2026: +0,3 KB por la comuna y el origen de la mini ficha de insinuados (contrato y datos de la demo = sistema).
  // 24-12-2026: +0,3 KB de margen; la CI mide ~70 bytes más que el entorno local.
  // 26-12-2026: +0,3 KB por el registro de la revisión del art. 2.2 (reintegro tras Retiro Forzoso) en la demo; el evaluador y el formulario se cargan bajo demanda.
  // 29-12-2026: +0,3 KB por el perfil «Administración de Museo» (demo, matriz y cargos de la Orden = sistema); las vistas del Museo irán bajo demanda.
  // 29-12-2026 (PR 2): +0,3 KB por el menú, la capacidad y los métodos del Museo en el cliente de API; la pantalla y la demo se cargan bajo demanda.
  // 29-12-2026 (noche): +0,6 KB por el cliente «¿Quién ha visto mi RUT?» (contrato y datos de la demo), las políticas de «Ver completo» y la capacidad de lectura de Cargos de la Orden (#1318, #1319, demo = sistema); CI midió 188_412 (12 bytes sobre el límite anterior); las pantallas siguen bajo demanda.
  // 30-12-2026: +0,5 KB por la audiencia por cargo de las categorías de la Biblioteca (contrato del cliente y reglas de la demostración); el catálogo de cargos y la regla de visibilidad se cargan bajo demanda.
  // 30-12-2026 (noche): +0,4 KB por la categoría de las instrucciones (contrato, datos de la demo y acceso a su ayuda); medido 189_603. El campo, las descripciones y las reglas se cargan bajo demanda.
  // 30-12-2026 (noche): +0,3 KB por la clasificación Dewey en el cliente documental (contrato, filtro por clase y datos de la demostración) y su ficha de ayuda; las pantallas se cargan bajo demanda.
  // 31-12-2026: +0,4 KB por el menú Comunicaciones (entrada, avisos que abren la novedad, sección del catálogo y acceso a su ayuda) junto con lo sumado ese día en dev; medido 190_643. La pantalla, el editor y el evento se cargan bajo demanda.
  expect(compressedBytes).toBeLessThan(190_900)
}, 30_000)
