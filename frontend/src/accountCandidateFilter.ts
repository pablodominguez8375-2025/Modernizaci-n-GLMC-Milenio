import type {AccountCandidate} from './api/userAccounts'

/** Minúsculas sin tildes ni espacios sobrantes: «Muñoz», «MUNOZ» y «munoz» coinciden. */
export const foldText=(s:string)=>s.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/\s+/g,' ').trim()

export const ALL_WORKSHOPS=''

/** Talleres distintos de la lista, en orden alfabético (es-CL). */
export function candidateWorkshops(items:readonly AccountCandidate[]):string[]{
 return [...new Set(items.map(c=>c.workshop))].sort((a,b)=>a.localeCompare(b,'es-CL'))
}

/**
 * Filtra por Taller y por nombre. Cada palabra escrita debe aparecer en el nombre
 * (en cualquier orden), así «rivas osc» encuentra a «Oscar Rivas Mujica».
 * No busca por correo ni por RUT: solo por nombre y Taller.
 */
export function filterCandidates(items:readonly AccountCandidate[],text:string,workshop:string=ALL_WORKSHOPS):AccountCandidate[]{
 const words=foldText(text).split(' ').filter(Boolean)
 return items
  .filter(c=>workshop===ALL_WORKSHOPS||c.workshop===workshop)
  .filter(c=>{const n=foldText(c.name);return words.every(w=>n.includes(w))})
  .sort((a,b)=>a.name.localeCompare(b.name,'es-CL')||a.workshop.localeCompare(b.workshop,'es-CL'))
}
