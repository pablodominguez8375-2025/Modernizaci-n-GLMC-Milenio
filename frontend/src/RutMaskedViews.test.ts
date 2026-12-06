import { readFileSync } from 'node:fs'
import { expect, it } from 'vitest'
import { maskRut } from './MaskedRut'

const read = (file: string) => readFileSync(new URL(file, import.meta.url), 'utf8')

it('masks a RUT keeping the first four body digits and the verifier', () => {
  expect(maskRut('12345678-5')).toBe('1.234.****-5')
  expect(maskRut('7.654.321-K')).toBe('7.654.***-K')
})

it('third-party views never print the full RUT (#609)', () => {
  expect(read('InternalAffairsMemberControlPage.tsx')).toContain('item.rutMasked')
  expect(read('InternalAffairsMemberControlPage.tsx')).not.toMatch(/item\.rut\b(?!Masked)/)
  expect(read('MemberDirectoryPage.tsx')).toContain('profile.member.rutMasked')
})

it('«Ver completo» solo muestra el RUT tras la respuesta auditada del servidor (#609)', () => {
  const component = read('MaskedRut.tsx')
  expect(component).toContain('await onReveal(reason)')
  expect(component).not.toContain('MaskedRut({ rut')
  expect(read('MemberDirectoryPage.tsx')).toContain('membershipApi.revealMemberRut(profile.member.id, reason)')
})
