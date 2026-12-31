/** Fotografías y documentos (PDF) del Museo. Se carga bajo demanda; la demo guarda los archivos en memoria. */
export interface MuseumFile { id: string; entryId: string; kind: 'image' | 'document' | string; title: string; story: string | null; credit: string | null; contentType: string; sizeBytes: number; sortOrder: number }
export interface MuseumFileInput { title: string; story?: string; credit?: string }
type Fetcher = (path: string, init?: RequestInit, accept?: string) => Promise<Response>

export const museumImageMaxBytes = 5 * 1024 * 1024
export const museumDocumentMaxBytes = 25 * 1024 * 1024
const MAX_FILES = 40

export function validateMuseumUpload(file: Pick<File, 'type' | 'size'>, input: MuseumFileInput): string | null {
  const title = input.title.trim()
  if (title.length < 3 || title.length > 200) return 'Escriba un título de 3 a 200 caracteres.'
  if ((input.story?.length ?? 0) > 4000) return 'La historia admite hasta 4.000 caracteres.'
  if ((input.credit?.length ?? 0) > 300) return 'El crédito admite hasta 300 caracteres.'
  if (file.type === 'image/png' || file.type === 'image/jpeg') return file.size > museumImageMaxBytes ? 'La imagen excede 5 MB.' : null
  if (file.type === 'application/pdf') return file.size > museumDocumentMaxBytes ? 'El documento excede 25 MB.' : null
  return 'Suba una imagen PNG o JPG, o un documento PDF.'
}

const demoImage = (label: string) => new Blob([`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 320 220"><rect width="320" height="220" fill="#f5f8ff"/><rect x="10" y="10" width="300" height="200" fill="none" stroke="#f3c609" stroke-width="4"/><text x="160" y="118" text-anchor="middle" font-family="Cambria,serif" font-size="20" fill="#06148e">${label}</text></svg>`], { type: 'image/svg+xml' })

const demoFiles = new Map<string, Array<MuseumFile & { blob: Blob }>>([
  ['museo-demo-g1', [
    { id: 'museo-demo-f1', entryId: 'museo-demo-g1', kind: 'image', title: 'Fotografía de ejemplo uno', story: 'Historia de ejemplo de la fotografía (texto sintético).', credit: 'Archivo de demostración', contentType: 'image/png', sizeBytes: 1200, sortOrder: 0, blob: demoImage('Fotografía de ejemplo') },
    { id: 'museo-demo-f2', entryId: 'museo-demo-g1', kind: 'image', title: 'Fotografía de ejemplo dos', story: null, credit: null, contentType: 'image/png', sizeBytes: 1200, sortOrder: 1, blob: demoImage('Otra fotografía') },
  ]],
])
let demoNext = 1

export class MuseumFilesClient {
  constructor(private readonly fetcher: Fetcher, private readonly useMocks: boolean, private readonly base = '/api/museo') {}

  async list(entryId: string): Promise<MuseumFile[]> {
    if (this.useMocks) return (demoFiles.get(entryId) ?? []).map(({ blob: _blob, ...rest }) => rest)
    return ((await (await this.fetcher(`${this.base}/${encodeURIComponent(entryId)}/archivos`)).json()) as { items: MuseumFile[] }).items
  }

  async download(fileId: string): Promise<Blob> {
    if (this.useMocks) {
      for (const list of demoFiles.values()) { const hit = list.find(x => x.id === fileId); if (hit) return hit.blob }
      throw new Error('El archivo no existe.')
    }
    return (await this.fetcher(`${this.base}/archivos/${encodeURIComponent(fileId)}`, {}, '*/*')).blob()
  }

  async upload(entryId: string, file: File, input: MuseumFileInput): Promise<MuseumFile> {
    const error = validateMuseumUpload(file, input); if (error) throw new Error(error)
    if (this.useMocks) {
      const list = demoFiles.get(entryId) ?? []
      if (list.length >= MAX_FILES) throw new Error(`Un contenido admite hasta ${MAX_FILES} archivos.`)
      const item = { id: `museo-demo-archivo-${demoNext++}`, entryId, kind: file.type === 'application/pdf' ? 'document' : 'image', title: input.title.trim(), story: input.story?.trim() || null, credit: input.credit?.trim() || null, contentType: file.type, sizeBytes: file.size, sortOrder: list.length, blob: file }
      demoFiles.set(entryId, [...list, item]); const { blob: _blob, ...rest } = item; return rest
    }
    const q = new URLSearchParams({ titulo: input.title.trim() }); if (input.story?.trim()) q.set('historia', input.story.trim()); if (input.credit?.trim()) q.set('credito', input.credit.trim())
    return (await this.fetcher(`${this.base}/${encodeURIComponent(entryId)}/archivos?${q}`, { method: 'POST', headers: { 'Content-Type': file.type }, body: file })).json() as Promise<MuseumFile>
  }

  async update(file: MuseumFile, input: MuseumFileInput): Promise<MuseumFile> {
    const title = input.title.trim(); if (title.length < 3 || title.length > 200) throw new Error('Escriba un título de 3 a 200 caracteres.')
    if (this.useMocks) { const hit = demoFiles.get(file.entryId)?.find(x => x.id === file.id); if (!hit) throw new Error('El archivo no existe.'); hit.title = title; hit.story = input.story?.trim() || null; hit.credit = input.credit?.trim() || null; const { blob: _blob, ...rest } = hit; return rest }
    return (await this.fetcher(`${this.base}/archivos/${encodeURIComponent(file.id)}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ title, story: input.story ?? null, credit: input.credit ?? null, sortOrder: file.sortOrder }) })).json() as Promise<MuseumFile>
  }

  async remove(file: MuseumFile): Promise<void> {
    if (this.useMocks) { demoFiles.set(file.entryId, (demoFiles.get(file.entryId) ?? []).filter(x => x.id !== file.id)); return }
    await this.fetcher(`${this.base}/archivos/${encodeURIComponent(file.id)}`, { method: 'DELETE' })
  }
}
