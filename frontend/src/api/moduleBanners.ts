/** Encabezados editables de Biblioteca Virtual, Biblioteca física, Museo y Documentos oficiales. Mismo contrato en la demo y en el sistema. */
export type BannerModule = 'biblioteca-virtual' | 'biblioteca-fisica' | 'museo' | 'documentos-oficiales' | 'comunicaciones'
export interface ModuleBanner { module: BannerModule; paragraph: string | null; hasImage: boolean; imageVersion: number; imageAlt: string | null; canEdit: boolean }
type Fetcher = (path: string, init?: RequestInit, accept?: string) => Promise<Response>

export const BANNER_IMAGE_MAX_BYTES = 5 * 1024 * 1024
export const COVER_IMAGE_MAX_BYTES = 1024 * 1024
export const BANNER_PARAGRAPH_MAX = 400
export const IMAGE_ALT_MAX = 200

/** Mismas reglas que el servidor: solo PNG o JPG, tamaño limitado y un texto que describa la imagen. */
export function validateImage(file: Pick<File, 'type' | 'size'>, alt: string, maxBytes: number): string | null {
  const text = alt.trim()
  if (text.length < 3 || text.length > IMAGE_ALT_MAX) return `Describa la imagen en 3 a ${IMAGE_ALT_MAX} caracteres, para quienes no pueden verla.`
  if (file.type !== 'image/png' && file.type !== 'image/jpeg') return 'Suba una imagen PNG o JPG.'
  if (file.size <= 0) return 'El archivo está vacío.'
  if (file.size > maxBytes) return `La imagen excede ${maxBytes / (1024 * 1024)} MB.`
  return null
}

export function validateParagraph(text: string): string | null {
  if (text.trim().length > BANNER_PARAGRAPH_MAX) return `El párrafo admite hasta ${BANNER_PARAGRAPH_MAX} caracteres.`
  return null
}

interface DemoBanner { paragraph: string | null; image: Blob | null; imageAlt: string | null; version: number }
const demoStore = new Map<BannerModule, DemoBanner>()

export class ModuleBannersClient {
  constructor(private readonly fetcher: Fetcher, private readonly useMocks: boolean, private readonly canEdit: (module: BannerModule) => boolean) {}

  async get(module: BannerModule): Promise<ModuleBanner> {
    if (this.useMocks) return this.demoDto(module)
    return (await this.fetcher(`/api/encabezados/${module}`)).json() as Promise<ModuleBanner>
  }

  async saveParagraph(module: BannerModule, paragraph: string): Promise<ModuleBanner> {
    const error = validateParagraph(paragraph); if (error) throw new Error(error)
    if (this.useMocks) { this.assertDemoEdit(module); const row = this.row(module); row.paragraph = paragraph.trim() || null; return this.demoDto(module) }
    return (await this.fetcher(`/api/encabezados/${module}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ paragraph }) })).json() as Promise<ModuleBanner>
  }

  async uploadImage(module: BannerModule, file: File, alt: string): Promise<ModuleBanner> {
    const error = validateImage(file, alt, BANNER_IMAGE_MAX_BYTES); if (error) throw new Error(error)
    if (this.useMocks) { this.assertDemoEdit(module); const row = this.row(module); row.image = file; row.imageAlt = alt.trim(); row.version++; return this.demoDto(module) }
    return (await this.fetcher(`/api/encabezados/${module}/imagen?alt=${encodeURIComponent(alt.trim())}`, { method: 'POST', headers: { 'Content-Type': file.type }, body: file })).json() as Promise<ModuleBanner>
  }

  async removeImage(module: BannerModule): Promise<ModuleBanner> {
    if (this.useMocks) { this.assertDemoEdit(module); const row = this.row(module); row.image = null; row.imageAlt = null; row.version++; return this.demoDto(module) }
    return (await this.fetcher(`/api/encabezados/${module}/imagen`, { method: 'DELETE' })).json() as Promise<ModuleBanner>
  }

  /** Imagen de fondo lista para mostrar (dirección temporal del navegador); quien la pide debe liberarla con URL.revokeObjectURL. */
  async imageUrl(module: BannerModule): Promise<string | null> {
    if (this.useMocks) { const image = demoStore.get(module)?.image; return image ? URL.createObjectURL(image) : null }
    const response = await this.fetcher(`/api/encabezados/${module}/imagen`, {}, 'image/*')
    return URL.createObjectURL(await response.blob())
  }

  private row(module: BannerModule): DemoBanner { let row = demoStore.get(module); if (!row) { row = { paragraph: null, image: null, imageAlt: null, version: 0 }; demoStore.set(module, row) } return row }
  private assertDemoEdit(module: BannerModule) { if (!this.canEdit(module)) throw new Error('No tiene permiso para realizar esta acción.') }
  private demoDto(module: BannerModule): ModuleBanner {
    const row = demoStore.get(module)
    return { module, paragraph: row?.paragraph ?? null, hasImage: row?.image != null, imageVersion: row?.version ?? 0, imageAlt: row?.imageAlt ?? null, canEdit: this.canEdit(module) }
  }
}

/** Solo para pruebas: deja la demo sin encabezados personalizados. */
export function resetDemoBanners() { demoStore.clear() }
