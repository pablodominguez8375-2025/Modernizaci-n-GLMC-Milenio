export interface CeremonyAnnexItem {
  code: string
  label: string
  required: boolean
  condition: string | null
  present: boolean
  file: { fileName: string; sizeBytes: number; uploadedAtUtc: string } | null
}


export const demoInitiationAnnexes: Array<Pick<CeremonyAnnexItem, 'code' | 'label' | 'required' | 'condition'>> = [
  { code: 'formulario_solicitud_ceremonias', label: 'Formulario de Solicitud de Ceremonias 2026', required: true, condition: null },
  { code: 'taller_ultimo_pago_cuota', label: 'Cuadro del Taller del último pago y comprobante de la cuota mensual', required: true, condition: null },
  { code: 'derecho_ceremonia_beneficiario', label: 'Comprobante del derecho de la ceremonia con nombre del beneficiario', required: true, condition: null },
  { code: 'fondo_defuncion_incorporacion', label: 'Incorporación al Fondo de Defunción (personas menores de 70 años)', required: false, condition: 'Sólo logias de Chile, iniciación o afiliación de personas menores de 70 años' },
  { code: 'fondo_defuncion_reposiciones', label: 'Reposiciones del Fondo de Defunción', required: true, condition: null },
  { code: 'cuota_hospitalidad', label: 'Cuota de Hospitalidad', required: true, condition: null },
  { code: 'antecedentes_cedula', label: 'Certificado de antecedentes y cédula de identidad', required: true, condition: null },
  { code: 'decreto_1719_extranjero', label: 'Decreto n.º 1719', required: false, condition: 'Sólo si la persona es extranjera' },
]

const demoIncorporationAnnex: (typeof demoInitiationAnnexes)[number] = { code: 'documentos_legalizados_obediencia', label: 'Documentos legalizados por la Obediencia de procedencia (fecha, logia y Obediencia de iniciación, aumento de salario y exaltación, y grado)', required: true, condition: null }

/** Anexos de la demo: incorporación suma los documentos legalizados de la Obediencia de procedencia (Protocolo 2026). */
function demoAnnexesFor(requestId: string) {
  return requestId.includes('incorporation') ? [demoInitiationAnnexes[0], demoIncorporationAnnex, ...demoInitiationAnnexes.slice(1)] : demoInitiationAnnexes
}

interface AnnexClientDeps {
  useMocks: boolean
  files: Map<string, File>
  request: <T>(path: string, init?: RequestInit) => Promise<T>
  fetchAuthorized: (path: string, init: RequestInit) => Promise<Response>
  toError: (response: Response) => Promise<Error>
}

export function createCeremonyAnnexClient(deps: AnnexClientDeps) {
  const base = (requestId: string) => `/api/gran-secretaria/ceremonias/${encodeURIComponent(requestId)}`
  return {
    /** Anexos del Protocolo 2026 de la solicitud de ceremonia y los archivos ya subidos. */
    async list(requestId: string): Promise<{ annexes: CeremonyAnnexItem[] }> {
      if (deps.useMocks) return demoGetAnnexes(deps.files, requestId)
      return deps.request<{ annexes: CeremonyAnnexItem[] }>(`${base(requestId)}/protocolo`)
    },
    /** PDF, Word, JPG o PNG hasta 15 MB. Reemplaza el archivo anterior del mismo anexo. */
    async upload(requestId: string, code: string, file: File): Promise<void> {
      if (deps.useMocks) return demoUploadAnnex(deps.files, requestId, code, file)
      if (file.size > 15 * 1024 * 1024) throw new Error('El archivo excede 15 MB.')
      const form = new FormData(); form.append('file', file)
      await deps.request<unknown>(`${base(requestId)}/anexos/${encodeURIComponent(code)}/archivo`, { method: 'POST', body: form })
    },
    async download(requestId: string, code: string): Promise<Blob> {
      if (deps.useMocks) return demoDownloadAnnex(deps.files, requestId, code)
      const response = await deps.fetchAuthorized(`${base(requestId)}/anexos/${encodeURIComponent(code)}/archivo`, { headers: { Accept: '*/*' } })
      if (!response.ok) throw await deps.toError(response)
      return response.blob()
    },
  }
}

export function demoGetAnnexes(files: Map<string, File>, requestId: string): { annexes: CeremonyAnnexItem[] } {
  return { annexes: demoAnnexesFor(requestId).map(item => {
    const file = files.get(`${requestId}:${item.code}`)
    return { ...item, present: Boolean(file), file: file ? { fileName: file.name, sizeBytes: file.size, uploadedAtUtc: new Date().toISOString() } : null }
  }) }
}

export function demoUploadAnnex(files: Map<string, File>, requestId: string, code: string, file: File): void {
  if (file.size > 15 * 1024 * 1024) throw new Error('El archivo excede 15 MB.')
  if (!/\.(pdf|docx|jpe?g|png)$/i.test(file.name)) throw new Error('Solo se aceptan archivos PDF, Word (.docx), JPG o PNG.')
  if (!demoAnnexesFor(requestId).some(item => item.code === code)) throw new Error('El anexo indicado no existe para esta solicitud.')
  files.set(`${requestId}:${code}`, file)
}

export function demoDownloadAnnex(files: Map<string, File>, requestId: string, code: string): Blob {
  const file = files.get(`${requestId}:${code}`)
  if (!file) throw new Error('El documento no está cargado.')
  return file
}
