/**
 * «Reglas de ascenso» de Parámetros del sistema: mínimos y antigüedad de Aumento de Salario y Exaltación, y dispensa.
 * Mismo contrato que /api/ceremonias/reglas/avance/parametros (solo el Máster y la administración de Gran Logia).
 */
export type AdvancementRuleKind = 'thresholds' | 'seniority' | 'dispensation'
export type AdvancementRuleStatus = 'loaded' | 'unloaded' | 'scheduled' | 'invalid'
export type AdvancementRuleValues = Record<string, number | string>

export interface AdvancementRuleVersion {
  id: string; effectiveFrom: string; effectiveTo: string | null; sourceReference: string | null
  status: string; createdAtUtc: string; values: AdvancementRuleValues | null
}
export interface AdvancementRule {
  code: string; ceremonyType: string; kind: AdvancementRuleKind; label: string; articleReference: string
  status: AdvancementRuleStatus
  current: { id: string; effectiveFrom: string; effectiveTo: string | null; sourceReference: string | null; values: AdvancementRuleValues | null } | null
  history: AdvancementRuleVersion[]
}
export interface AdvancementRulesPanelData { asOf: string; rules: AdvancementRule[] }

export interface SaveThresholdsInput { effectiveFrom: string; minimumMeetingAttendance: number; minimumInstructionAttendance: number; minimumWorkPapers: number; sourceReference: string }
export interface SaveSeniorityInput { effectiveFrom: string; minimumCompleteMonths: number; sourceReference: string }
export interface SaveDispensationInput { effectiveFrom: string; sourceReference: string }

/** Topes de cordura: los mismos que aplica el servidor. */
export const MAX_COUNT = 1000
export const MAX_MONTHS = 600

const BASE = '/api/ceremonias/reglas/avance/parametros'
const todayChile = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date())
const dayBefore = (iso: string) => new Date(Date.parse(`${iso}T12:00:00Z`) - 86_400_000).toISOString().slice(0, 10)

/* Demostración: valores de referencia confirmados por el Sponsor el 25-12-2026 según la Constitución y el Reglamento General 2018. */
const SEED_DATE = '2026-12-25'
const SOURCES = {
  apprentice: 'Constitución y Reglamento General 2018, Art. 3.2 b, c, d',
  fellowcraft: 'Constitución y Reglamento General 2018, Art. 3.2 b, c, e',
  apprenticeSeniority: 'Constitución y Reglamento General 2018, Art. 3.2 d',
  fellowcraftSeniority: 'Constitución y Reglamento General 2018, Art. 3.2 e',
  dispensation: 'Reglamento General GLMCH, artículo 3.4',
}
const DISPENSATION_VALUES: AdvancementRuleValues = { decision: 'unanimous', meetingGrade: 'master', maximumReductionPercent: 50 }

const version = (id: string, effectiveFrom: string, sourceReference: string, values: AdvancementRuleValues): AdvancementRuleVersion =>
  ({ id, effectiveFrom, effectiveTo: null, sourceReference, status: 'active', createdAtUtc: `${effectiveFrom}T12:00:00Z`, values })
const rule = (code: string, ceremonyType: string, kind: AdvancementRuleKind, label: string, articleReference: string, history: AdvancementRuleVersion[]): AdvancementRule =>
  ({ code, ceremonyType, kind, label, articleReference, status: history.length ? 'loaded' : 'unloaded', current: null, history })

const demoRules = (): AdvancementRule[] => [
  rule('ceremony.advancement.apprentice.thresholds', 'wage_increase', 'thresholds', 'Aumento de Salario: mínimos exigidos', 'Art. 3.2 b, c, d',
    [version('demo-ar-1', SEED_DATE, SOURCES.apprentice, { minimumMeetingAttendance: 30, minimumInstructionAttendance: 10, minimumWorkPapers: 2 })]),
  rule('ceremony.advancement.apprentice.seniority_months', 'wage_increase', 'seniority', 'Aumento de Salario: antigüedad en el grado', 'Art. 3.2 d',
    [version('demo-ar-2', SEED_DATE, SOURCES.apprenticeSeniority, { minimumCompleteMonths: 24 })]),
  rule('ceremony.advancement.fellowcraft.thresholds', 'exaltation', 'thresholds', 'Exaltación: mínimos exigidos', 'Art. 3.2 b, c, e',
    [version('demo-ar-3', SEED_DATE, SOURCES.fellowcraft, { minimumMeetingAttendance: 10, minimumInstructionAttendance: 10, minimumWorkPapers: 2 })]),
  rule('ceremony.advancement.fellowcraft.seniority_months', 'exaltation', 'seniority', 'Exaltación: antigüedad en el grado', 'Art. 3.2 e',
    [version('demo-ar-4', SEED_DATE, SOURCES.fellowcraftSeniority, { minimumCompleteMonths: 24 })]),
  rule('ceremony.advancement.dispensation', 'dispensation', 'dispensation', 'Dispensa de requisitos', 'Art. 3.4',
    [version('demo-ar-5', '2026-01-01', SOURCES.dispensation, DISPENSATION_VALUES)]),
]

/** Estado de la demostración: vive mientras la página esté abierta; no toca ningún servidor. */
let demoState: AdvancementRule[] | null = null

function resolveStatus(r: AdvancementRule, today: string): AdvancementRule {
  const active = r.history.filter(v => v.status === 'active')
  const current = active.find(v => v.effectiveFrom <= today && (!v.effectiveTo || v.effectiveTo >= today)) ?? null
  const status: AdvancementRuleStatus = r.history.length === 0 ? 'unloaded'
    : !current ? (active.some(v => v.effectiveFrom > today) ? 'scheduled' : 'invalid')
    : (!current.values || !current.sourceReference ? 'invalid' : 'loaded')
  return { ...r, status, current: current ? { id: current.id, effectiveFrom: current.effectiveFrom, effectiveTo: current.effectiveTo, sourceReference: current.sourceReference, values: current.values } : null,
    history: [...r.history].sort((a, b) => b.effectiveFrom.localeCompare(a.effectiveFrom)) }
}

type Send = <T>(path: string, init?: RequestInit) => Promise<T>
export class AdvancementRulesClient {
  constructor(private readonly send: Send, private readonly useMocks: boolean) {}

  async panel(): Promise<AdvancementRulesPanelData> {
    if (this.useMocks) {
      demoState ??= demoRules()
      const today = todayChile()
      return { asOf: today, rules: demoState.map(r => resolveStatus(r, today)) }
    }
    return this.send<AdvancementRulesPanelData>(BASE)
  }

  async saveThresholds(ceremonyType: string, input: SaveThresholdsInput): Promise<void> {
    if (this.useMocks) {
      const counts = [input.minimumMeetingAttendance, input.minimumInstructionAttendance, input.minimumWorkPapers]
      if (!counts.every(n => Number.isInteger(n) && n >= 0 && n <= MAX_COUNT)) throw new Error('Los tres mínimos deben ser números enteros entre 0 y 1000.')
      return this.demoAdd(ceremonyType === 'wage_increase' ? 'ceremony.advancement.apprentice.thresholds' : 'ceremony.advancement.fellowcraft.thresholds', input.effectiveFrom, input.sourceReference,
        { minimumMeetingAttendance: input.minimumMeetingAttendance, minimumInstructionAttendance: input.minimumInstructionAttendance, minimumWorkPapers: input.minimumWorkPapers })
    }
    await this.send(`${BASE}/minimos`, { method: 'POST', body: JSON.stringify({ ceremonyType, ...input }) })
  }

  async saveSeniority(ceremonyType: string, input: SaveSeniorityInput): Promise<void> {
    if (this.useMocks) {
      if (!Number.isInteger(input.minimumCompleteMonths) || input.minimumCompleteMonths < 1 || input.minimumCompleteMonths > MAX_MONTHS)
        throw new Error('La antigüedad debe ser un número entero de meses entre 1 y 600.')
      return this.demoAdd(ceremonyType === 'wage_increase' ? 'ceremony.advancement.apprentice.seniority_months' : 'ceremony.advancement.fellowcraft.seniority_months', input.effectiveFrom, input.sourceReference,
        { minimumCompleteMonths: input.minimumCompleteMonths })
    }
    await this.send(`${BASE}/antiguedad`, { method: 'POST', body: JSON.stringify({ ceremonyType, ...input }) })
  }

  /** La dispensa conserva su contenido del Art. 3.4 (decisión unánime, Cámara de Maestros, máximo 50 %): solo se registra una nueva vigencia con su fuente. */
  async saveDispensation(input: SaveDispensationInput): Promise<void> {
    if (this.useMocks) return this.demoAdd('ceremony.advancement.dispensation', input.effectiveFrom, input.sourceReference, DISPENSATION_VALUES)
    await this.send(`${BASE}/dispensa`, { method: 'POST', body: JSON.stringify(input) })
  }

  private demoAdd(code: string, effectiveFrom: string, sourceReference: string, values: AdvancementRuleValues): void {
    demoState ??= demoRules()
    const target = demoState.find(r => r.code === code)
    const reference = sourceReference.trim()
    if (!target) throw new Error('La regla no pertenece al catálogo de ascenso.')
    if (!reference || reference.length > 500) throw new Error('Indique la fuente o referencia (máximo 500 caracteres).')
    if (effectiveFrom < todayChile()) throw new Error('Las reglas nuevas rigen hacia adelante, sin reescribir vigencias anteriores.')
    if (target.history.some(v => v.status === 'active' && v.effectiveFrom >= effectiveFrom)) throw new Error('Existe una regla desde esa fecha o posterior; las vigencias deben avanzar.')
    for (const v of target.history) if (v.status === 'active' && !v.effectiveTo) v.effectiveTo = dayBefore(effectiveFrom)
    target.history.push({ id: crypto.randomUUID(), effectiveFrom, effectiveTo: null, sourceReference: reference, status: 'active', createdAtUtc: new Date().toISOString(), values })
  }
}

/** Solo para pruebas: devuelve la demostración a su estado inicial. */
export function resetAdvancementRulesDemo() { demoState = null }
