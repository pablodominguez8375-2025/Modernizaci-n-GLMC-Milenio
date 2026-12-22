import {describe,it,expect} from 'vitest'
import {filterCandidates,candidateWorkshops,foldText} from './accountCandidateFilter'
import type {AccountCandidate} from './api/userAccounts'

const c=(name:string,workshop:string,i:number):AccountCandidate=>({memberId:`m${i}`,organizationId:`o${workshop}`,name,email:`x${i}@example.org`,workshop})
const items=[
 c('Oscar Rivas Mujica','Libertad Nº 23',1),c('PAULA JOSELINE RIVAS FUENTEALBA','Generación Nº 61',2),
 c('Irene Muñoz Soto','Manuel Blanco Encalada Nº 27',3),c('Lila Rojas Ceron','Libertad Nº 23',4),c('Osvaldo Rodriguez Cancino','Libertad Nº 23',5),
]
describe('selector buscable de Hermanos para crear cuentas',()=>{
 it('ignora tildes y mayúsculas',()=>{
  expect(foldText('  MUÑOZ   Soto ')).toBe('munoz soto')
  expect(filterCandidates(items,'munoz').map(x=>x.name)).toEqual(['Irene Muñoz Soto'])
  expect(filterCandidates(items,'MUÑOZ').map(x=>x.name)).toEqual(['Irene Muñoz Soto'])
 })
 it('cada palabra debe estar en el nombre, en cualquier orden',()=>{
  expect(filterCandidates(items,'rivas osc').map(x=>x.name)).toEqual(['Oscar Rivas Mujica'])
  expect(filterCandidates(items,'mujica oscar')).toHaveLength(1)
  expect(filterCandidates(items,'rivas').map(x=>x.name)).toEqual(['Oscar Rivas Mujica','PAULA JOSELINE RIVAS FUENTEALBA'])
 })
 it('filtra por Taller y combina con el nombre',()=>{
  expect(filterCandidates(items,'','Libertad Nº 23').map(x=>x.name)).toEqual(['Lila Rojas Ceron','Oscar Rivas Mujica','Osvaldo Rodriguez Cancino'])
  expect(filterCandidates(items,'osc','Libertad Nº 23').map(x=>x.name)).toEqual(['Oscar Rivas Mujica'])
  expect(filterCandidates(items,'osc','Generación Nº 61')).toEqual([])
 })
 it('sin texto ni Taller devuelve todos ordenados por nombre; no busca por correo',()=>{
  expect(filterCandidates(items,'')).toHaveLength(5)
  expect(filterCandidates(items,'x1@example.org')).toEqual([])
 })
 it('lista los Talleres sin repetir y en orden',()=>{
  expect(candidateWorkshops(items)).toEqual(['Generación Nº 61','Libertad Nº 23','Manuel Blanco Encalada Nº 27'])
 })
})
