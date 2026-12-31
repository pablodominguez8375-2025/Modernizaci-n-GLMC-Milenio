export interface MemberDataExportContext { useMocks: boolean; baseUrl: string; token?: string | null; onUnauthorized?: () => Promise<void> }

/** Portabilidad de datos (Ley 21.719): descarga del archivo JSON del propio Hermano (módulo aparte para no engrosar la carga inicial). */
export async function downloadMemberData({ useMocks, baseUrl, token, onUnauthorized }: MemberDataExportContext): Promise<{ blob: Blob; fileName: string }> {
  if (useMocks) {
    const demo = { formato: 'glmch-portabilidad-v1', generadoEl: new Date().toISOString(), titular: { nombres: 'Hermano', apellidos: 'Demostración', correo: 'hermano@example.invalid', gradoActual: '3' },
      pertenenciaATalleres: [{ taller: 'Taller Demostración', tipo: 'regular', desde: '2020-03-01', estado: 'active' }], historialDeGrados: [], cargos: [], asistencia: { tenidasYCeremonias: [], instrucciones: [] }, tesoreria: { cuotas: [] }, hospitalaria: [], nota: 'Archivo de demostración con datos ficticios.' }
    return { blob: new Blob([JSON.stringify(demo, null, 2)], { type: 'application/json;charset=utf-8' }), fileName: 'mis-datos-GLMCH-demostracion.json' }
  }
  if (!token) throw new Error('Debe ingresar para descargar sus datos.')
  const response = await fetch(`${baseUrl}/api/member-self/data-export`, { credentials: 'omit', redirect: 'error', cache: 'no-store', headers: { Authorization: `Bearer ${token}` } })
  if (response.status === 401) await onUnauthorized?.()
  if (response.status === 404) throw new Error('Su cuenta no está vinculada a una ficha de Hermano; no hay datos que descargar.')
  if (!response.ok) throw new Error('No fue posible preparar sus datos. Intente de nuevo más tarde.')
  const name = /filename="?([^";]+)"?/i.exec(response.headers.get('Content-Disposition') ?? '')?.[1]
  return { blob: await response.blob(), fileName: name && /^[\w.-]+$/.test(name) ? name : 'mis-datos-GLMCH.json' }
}
