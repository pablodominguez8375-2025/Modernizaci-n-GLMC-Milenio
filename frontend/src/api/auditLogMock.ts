import type { AuditLogEvent, AuditLogQuery, AuditLogResponse } from './pmgmApi'

/** Eventos ficticios de la demostración: permiten probar filtros y páginas sin engrosar la carga inicial. */
export function mockAuditLog(query: AuditLogQuery, page: number, pageSize: number): AuditLogResponse {
  const m = [['Sistema', 'Usuarios', 'Asignó perfil temporal a usuario demostrativo', 'system.access.assignment.created'], ['Sistema', 'Correo', 'Probó configuración SMTP', 'system.mail.connection.tested'],
    ['Acceso', 'Inicio de sesión', 'Intento de autenticación rechazado', 'identity.login.rejected'], ['Acceso', 'Inicio de sesión', 'Inicio de sesión correcto', 'identity.login.succeeded']]
  const all: AuditLogEvent[] = Array.from({ length: 120 }, (_, n) => ({ id: `audit-${n + 1}`, occurredAtUtc: new Date(Date.UTC(2026, 11, 31, 15) - n * 36e5).toISOString(), user: ['Administrador QA', 'Usuario QA', 'Secretaría QA'][n % 3],
    ipAddress: `192.0.2.${10 + n % 20}`, menu: m[n % 4][0], submenu: m[n % 4][1], summary: m[n % 4][2], action: m[n % 4][3], result: n % 4 === 2 ? 'rejected' : 'success', correlationId: `qa-audit-${n + 1}` }))
  const time = (value?: string) => value ? Date.parse(value) : NaN
  const from = time(query.from), to = time(query.to), who = query.user?.trim().toLowerCase() ?? ''
  const found = all.filter(x => x.user.toLowerCase().includes(who) && (!query.result || x.result === query.result) && !(Date.parse(x.occurredAtUtc) < from) && !(Date.parse(x.occurredAtUtc) > to))
  return { total: found.length, page, pageSize, immutable: true, items: found.slice((page - 1) * pageSize, page * pageSize) }
}
