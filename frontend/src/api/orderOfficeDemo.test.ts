import { describe, expect, it } from 'vitest'
import { OrderOfficeDemo } from './orderOfficeDemo'

const base = { memberId: 'demo-hermano-2', officeCode: 'comunicaciones', startDate: '2026-01-01', reason: 'Designación de la Gran Maestría', supportType: 'decreto', supportReference: 'Decreto 1/2026', supportDate: '2026-01-01', supportAuthority: 'Gran Maestría' }

describe('OrderOfficeDemo', () => {
  it('registra, lista, edita y cierra con las reglas de la API', () => {
    const d = new OrderOfficeDemo()
    const o = d.register(base)
    expect(d.catalog().offices).toHaveLength(1)
    expect(d.update(o.id, { ...base, officeCode: 'bibliotecario' }).officeType).toBe('bibliotecario')
    expect(d.close(o.id, { endDate: '2026-06-01' }).endDate).toBe('2026-06-01')
    expect(() => d.close(o.id, {})).toThrow('ya está cerrado')
  })
  it('exige respaldo, rechaza duplicados y autoasignación; delegado regional admite varios', () => {
    const d = new OrderOfficeDemo()
    expect(() => d.register({ ...base, supportReference: '' })).toThrow('respaldo es obligatorio')
    d.register(base)
    expect(() => d.register({ ...base, memberId: 'demo-hermano-3' })).toThrow('Ya existe un titular')
    expect(() => d.register({ ...base, officeCode: 'gran_archivero', memberId: 'demo-hermano-1' })).toThrow('a sí mismo')
    d.register({ ...base, officeCode: 'delegado_regional' }); d.register({ ...base, officeCode: 'delegado_regional', memberId: 'demo-hermano-3' })
    expect(d.catalog().offices).toHaveLength(3)
  })
  it('ofrece Comunicaciones, Bibliotecario, Docencia y Gran Archivero como cargos de la Orden', () => {
    const codes = new OrderOfficeDemo().catalog().officeOptions.map(o => o.code)
    for (const c of ['comunicaciones', 'bibliotecario', 'jefatura_departamento_docencia', 'gran_archivero']) expect(codes).toContain(c)
  })
})

describe('historia del Hermano', () => {
  it('lista los cargos de la Orden de un Hermano sin datos de respaldo', () => {
    const d = new OrderOfficeDemo()
    d.register(base)
    const rows = d.forMember('demo-hermano-2')
    expect(rows).toHaveLength(1)
    expect(rows[0]).toMatchObject({ officeType: 'comunicaciones', endDate: null })
    expect(rows[0]).not.toHaveProperty('supportReference')
    expect(d.forMember('demo-hermano-3')).toEqual([])
  })
})
