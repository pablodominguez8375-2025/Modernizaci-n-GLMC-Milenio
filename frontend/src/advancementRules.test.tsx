import { beforeEach, describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import AdvancementRulesPanel, { RuleCard } from './AdvancementRulesPanel'
import { AdvancementRulesClient, resetAdvancementRulesDemo, type AdvancementRule } from './api/advancementRules'
import { helpGuides } from './help/helpGuides'
import type { PmgmApiClient } from './api/pmgmApi'

const demo = () => new AdvancementRulesClient(async () => ({}) as never, true)
const tomorrow = () => new Date(Date.now() + 2 * 86_400_000).toISOString().slice(0, 10)
const rule = (panel: Awaited<ReturnType<AdvancementRulesClient['panel']>>, code: string) => panel.rules.find(r => r.code === code)!

describe('Reglas de ascenso (Sistema › Parámetros)', () => {
  beforeEach(() => resetAdvancementRulesDemo())

  it('la demostración trae los valores de referencia del Reglamento General 2018', async () => {
    const panel = await demo().panel()
    expect(panel.rules).toHaveLength(5)
    expect(rule(panel, 'ceremony.advancement.apprentice.thresholds').current?.values).toEqual({ minimumMeetingAttendance: 30, minimumInstructionAttendance: 10, minimumWorkPapers: 2 })
    expect(rule(panel, 'ceremony.advancement.fellowcraft.thresholds').current?.values).toEqual({ minimumMeetingAttendance: 10, minimumInstructionAttendance: 10, minimumWorkPapers: 2 })
    expect(rule(panel, 'ceremony.advancement.apprentice.seniority_months').current?.values).toEqual({ minimumCompleteMonths: 24 })
    expect(rule(panel, 'ceremony.advancement.fellowcraft.seniority_months').current?.values).toEqual({ minimumCompleteMonths: 24 })
    expect(rule(panel, 'ceremony.advancement.dispensation').current?.values).toMatchObject({ decision: 'unanimous', meetingGrade: 'master', maximumReductionPercent: 50 })
    expect(panel.rules.every(r => r.status === 'loaded')).toBe(true)
  })

  it('rechaza valores fuera de rango y fuentes vacías, sin guardar nada', async () => {
    const c = demo()
    const ok = { effectiveFrom: tomorrow(), minimumMeetingAttendance: 5, minimumInstructionAttendance: 5, minimumWorkPapers: 1, sourceReference: 'Acuerdo de ejemplo' }
    await expect(c.saveThresholds('exaltation', { ...ok, minimumMeetingAttendance: -1 })).rejects.toThrow()
    await expect(c.saveThresholds('exaltation', { ...ok, minimumWorkPapers: 1001 })).rejects.toThrow()
    await expect(c.saveThresholds('exaltation', { ...ok, minimumInstructionAttendance: 1.5 })).rejects.toThrow()
    await expect(c.saveThresholds('exaltation', { ...ok, sourceReference: '  ' })).rejects.toThrow()
    await expect(c.saveThresholds('exaltation', { ...ok, effectiveFrom: '2020-01-01' })).rejects.toThrow()
    await expect(c.saveSeniority('exaltation', { effectiveFrom: tomorrow(), minimumCompleteMonths: 0, sourceReference: 'x' })).rejects.toThrow()
    await expect(c.saveSeniority('exaltation', { effectiveFrom: tomorrow(), minimumCompleteMonths: 601, sourceReference: 'x' })).rejects.toThrow()
    expect(rule(await c.panel(), 'ceremony.advancement.fellowcraft.thresholds').history).toHaveLength(1)
  })

  it('editar crea una nueva versión: la anterior se cierra y queda en el historial', async () => {
    const c = demo()
    await c.saveThresholds('exaltation', { effectiveFrom: tomorrow(), minimumMeetingAttendance: 12, minimumInstructionAttendance: 10, minimumWorkPapers: 3, sourceReference: 'Acuerdo de ejemplo' })
    const r = rule(await c.panel(), 'ceremony.advancement.fellowcraft.thresholds')
    expect(r.history).toHaveLength(2)
    expect(r.history[0].values).toMatchObject({ minimumMeetingAttendance: 12 })
    expect(r.history[1].effectiveTo).not.toBeNull()
    expect(r.current?.values).toMatchObject({ minimumMeetingAttendance: 10 })
    await expect(c.saveThresholds('exaltation', { effectiveFrom: tomorrow(), minimumMeetingAttendance: 1, minimumInstructionAttendance: 1, minimumWorkPapers: 1, sourceReference: 'Acuerdo de ejemplo' })).rejects.toThrow(/vigencias deben avanzar/)
  })

  it('la dispensa conserva su contenido: solo se registra una nueva vigencia y fuente', async () => {
    const c = demo()
    await c.saveDispensation({ effectiveFrom: tomorrow(), sourceReference: 'Reglamento General, Art. 3.4' })
    const r = rule(await c.panel(), 'ceremony.advancement.dispensation')
    expect(r.history).toHaveLength(2)
    expect(r.history[0].values).toMatchObject({ decision: 'unanimous', meetingGrade: 'master', maximumReductionPercent: 50 })
    await expect(c.saveDispensation({ effectiveFrom: tomorrow(), sourceReference: '' })).rejects.toThrow()
  })

  it('una regla sin versiones se muestra claramente «Sin cargar»', () => {
    const unloaded: AdvancementRule[] = [
      { code: 'ceremony.advancement.apprentice.thresholds', ceremonyType: 'wage_increase', kind: 'thresholds', label: 'Aumento de Salario: mínimos exigidos', articleReference: 'Art. 3.2 b, c, d', status: 'unloaded', current: null, history: [] },
      { code: 'ceremony.advancement.apprentice.seniority_months', ceremonyType: 'wage_increase', kind: 'seniority', label: 'Aumento de Salario: antigüedad en el grado', articleReference: 'Art. 3.2 d', status: 'unloaded', current: null, history: [] },
    ]
    const html = renderToStaticMarkup(<RuleCard groupId="wage_increase" title="Aumento de Salario" subtitle="Art. 3.2" rules={unloaded} client={demo()} onSaved={async () => undefined} onError={() => undefined} />)
    expect(html).toContain('Sin cargar')
    expect(html).toContain('>Cargar<')
    expect(html).not.toContain('Vigente')
  })

  it('la pantalla usa el lenguaje de la Orden (usted) y no muestra códigos técnicos', async () => {
    const api = { useMocks: true, advancementRules: async () => demo() } as unknown as PmgmApiClient
    const html = renderToStaticMarkup(<AdvancementRulesPanel api={api} />)
    expect(html).toContain('Reglas de ascenso')
    expect(html).toContain('Querido hermano')
    expect(html).not.toMatch(/ceremony\.advancement|thresholds|seniority_months/)
    const guide = helpGuides.find(g => g.id === 'reglas-de-ascenso')!
    expect(guide.needs).toBe('advancementRules')
    expect(guide.novelty).toBe('2026-12-31')
    const text = [guide.summary, ...guide.steps, guide.tip ?? ''].join(' ')
    expect(text).not.toMatch(/\b(puedes|tienes|haz|selecciona|ingresa|usa|debes|elige|pulsa)\b/i)
    expect(text).toContain('usted')
  })
})
