// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { BASE_INSTRUCTION_CATEGORIES, instructionCategories, renameInstructionCategory, resolveInstructionCategory } from './api/instructionCategories'
import { LodgeApiClient } from './api/lodgeApi'
import { PmgmApiClient } from './api/pmgmApi'
import LodgeInstructionPage from './LodgeInstructionPage'

let host: HTMLDivElement; let root: Root
beforeEach(() => { (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true; host = document.createElement('div'); document.body.appendChild(host); root = createRoot(host) })
afterEach(() => { act(() => root.unmount()); host.remove() })
const button = (text: string) => [...document.querySelectorAll('button')].filter(b => b.textContent?.trim() === text)
const set = (el: HTMLInputElement | HTMLSelectElement, value: string) => act(() => { Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el), 'value')!.set!.call(el, value); el.dispatchEvent(new Event(el.tagName === 'SELECT' ? 'change' : 'input', { bubbles: true })) })
const categorySelect = () => [...document.querySelectorAll('select')].find(s => s.textContent?.includes('Crear nueva categoría'))!

it('usa el mismo criterio que el servidor', () => {
  const list = instructionCategories([null, 'Oratoria', 'Astronomía', 'FILOSOFIA Y MORAL'])
  expect(list).toEqual([...Object.keys(BASE_INSTRUCTION_CATEGORIES), 'Astronomía', 'Oratoria'])
  expect([' filosofia y moral ', '  arte   real ', '  ', '123'].map(v => resolveInstructionCategory(v, list))).toEqual(['Filosofía y Moral', 'Arte real', null, null])
  expect(resolveInstructionCategory('Ano', ['Año'])).toBe('Ano')
})

it('corrige el nombre, une repetidas y protege las base', () => {
  const rows = [{ category: 'Oratroia' }, { category: 'Oratroia' }, { category: 'Astronomía' }, { category: 'Historia Masónica' }]
  expect(renameInstructionCategory(rows, 'Oratroia', ' oratoria ')).toEqual({ category: 'Oratoria', updated: 2 })
  expect(renameInstructionCategory(rows, 'Oratoria', 'astronomia').category).toBe('Astronomía')
  expect(() => renameInstructionCategory(rows, 'Historia Masónica', 'Historia')).toThrow('base')
  expect(() => renameInstructionCategory(rows, 'No existe', 'Otra')).toThrow('no existe')
  expect(() => renameInstructionCategory(rows, 'Astronomía', 'Astronomía')).toThrow('igual')
})

it.each(['apprentice', 'fellowcraft', 'master'] as const)('permite elegir o crear la categoría (%s)', async grade => {
  const lodgeApi = new LodgeApiClient({ useMocks: true, getAccessToken: async () => null })
  await act(async () => root.render(<LodgeInstructionPage api={new PmgmApiClient({ useMocks: true })} lodgeApi={lodgeApi} allowedGrades={[grade]} />))
  await act(async () => button('Registrar sesión')[0].click())
  await vi.waitFor(() => expect(categorySelect().textContent).toContain('Historia Masónica'))
  set(categorySelect(), 'Historia Masónica')
  expect(document.body.textContent).toContain('constructores medievales')
  set(categorySelect(), '__nueva__')
  const field = document.querySelector<HTMLInputElement>('input[placeholder="Ejemplo: Oratoria"]')!
  set(field, 'Oratoria')
  set(document.querySelector<HTMLInputElement>('input[placeholder="Tema de la instrucción"]')!, 'Tema de prueba')
  await act(async () => { document.querySelector('form.lodge-instruction-form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true })) })
  const confirm = [...document.querySelectorAll('button')].find(b => /^(Confirmar|Sí)/.test(b.textContent ?? '')); if (confirm) await act(async () => confirm.click())
  await vi.waitFor(async () => { await act(async () => { await Promise.resolve() }); expect(host.querySelector('.lodge-instruction-history')!.textContent).toContain('Oratoria') })

  await vi.waitFor(() => expect(button('Corregir una categoría')).toHaveLength(1))
  await act(async () => button('Corregir una categoría')[0].click())
  const wrong = [...document.querySelectorAll('select')].find(s => s.closest('label')?.textContent?.includes('Categoría que se corrige'))!
  expect(wrong.textContent).not.toContain('Historia Masónica')
  set(wrong, 'Oratoria')
  set([...document.querySelectorAll('input')].find(i => i.closest('label')?.textContent?.includes('Nombre correcto'))!, 'Oratoria y debate')
  await act(async () => { wrong.closest('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true })) })
  const again = [...document.querySelectorAll('button')].find(b => /^(Confirmar|Sí)/.test(b.textContent ?? '')); if (again) await act(async () => again.click())
  await vi.waitFor(async () => { await act(async () => { await Promise.resolve() }); expect(host.querySelector('.lodge-instruction-history')!.textContent).toContain('Oratoria y debate') })
})
