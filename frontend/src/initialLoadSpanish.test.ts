import { describe, expect, it } from 'vitest'
import { initialLoadColumns, normalizeInitialLoadCsv, spanishTemplate, describeFindingEs } from './initialLoadSpanish'

describe('Carga inicial en español', () => {
  it('la plantilla en español lleva solo los títulos', () => {
    expect(spanishTemplate('Hermanos.csv')).toContain('Nombres;Apellidos')
  })
  it('traduce encabezados, valores y fechas al formato del servidor (separador ;)', () => {
    const labels = initialLoadColumns['CargosVigentes.csv'].map(c => c.label).join(';')
    const out = normalizeInitialLoadCsv('CargosVigentes.csv', `﻿${labels}\r\nH1;T1;Guarda Templo Externo (Retejador);15-03-2026;2026\r\n`)
    expect(out.text).toBe('personRef,workshopCode,officeCode,startDate,period\r\nH1,T1,guarda_templo_externo,2026-03-15,2026\r\n')
  })
  it('traduce grado y estado de Hermanos', () => {
    const labels = initialLoadColumns['Hermanos.csv'].map(c => c.label).join(',')
    const out = normalizeInitialLoadCsv('Hermanos.csv', `${labels}\r\nH1,Pasaporte,AB1234,Ana,Soto,a@b.cl,T1,Compañero,Retiro voluntario,Regular\r\n`)
    expect(out.text).toContain('H1,passport,AB1234,Ana,Soto,a@b.cl,T1,2,voluntary_withdrawal,regular')
  })
  it('deja intacto un archivo ya en formato del servidor', () => {
    const keys = initialLoadColumns['Talleres.csv'].map(c => c.key).join(',')
    const out = normalizeInitialLoadCsv('Talleres.csv', `${keys}\r\nT1,1,Uno,,Stgo,Chile\r\n`)
    expect(out.text).toBe(`${keys}\r\nT1,1,Uno,,Stgo,Chile\r\n`)
  })
  it('explica por qué falla un RUT o un pasaporte (formato o dígito), sin repetir datos', () => {
    for (const code of ['INVALID_RUT_FORMAT', 'INVALID_RUT_CHECK_DIGIT', 'INVALID_PASSPORT_FORMAT']) {
      const text = describeFindingEs(code)
      expect(text).toBeTruthy()
      expect(text).not.toMatch(/\d{9,}/)
    }
    expect(describeFindingEs('INVALID_RUT_CHECK_DIGIT')).toMatch(/dígito verificador/)
  })
  it('convierte el Oriente escrito en español (o «SCL») al código del servidor', () => {
    const csv = 'workshopCode,number,name,orienteCode,city,country\nT1,1,Taller,Santiago,Santiago,Chile\nT2,2,Taller,SCL,Santiago,Chile\nT3,3,Taller,Otra ciudad de Chile,Temuco,Chile\nT4,4,Taller,Perú,Lima,Perú\n'
    const rows = normalizeInitialLoadCsv('Talleres.csv', csv).text.trim().split(/\r?\n/).slice(1).map(r => r.split(',')[3])
    expect(rows).toEqual(['santiago', 'santiago', 'other_chile', 'peru'])
  })
})
