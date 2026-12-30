import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import ModuleHeading from './ModuleHeading'

describe('ModuleHeading', () => {
  it('muestra título, párrafo original y contador, sin botón de edición para quien solo lee', () => {
    const html = renderToStaticMarkup(<ModuleHeading module="museo" eyebrow="Gran Logia Mixta de Chile" title="Museo de la Orden" fallbackText="Texto original del Museo." badge={<span className="count-badge">3 libros</span>} />)
    expect(html).toContain('<h1>Museo de la Orden</h1>')
    expect(html).toContain('Texto original del Museo.')
    expect(html).toContain('3 libros')
    expect(html).toContain('page-heading module-heading')
    expect(html).not.toContain('Editar encabezado')
    expect(html).not.toContain('module-heading-bg')
  })
})
