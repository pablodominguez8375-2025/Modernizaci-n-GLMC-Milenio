import { existsSync,readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { runInNewContext } from 'node:vm'
import { describe,it,expect } from 'vitest'

const scriptPath = fileURLToPath(new URL('../../../infrastructure/keycloak/themes/glmch/login/resources/js/login-rut.js', import.meta.url))
const scriptAvailable = existsSync(scriptPath)
const context:Record<string,unknown> = {}
if (scriptAvailable) runInNewContext(readFileSync(scriptPath, 'utf8'), context)
const normalize = context.normalizePmgmRutLoginIdentifier as (value:string)=>string

describe.skipIf(!scriptAvailable)('normalización de identificador RUT en Keycloak',()=>{
 it('acepta RUT con puntos e hífen',()=>expect(normalize('12.345.678-5')).toBe('12345678-5'))
 it('acepta RUT sin separadores y convierte k a mayúscula',()=>{
  expect(normalize('10.000.013-k')).toBe('10000013-K')
  expect(normalize('10000013k')).toBe('10000013-K')
 })
 it('mantiene correo e identificadores que no tienen forma de RUT',()=>{
  expect(normalize(' usuario@example.cl ')).toBe(' usuario@example.cl ')
  expect(normalize('123456789-0')).toBe('123456789-0')
 })
})
