import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { ActionDrawer, HelpNote } from './actionKit'
import type { PmgmApiClient } from './api/pmgmApi'
import { MAX_COUNT, MAX_MONTHS, type AdvancementRule, type AdvancementRuleVersion, type AdvancementRulesClient, type AdvancementRulesPanelData } from './api/advancementRules'
import './advancementRules.css'

const todayChile = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santiago' }).format(new Date())
const day = (iso?: string | null) => iso ? new Date(`${iso}T12:00:00`).toLocaleDateString('es-CL') : '—'
const messageOf = (e: unknown) => e instanceof Error ? e.message : 'No fue posible guardar la regla.'
const STATUS: Record<string, string> = { loaded: 'Vigente', unloaded: 'Sin cargar', scheduled: 'Programada', invalid: 'Revisar' }

/** Un grupo de la pantalla: cada ceremonia reúne sus mínimos y su antigüedad; la dispensa va aparte. */
const GROUPS: Array<{ id: string; title: string; subtitle: string; codes: string[] }> = [
  { id: 'wage_increase', title: 'Aumento de Salario', subtitle: 'De Aprendiz a Compañero · Art. 3.2 b, c, d', codes: ['thresholds:wage_increase', 'seniority:wage_increase'] },
  { id: 'exaltation', title: 'Exaltación', subtitle: 'De Compañero a Maestro · Art. 3.2 b, c, e', codes: ['thresholds:exaltation', 'seniority:exaltation'] },
  { id: 'dispensation', title: 'Dispensa de requisitos', subtitle: 'Art. 3.4', codes: ['dispensation:dispensation'] },
]
const keyOf = (r: AdvancementRule) => `${r.kind}:${r.ceremonyType}`
const num = (v: unknown) => typeof v === 'number' ? v : null

/**
 * «Reglas de ascenso» (Sistema › Parámetros): el Máster y la administración de Gran Logia ven y cargan lo que exige nuestra Orden
 * para el Aumento de Salario y la Exaltación. Son solo parámetros: sin pasos en el servidor ni cargas directas a la base de datos.
 */
export default function AdvancementRulesPanel({ api }: { api: PmgmApiClient }) {
  const [client, setClient] = useState<AdvancementRulesClient | null>(null)
  const [data, setData] = useState<AdvancementRulesPanelData | null>(null)
  const [error, setError] = useState('')
  const [message, setMessage] = useState('')

  const reload = useCallback(async (c: AdvancementRulesClient) => { setData(await c.panel()) }, [])
  useEffect(() => {
    let live = true
    void api.advancementRules().then(async c => { const d = await c.panel(); if (!live) return; setClient(c); setData(d) })
      .catch(e => { if (live) setError(e instanceof Error ? e.message : 'No fue posible cargar las reglas de ascenso.') })
    return () => { live = false }
  }, [api])

  const byKey = new Map((data?.rules ?? []).map(r => [keyOf(r), r]))
  return <section className="advancement-rules" aria-label="Ceremonias · Reglas de ascenso">
    <header className="advancement-rules-heading">
      <p className="eyebrow">Ceremonias</p>
      <h2>Reglas de ascenso</h2>
      <p>Lo que nuestra Orden exige para el Aumento de Salario y la Exaltación, según la Constitución y el Reglamento General 2018.</p>
    </header>
    <HelpNote>Querido hermano, aquí usted ve las reglas vigentes y, si es necesario, carga una nueva versión con la fecha desde la cual rige y su fuente. Las solicitudes de Aumento de Salario y de Exaltación usan siempre la regla vigente en la fecha de la solicitud. Las reglas nuevas rigen hacia adelante: no se reescribe el pasado y cada cambio queda auditado.</HelpNote>
    {message && <div className="regularity-success" role="status">{message}</div>}
    {error && <div className="error-banner" role="alert">{error}</div>}
    {!data && !error && <p>Cargando reglas de ascenso…</p>}
    {data && client && GROUPS.map(group => {
      const rules = group.codes.map(c => byKey.get(c)).filter((r): r is AdvancementRule => !!r)
      if (rules.length === 0) return null
      return <RuleCard key={group.id} groupId={group.id} title={group.title} subtitle={group.subtitle} rules={rules} client={client}
        onSaved={async text => { setError(''); setMessage(text); await reload(client) }} onError={setError} />
    })}
  </section>
}

function overall(rules: AdvancementRule[]): string {
  if (rules.every(r => r.status === 'loaded')) return 'loaded'
  if (rules.some(r => r.status === 'invalid')) return 'invalid'
  if (rules.some(r => r.status === 'unloaded')) return 'unloaded'
  return rules.some(r => r.status === 'scheduled') ? 'scheduled' : 'invalid'
}

export function RuleCard({ groupId, title, subtitle, rules, client, onSaved, onError }: {
  groupId: string; title: string; subtitle: string; rules: AdvancementRule[]; client: AdvancementRulesClient
  onSaved: (text: string) => Promise<void>; onError: (text: string) => void
}) {
  const thresholds = rules.find(r => r.kind === 'thresholds')
  const seniority = rules.find(r => r.kind === 'seniority')
  const dispensation = rules.find(r => r.kind === 'dispensation')
  const status = overall(rules)
  const [open, setOpen] = useState(false)
  const [meetings, setMeetings] = useState('')
  const [instruction, setInstruction] = useState('')
  const [papers, setPapers] = useState('')
  const [months, setMonths] = useState('')
  const [from, setFrom] = useState(todayChile())
  const [reference, setReference] = useState('')
  const [busy, setBusy] = useState(false)
  const [showHistory, setShowHistory] = useState(false)

  const prefill = () => {
    const t = thresholds?.current?.values, s = seniority?.current?.values
    setMeetings(String(num(t?.minimumMeetingAttendance) ?? '')); setInstruction(String(num(t?.minimumInstructionAttendance) ?? ''))
    setPapers(String(num(t?.minimumWorkPapers) ?? '')); setMonths(String(num(s?.minimumCompleteMonths) ?? ''))
    setFrom(todayChile()); setReference('')
  }
  useEffect(() => { if (open) prefill() }, [open]) // eslint-disable-line react-hooks/exhaustive-deps

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    onError(''); setBusy(true)
    let saved = 0
    try {
      if (dispensation) {
        await client.saveDispensation({ effectiveFrom: from, sourceReference: reference }); saved++
      } else {
        const asNumber = (v: string) => (v.trim() === '' ? NaN : Number(v))
        const [m, i, p, mo] = [asNumber(meetings), asNumber(instruction), asNumber(papers), asNumber(months)]
        if (![m, i, p].every(n => Number.isInteger(n) && n >= 0 && n <= MAX_COUNT)) throw new Error(`Las Tenidas, las Cámaras de Instrucción y los trabajos deben ser números enteros entre 0 y ${MAX_COUNT}.`)
        if (!Number.isInteger(mo) || mo < 1 || mo > MAX_MONTHS) throw new Error(`La antigüedad debe ser un número entero de meses entre 1 y ${MAX_MONTHS}.`)
        const t = thresholds?.current?.values, s = seniority?.current?.values
        const thresholdsChanged = thresholds?.status !== 'loaded' || m !== num(t?.minimumMeetingAttendance) || i !== num(t?.minimumInstructionAttendance) || p !== num(t?.minimumWorkPapers)
        const seniorityChanged = seniority?.status !== 'loaded' || mo !== num(s?.minimumCompleteMonths)
        if (!thresholdsChanged && !seniorityChanged) throw new Error('No hay cambios que guardar. Modifique algún valor para crear una nueva versión.')
        if (thresholdsChanged) { await client.saveThresholds(groupId, { effectiveFrom: from, minimumMeetingAttendance: m, minimumInstructionAttendance: i, minimumWorkPapers: p, sourceReference: reference }); saved++ }
        if (seniorityChanged) { await client.saveSeniority(groupId, { effectiveFrom: from, minimumCompleteMonths: mo, sourceReference: reference }); saved++ }
      }
      setOpen(false)
      await onSaved(`Regla guardada como nueva versión auditada: ${title}.`)
    } catch (e) {
      onError(`${messageOf(e)}${saved ? ' Una parte de los cambios ya quedó guardada; revise el estado actual.' : ''}`)
      if (saved) await onSaved('')
    } finally { setBusy(false) }
  }

  const history = rules.flatMap(r => r.history.map(v => ({ rule: r, v }))).sort((a, b) => b.v.effectiveFrom.localeCompare(a.v.effectiveFrom) || b.v.createdAtUtc.localeCompare(a.v.createdAtUtc))
  return <article className="panel advancement-rule-card" aria-label={title}>
    <header>
      <div><h3>{title}</h3><p>{subtitle}</p></div>
      <span className={`advancement-status advancement-status-${status}`}>{STATUS[status]}</span>
    </header>
    <dl className="advancement-values">
      {dispensation ? <DispensationValues rule={dispensation} /> : <>
        <Value label="Tenidas mínimas" rule={thresholds} field="minimumMeetingAttendance" />
        <Value label="Cámaras de Instrucción mínimas" rule={thresholds} field="minimumInstructionAttendance" />
        <Value label="Trabajos mínimos" rule={thresholds} field="minimumWorkPapers" />
        <Value label="Antigüedad mínima en el grado (meses)" rule={seniority} field="minimumCompleteMonths" />
      </>}
    </dl>
    <ul className="advancement-sources">
      {rules.map(r => <li key={r.code}><strong>{r.status === 'loaded' && r.current ? `Rige desde ${day(r.current.effectiveFrom)}` : STATUS[r.status]}</strong>{r.current?.sourceReference ? ` · ${r.current.sourceReference}` : ''}{r.status === 'unloaded' ? ` · ${r.label.replace(/^.*: /, '')} no tiene versiones cargadas.` : ''}</li>)}
    </ul>
    <div className="advancement-actions">
      <ActionDrawer label={status === 'unloaded' ? 'Cargar' : 'Modificar'} open={open} onOpenChange={setOpen} title={`${status === 'unloaded' ? 'Cargar' : 'Modificar'}: ${title}`}
        description={dispensation ? 'La dispensa mantiene su contenido del Art. 3.4: decisión unánime de la Cámara de Maestros y reducción máxima del 50 %. Aquí se registra una nueva vigencia y su fuente.' : 'Indique los valores exigidos por nuestra Orden. Se crea una nueva versión auditada; la anterior queda cerrada y se conserva en el historial.'}
        confirmMessage="Se creará una nueva versión auditada de esta regla. Las solicitudes ya evaluadas no cambian.">
        <form className="advancement-form" onSubmit={e => void submit(e)}>
          {!dispensation && <>
            <label><span>Tenidas mínimas</span><input type="number" inputMode="numeric" min={0} max={MAX_COUNT} value={meetings} onChange={e => setMeetings(e.target.value)} required /></label>
            <label><span>Cámaras de Instrucción mínimas</span><input type="number" inputMode="numeric" min={0} max={MAX_COUNT} value={instruction} onChange={e => setInstruction(e.target.value)} required /></label>
            <label><span>Trabajos mínimos</span><input type="number" inputMode="numeric" min={0} max={MAX_COUNT} value={papers} onChange={e => setPapers(e.target.value)} required /></label>
            <label><span>Antigüedad mínima en el grado (meses)</span><input type="number" inputMode="numeric" min={1} max={MAX_MONTHS} value={months} onChange={e => setMonths(e.target.value)} required /></label>
          </>}
          <label><span>Rige desde</span><input type="date" min={todayChile()} value={from} onChange={e => setFrom(e.target.value)} required /></label>
          <label><span>Fuente o referencia (resolución, decreto o artículo)</span><textarea rows={3} maxLength={500} value={reference} onChange={e => setReference(e.target.value)} required /></label>
          <button type="submit" disabled={busy || !reference.trim()}>{busy ? 'Guardando…' : 'Guardar nueva versión'}</button>
        </form>
      </ActionDrawer>
      <button type="button" className="secondary" aria-expanded={showHistory} onClick={() => setShowHistory(v => !v)}>{showHistory ? 'Ocultar historial' : 'Historial de versiones'}</button>
    </div>
    {showHistory && <HistoryTable items={history} />}
  </article>
}

function Value({ label, rule, field }: { label: string; rule?: AdvancementRule; field: string }) {
  const v = num(rule?.current?.values?.[field])
  return <div><dt>{label}</dt><dd>{v === null ? <span className="advancement-unloaded">Sin cargar</span> : <strong>{v}</strong>}</dd></div>
}

function DispensationValues({ rule }: { rule: AdvancementRule }) {
  const v = rule.current?.values
  if (!v) return <div><dt>Regla vigente</dt><dd><span className="advancement-unloaded">Sin cargar</span></dd></div>
  return <>
    <div><dt>Decisión</dt><dd><strong>Unánime</strong></dd></div>
    <div><dt>Reunión que decide</dt><dd><strong>Cámara de Maestros</strong></dd></div>
    <div><dt>Reducción máxima de cada requisito</dt><dd><strong>{String(v.maximumReductionPercent)} %</strong></dd></div>
  </>
}

function describe(rule: AdvancementRule, v: AdvancementRuleVersion): string {
  const x = v.values
  if (!x) return 'Valores ilegibles'
  if (rule.kind === 'thresholds') return `Tenidas ${x.minimumMeetingAttendance} · Cámaras ${x.minimumInstructionAttendance} · Trabajos ${x.minimumWorkPapers}`
  if (rule.kind === 'seniority') return `Antigüedad ${x.minimumCompleteMonths} meses`
  return `Unánime · Cámara de Maestros · máximo ${x.maximumReductionPercent} %`
}

function HistoryTable({ items }: { items: Array<{ rule: AdvancementRule; v: AdvancementRuleVersion }> }) {
  if (items.length === 0) return <p className="advancement-unloaded">Todavía no hay versiones cargadas.</p>
  return <div className="advancement-history" role="region" aria-label="Historial de versiones" tabIndex={0}>
    <table>
      <thead><tr><th scope="col">Regla</th><th scope="col">Valores</th><th scope="col">Desde</th><th scope="col">Hasta</th><th scope="col">Fuente</th></tr></thead>
      <tbody>{items.map(({ rule, v }) => <tr key={v.id}>
        <td>{rule.kind === 'thresholds' ? 'Mínimos' : rule.kind === 'seniority' ? 'Antigüedad' : 'Dispensa'}</td>
        <td>{describe(rule, v)}</td><td>{day(v.effectiveFrom)}</td><td>{v.effectiveTo ? day(v.effectiveTo) : 'Vigente'}</td><td>{v.sourceReference ?? '—'}</td>
      </tr>)}</tbody>
    </table>
  </div>
}
