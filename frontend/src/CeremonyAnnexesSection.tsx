import { useCallback, useEffect, useState } from 'react'
import type { CandidateIntakeApiClient, CeremonyAnnexItem } from './api/candidateIntakeApi'

interface CeremonyAnnexesSectionProps {
  api: CandidateIntakeApiClient
  requestId: string
  disabled?: boolean
  /** Revisores de la Orden: ven y descargan, no suben ni reemplazan. */
  readOnly?: boolean
}

function formatSize(bytes: number) {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} kB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`
}

/** Documentos que exige el Protocolo 2026 para la solicitud de ceremonia de iniciación; la Secretaría del Taller los sube y la Orden los descarga. */
export default function CeremonyAnnexesSection({ api, requestId, disabled = false, readOnly = false }: CeremonyAnnexesSectionProps) {
  const [annexes, setAnnexes] = useState<CeremonyAnnexItem[] | null>(null)
  const [busyCode, setBusyCode] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)

  const reload = useCallback(async () => {
    try { setAnnexes((await (await api.ceremonyAnnexes()).list(requestId)).annexes) }
    catch (reason) { setError(reason instanceof Error ? reason.message : 'No fue posible cargar los documentos de la solicitud.') }
  }, [api, requestId])

  useEffect(() => { void reload() }, [reload])

  async function upload(item: CeremonyAnnexItem, file: File | undefined) {
    if (!file || busyCode) return
    setBusyCode(item.code); setError(null); setMessage(null)
    try {
      await (await api.ceremonyAnnexes()).upload(requestId, item.code, file)
      await reload()
      setMessage(`Documento cargado: ${item.label}.`)
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No fue posible cargar el documento.')
    } finally { setBusyCode(null) }
  }

  async function download(item: CeremonyAnnexItem) {
    setError(null)
    try {
      const blob = await (await api.ceremonyAnnexes()).download(requestId, item.code)
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url; link.download = item.file?.fileName ?? `${item.code}`; link.click()
      URL.revokeObjectURL(url)
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No fue posible descargar el documento.')
    }
  }

  if (!annexes) return error ? <p role="alert" className="candidate-workflow-error">{error}</p> : null
  const missing = annexes.filter(item => item.required && !item.present).length

  return <div className="candidate-workflow-action" aria-label="Documentos de la solicitud de ceremonia">
    <h3>Documentos de la solicitud de ceremonia (Protocolo 2026)</h3>
    <p>{missing === 0 ? 'Todos los documentos obligatorios están cargados.' : `Faltan ${missing} documento${missing === 1 ? '' : 's'} obligatorio${missing === 1 ? '' : 's'}.`} Formatos: PDF, Word, JPG o PNG, hasta 15 MB.</p>
    {error && <p role="alert" className="candidate-workflow-error">{error}</p>}
    {message && <p role="status">{message}</p>}
    <ul className="candidate-annex-list">
      {annexes.map(item => <li key={item.code}>
        <strong>{item.label}</strong> <span>{item.required ? 'Obligatorio' : item.condition ?? 'Si corresponde'}</span>
        {item.file
          ? <span> — {item.file.fileName} ({formatSize(item.file.sizeBytes)}) <button type="button" className="candidate-secondary-button" onClick={() => void download(item)}>Descargar</button></span>
          : <span> — Pendiente</span>}
        {!readOnly && <label className="candidate-annex-upload"><span>{item.file ? 'Reemplazar' : 'Subir'}</span>
          <input type="file" accept=".pdf,.docx,.jpg,.jpeg,.png" disabled={disabled || busyCode !== null} aria-label={`${item.file ? 'Reemplazar' : 'Subir'} ${item.label}`}
            onChange={event => { void upload(item, event.target.files?.[0]); event.target.value = '' }} />
        </label>}
      </li>)}
    </ul>
  </div>
}
