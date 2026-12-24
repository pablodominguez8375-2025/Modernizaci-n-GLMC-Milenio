import type { CeremonyAnnexItem } from './candidateIntakeApi'

export const demoInitiationAnnexes: Array<Pick<CeremonyAnnexItem, 'code' | 'label' | 'required' | 'condition'>> = [
  { code: 'formulario_solicitud_ceremonias', label: 'Formulario de Solicitud de Ceremonias 2026', required: true, condition: null },
  { code: 'taller_ultimo_pago_cuota', label: 'Cuadro del Taller del último pago y comprobante de la cuota mensual', required: true, condition: null },
  { code: 'derecho_ceremonia_beneficiario', label: 'Comprobante del derecho de la ceremonia con nombre del beneficiario', required: true, condition: null },
  { code: 'fondo_defuncion_incorporacion', label: 'Incorporación al Fondo de Defunción (personas menores de 70 años)', required: false, condition: 'Sólo logias de Chile, iniciación de personas menores de 70 años' },
  { code: 'fondo_defuncion_reposiciones', label: 'Reposiciones del Fondo de Defunción', required: true, condition: null },
  { code: 'cuota_hospitalidad', label: 'Cuota de Hospitalidad', required: true, condition: null },
  { code: 'antecedentes_cedula', label: 'Certificado de antecedentes y cédula de identidad', required: true, condition: null },
  { code: 'decreto_1719_extranjero', label: 'Decreto n.º 1719', required: false, condition: 'Sólo si la persona es extranjera' },
]

export function demoGetAnnexes(files: Map<string, File>, requestId: string): { annexes: CeremonyAnnexItem[] } {
  return { annexes: demoInitiationAnnexes.map(item => {
    const file = files.get(`${requestId}:${item.code}`)
    return { ...item, present: Boolean(file), file: file ? { fileName: file.name, sizeBytes: file.size, uploadedAtUtc: new Date().toISOString() } : null }
  }) }
}

export function demoUploadAnnex(files: Map<string, File>, requestId: string, code: string, file: File): void {
  if (file.size > 15 * 1024 * 1024) throw new Error('El archivo excede 15 MB.')
  if (!/\.(pdf|docx|jpe?g|png)$/i.test(file.name)) throw new Error('Solo se aceptan archivos PDF, Word (.docx), JPG o PNG.')
  if (!demoInitiationAnnexes.some(item => item.code === code)) throw new Error('El anexo indicado no existe para esta solicitud.')
  files.set(`${requestId}:${code}`, file)
}

export function demoDownloadAnnex(files: Map<string, File>, requestId: string, code: string): Blob {
  const file = files.get(`${requestId}:${code}`)
  if (!file) throw new Error('El documento no está cargado.')
  return file
}
