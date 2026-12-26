import { useEffect, useMemo, useState } from 'react'
import type { CeremonyReviewQueueItem, PmgmApiClient } from './api/pmgmApi'
import type { CandidateIntakeApiClient, CandidateWorkflowResponse, CandidateWorkflowStage } from './api/candidateIntakeApi'
import './initiationCircuit.css'

export type CircuitState = 'done' | 'current' | 'pending' | 'observed' | 'blocked'
export interface CircuitStage { title: string; owner: string; evidence: string; state: CircuitState; detail: string }
export interface CircuitCandidate { id: string; name: string; workshop: string }

const STATE_LABEL: Record<CircuitState, string> = { done: 'Completada', current: 'En curso', pending: 'Pendiente', observed: 'Observada', blocked: 'Rechazada' }

function fromWorkflowStage(stage: CandidateWorkflowStage | null | undefined, doneText: string): { state: CircuitState; detail: string } {
  if (!stage) return { state: 'pending', detail: 'Aún no se registra esta etapa.' }
  const when = stage.asOfDate ? ` (${stage.asOfDate})` : ''
  if (stage.status === 'approved') return { state: 'done', detail: `${doneText}${when}.` }
  if (stage.status === 'observed') return { state: 'observed', detail: `Registrada con observaciones${when}.${stage.notes ? ` ${stage.notes}` : ''}` }
  if (stage.status === 'rejected') return { state: 'blocked', detail: `Rechazada${when}.${stage.notes ? ` ${stage.notes}` : ''}` }
  return { state: 'pending', detail: 'Registrada, pendiente de resolución.' }
}

function fromRequirement(item: CeremonyReviewQueueItem | null, code: string, doneText: string): { state: CircuitState; detail: string } {
  if (!item) return { state: 'pending', detail: 'Se habilita cuando el Taller envía la solicitud de Iniciación.' }
  const requirement = item.eligibility.requirements.find(x => x.code === code)
  if (!requirement) return { state: 'pending', detail: 'Sin información de esta etapa en la solicitud.' }
  if (requirement.status === 'approved') return { state: 'done', detail: doneText }
  if (requirement.status === 'observed') return { state: 'observed', detail: requirement.reason }
  return { state: 'pending', detail: requirement.reason }
}

/** Las 14 etapas del expediente de Iniciación, calculadas con los datos reales del insinuado (flujo reglamentario y solicitud de ceremonia). */
export function buildCircuitStages(workflow: CandidateWorkflowResponse | null, ceremony: CeremonyReviewQueueItem | null, now = new Date()): CircuitStage[] {
  const publication = workflow?.publication ?? null
  const elapsed = publication ? Math.max(0, Math.floor((now.getTime() - new Date(publication.publishedFromUtc).getTime()) / 86_400_000)) : 0
  const publicationResult: { state: CircuitState; detail: string } = !publication
    ? { state: 'pending', detail: 'Aún no se publica en la intranet.' }
    : elapsed >= publication.requiredDays
      ? { state: 'done', detail: `Publicada ${publication.requiredDays} días corridos.` }
      : { state: 'current', detail: `Publicada: ${elapsed} de ${publication.requiredDays} días corridos.` }
  const status = ceremony?.status ?? ''
  const authorized = ['authorized', 'completed'].includes(status)
  const dept = (code: string, text: string) => fromRequirement(ceremony, code, text)
  const regimen = dept('regimen_interior', 'Aprobación vigente de Régimen Interior.')
  const treasury = dept('gran_tesoreria', 'Aprobación vigente de Gran Tesorería.')
  const hospitalaria = dept('gran_hospitalaria', 'Aprobación vigente de Gran Hospitalaria.')
  const grandMaster = dept('gran_maestria', 'Visto bueno vigente de la Gran Maestría.')
  const allDepartments = [regimen, treasury, hospitalaria].every(x => x.state === 'done')
  const control: { state: CircuitState; detail: string } = authorized || (allDepartments && grandMaster.state === 'done')
    ? { state: 'done', detail: 'Control administrativo realizado.' }
    : allDepartments ? { state: 'pending', detail: 'Pendiente del control de Gran Secretaría.' } : { state: 'pending', detail: 'Se realiza cuando los departamentos aprueban.' }
  const raw: Array<[string, string, string, { state: CircuitState; detail: string }]> = [
    ['Ingreso del insinuado', 'Secretaría del Taller', 'Ficha 2026, fotografía, fecha de ingreso y secretario responsable', { state: 'done', detail: 'El insinuado está registrado en el sistema.' }],
    ['Presentación y deliberación inicial', 'Taller · 1.er grado', 'Acta de presentación, espera mínima de 7 días y acuerdo unánime', fromWorkflowStage(workflow?.initialDeliberation, 'Acuerdo unánime registrado')],
    ['Publicación institucional', 'Gran Secretaría', 'Publicación en intranet por 20 días corridos', publicationResult],
    ['Entrevistas y antecedentes', 'Maestros entrevistadores', 'Mínimo tres entrevistas con resumen y resultado, cuestionario confidencial y autobiografía', fromWorkflowStage(workflow?.interviewPackage, 'Paquete de entrevistas completo')],
    ['Revisión en 3.er grado', 'Maestros del Taller', 'Votación abierta y extracto de acta', fromWorkflowStage(workflow?.thirdDegreeReview, 'Revisión aprobada')],
    ['Balotaje definitivo', 'Taller · 1.er grado', 'Balotaje anónimo y extracto de acta', fromWorkflowStage(workflow?.finalBallot, 'Balotaje aprobado')],
    ['Solicitud de Iniciación', 'Venerable Maestro y Secretaría', 'Solicitud vinculada al mismo expediente', fromWorkflowStage(workflow?.initiationRequest, 'Solicitud enviada')],
    ['Aprobación de Régimen Interior', 'Régimen Interior', 'Procedimiento, documentos, tenidas, asistencia y balotaje válidos', regimen],
    ['Aprobación de Gran Tesorería', 'Gran Tesorero', 'Regularidad del Taller y derecho de Iniciación', treasury],
    ['Aprobación de Gran Hospitalaria', 'Gran Hospitalaria', 'Reposiciones, Fondo de Defunción y aportes aplicables', hospitalaria],
    ['Control administrativo', 'Gran Secretaría', 'Expediente íntegro, aprobaciones vigentes, fecha y lugar', control],
    ['Visto bueno institucional', 'Gran Maestría', 'Decisión final sobre el expediente completo', authorized ? { state: 'done', detail: 'Solicitud autorizada.' } : grandMaster],
    ['Plancha y programación', 'Gran Secretaría', 'Plancha de autorización, fecha y Taller', authorized ? { state: 'done', detail: 'Ceremonia autorizada.' } : { state: 'pending', detail: 'Se emite cuando la solicitud queda autorizada.' }],
    ['Ceremonia y activación', 'Taller', 'Acta de Iniciación; alta como miembro activo y Aprendiz', status === 'completed' ? { state: 'done', detail: 'Iniciación realizada y alta registrada.' } : { state: 'pending', detail: 'Se registra después de celebrar la ceremonia.' }],
  ]
  let currentAssigned = false
  return raw.map(([title, owner, evidence, result]) => {
    let state = result.state
    if (state === 'pending' && !currentAssigned) { state = 'current'; currentAssigned = true }
    else if (state === 'current' || state === 'observed' || state === 'blocked') currentAssigned = true
    return { title, owner, evidence, state, detail: result.detail }
  })
}

export function circuitProgress(stages: CircuitStage[]) { return { done: stages.filter(x => x.state === 'done').length, total: stages.length } }

function messageOf(reason: unknown) { return reason instanceof Error ? reason.message : 'No fue posible cargar el expediente.' }

/** Seguimiento del expediente de Iniciación de cada insinuado, leído del sistema (no es una simulación). */
export default function InitiationCircuitPage({ api, candidateApi }: { api: PmgmApiClient; candidateApi: CandidateIntakeApiClient }) {
  const [candidates, setCandidates] = useState<CircuitCandidate[] | null>(null)
  const [selectedId, setSelectedId] = useState('')
  const [workflow, setWorkflow] = useState<CandidateWorkflowResponse | null>(null)
  const [ceremony, setCeremony] = useState<CeremonyReviewQueueItem | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [selectedStage, setSelectedStage] = useState(0)

  useEffect(() => {
    let active = true
    ;(async () => {
      try {
        let items: CircuitCandidate[]
        try { items = (await candidateApi.getGrandSecretariatQueue()).items.map(x => ({ id: x.ceremonyRequestId, name: x.displayName, workshop: x.workshopName })) }
        catch { items = (await candidateApi.getWorkshopQueue()).items.map(x => ({ id: x.ceremonyRequestId, name: x.displayName, workshop: x.workshopName })) }
        if (active) { setCandidates(items); setSelectedId(current => current || items[0]?.id || '') }
      } catch (reason) { if (active) { setCandidates([]); setError(messageOf(reason)) } }
    })()
    return () => { active = false }
  }, [candidateApi])

  useEffect(() => {
    if (!selectedId) return
    let active = true
    setLoading(true); setError(null)
    ;(async () => {
      try {
        const [flow, queue] = await Promise.all([
          candidateApi.getWorkflow(selectedId),
          api.getCeremonyReviewQueue().then(response => response.items.find(x => x.id === selectedId) ?? null).catch(() => null),
        ])
        if (active) { setWorkflow(flow); setCeremony(queue); setSelectedStage(0) }
      } catch (reason) { if (active) { setWorkflow(null); setCeremony(null); setError(messageOf(reason)) } }
      finally { if (active) setLoading(false) }
    })()
    return () => { active = false }
  }, [api, candidateApi, selectedId])

  const stages = useMemo(() => buildCircuitStages(workflow, ceremony), [workflow, ceremony])
  const { done, total } = circuitProgress(stages)
  const progress = Math.round((done / total) * 100)
  const current = stages[selectedStage] ?? stages[0]
  const selected = candidates?.find(x => x.id === selectedId)

  return <div className="initiation-circuit">
    <header className="initiation-hero">
      <div><p className="eyebrow">{api.useMocks ? 'Seguimiento del expediente · demostración con datos ficticios' : 'Seguimiento del expediente'}</p><h1>Circuito de Iniciación</h1><p>Desde el ingreso por el Taller hasta la ceremonia efectiva y el alta como Aprendiz, con el estado real de cada insinuado.</p></div>
      <div className="initiation-case"><small>INSINUADO</small><strong>{selected?.name ?? '—'}</strong><span>{selected ? selected.workshop : 'Sin insinuados'}</span></div>
    </header>
    {candidates && candidates.length > 0 && <label className="field"><span>Insinuado</span>
      <select value={selectedId} onChange={event => setSelectedId(event.target.value)}>
        {candidates.map(item => <option key={item.id} value={item.id}>{item.name} · {item.workshop}</option>)}
      </select></label>}
    {error && <div className="error-banner" role="alert">{error}</div>}
    {candidates && candidates.length === 0 && !error && <p className="muted">No hay insinuados en trámite para seguir.</p>}
    {selected && <>
      <section className="initiation-progress" aria-label="Avance del expediente"><div><strong>{progress}% completado</strong><span>{done}/{total} etapas cerradas</span></div><div className="initiation-track"><span style={{ width: `${progress}%` }} /></div></section>
      {loading ? <p className="muted">Cargando el expediente…</p> : <div className="initiation-layout">
        <ol className="initiation-steps">
          {stages.map((stage, index) => <li key={stage.title}><button type="button" className={stage.state === 'done' ? 'done' : stage.state === 'pending' ? '' : 'current'} onClick={() => setSelectedStage(index)}><span>{stage.state === 'done' ? '✓' : index + 1}</span><div><strong>{stage.title}</strong><small>{stage.owner}</small></div></button></li>)}
        </ol>
        <section className="initiation-detail">
          <p className="eyebrow">Etapa {selectedStage + 1}</p><h2>{current.title}</h2>
          <dl><div><dt>Responsable / aprobante</dt><dd>{current.owner}</dd></div><div><dt>Evidencia exigida</dt><dd>{current.evidence}</dd></div><div><dt>Estado</dt><dd>{STATE_LABEL[current.state]}</dd></div><div><dt>Situación</dt><dd>{current.detail}</dd></div></dl>
          <p className="muted">Para registrar una etapa, abre el expediente del insinuado en «Insinuaciones e Iniciación»; este seguimiento solo muestra su avance.</p>
        </section>
      </div>}
    </>}
  </div>
}
