/** Talleres a cargo de un Delegado Regional: consultas de solo lectura (mismo contrato que /api/delegado-regional/talleres). */
export interface DelegatedWorkshop {
  id: string; number: string | null; name: string; orienteCode: string | null; city: string | null; establishedOn: string | null; brothers: number
  officers: { office: string; name: string }[]
}
export interface DelegatedWorkshopList { delegations: string[]; cities: string[]; workshops: DelegatedWorkshop[] }
export interface WorkshopSummary {
  brothers: number; meetingsHeldLast12Months: number; lastMeeting: string | null; attendancePercent: number | null
  instructionsHeldLast12Months: number; lastInstruction: string | null; currentOfficeTypes: number
}
export interface DelegatedBrother { id: string; name: string; degree: string | null; number: string | null; type: string; since: string | null }
export interface DelegatedOffice { office: string; name: string; period: string; startDate: string | null; endDate: string | null; current: boolean }
export interface DelegatedMeetingAttendance { date: string; type: string; grade: string; present: number; excused: number; absent: number }
export interface DelegatedInstruction { date: string; grade: string; topic: string; category: string | null; office: string; status: string; present: number }

/** Indicadores que le piden atención al Delegado. Reglas simples y explicables, no una calificación. */
export function attentionPoints(s: WorkshopSummary, today = new Date()): string[] {
  const points: string[] = []
  const monthsSince = (iso: string | null) => iso ? (today.getTime() - new Date(iso).getTime()) / (30.4 * 86_400_000) : Infinity
  if (s.meetingsHeldLast12Months === 0) points.push('No registra Tenidas realizadas en los últimos 12 meses.')
  else if (monthsSince(s.lastMeeting) > 3) points.push('La última Tenida realizada fue hace más de 3 meses.')
  if (s.attendancePercent !== null && s.attendancePercent < 50) points.push('La asistencia a las Tenidas es menor al 50 %.')
  if (s.instructionsHeldLast12Months === 0) points.push('No registra sesiones de docencia en los últimos 12 meses.')
  if (s.currentOfficeTypes < 5) points.push('Tiene pocos cargos vigentes registrados.')
  return points
}

const demoWorkshops: DelegatedWorkshop[] = [
  { id: 'demo-dw-1', number: '101', name: 'Taller Demostrativo Nº 101', orienteCode: 'VAL', city: 'Valparaíso', establishedOn: '1995-05-20', brothers: 3, officers: [{ office: 'venerable_maestro', name: 'Hermano Sintético Uno' }, { office: 'secretario', name: 'Hermana Sintética Dos' }] },
  { id: 'demo-dw-2', number: '102', name: 'Taller Demostrativo Nº 102', orienteCode: 'VIN', city: 'Viña del Mar', establishedOn: '2008-09-02', brothers: 2, officers: [{ office: 'venerable_maestro', name: 'Hermano Sintético Cuatro' }] },
]
const demoBrothers: Record<string, DelegatedBrother[]> = {
  'demo-dw-1': [
    { id: 'demo-b-1', name: 'Hermano Sintético Uno', degree: 'master', number: null, type: 'regular', since: '2012-04-01' },
    { id: 'demo-b-2', name: 'Hermana Sintética Dos', degree: 'master', number: null, type: 'regular', since: '2016-08-15' },
    { id: 'demo-b-3', name: 'Hermano Sintético Tres', degree: 'fellowcraft', number: null, type: 'regular', since: '2024-03-10' },
  ],
  'demo-dw-2': [
    { id: 'demo-b-4', name: 'Hermano Sintético Cuatro', degree: 'master', number: null, type: 'regular', since: '2010-01-20' },
    { id: 'demo-b-5', name: 'Hermana Sintética Cinco', degree: 'apprentice', number: null, type: 'regular', since: '2026-06-02' },
  ],
}
const demoOffices: Record<string, DelegatedOffice[]> = {
  'demo-dw-1': [
    { office: 'venerable_maestro', name: 'Hermano Sintético Uno', period: '2026-2027', startDate: '2026-03-01', endDate: null, current: true },
    { office: 'secretario', name: 'Hermana Sintética Dos', period: '2026-2027', startDate: '2026-03-01', endDate: null, current: true },
    { office: 'venerable_maestro', name: 'Hermana Sintética Dos', period: '2024-2025', startDate: '2024-03-01', endDate: '2026-02-28', current: false },
  ],
  'demo-dw-2': [{ office: 'venerable_maestro', name: 'Hermano Sintético Cuatro', period: '2026-2027', startDate: '2026-03-01', endDate: null, current: true }],
}
const demoSummary: Record<string, WorkshopSummary> = {
  'demo-dw-1': { brothers: 3, meetingsHeldLast12Months: 14, lastMeeting: '2026-12-10', attendancePercent: 78, instructionsHeldLast12Months: 6, lastInstruction: '2026-11-20', currentOfficeTypes: 7 },
  'demo-dw-2': { brothers: 2, meetingsHeldLast12Months: 2, lastMeeting: '2026-05-12', attendancePercent: 40, instructionsHeldLast12Months: 0, lastInstruction: null, currentOfficeTypes: 1 },
}
const demoAttendance: Record<string, DelegatedMeetingAttendance[]> = {
  'demo-dw-1': [{ date: '2026-12-10', type: 'regular', grade: 'master', present: 3, excused: 0, absent: 0 }, { date: '2026-11-26', type: 'regular', grade: 'apprentice', present: 2, excused: 1, absent: 0 }],
  'demo-dw-2': [{ date: '2026-05-12', type: 'regular', grade: 'master', present: 1, excused: 0, absent: 1 }],
}
const demoInstruction: Record<string, DelegatedInstruction[]> = {
  'demo-dw-1': [{ date: '2026-11-20', grade: 'apprentice', topic: 'Los símbolos del Primer Grado (tema de ejemplo)', category: 'Simbolismo', office: 'orador', status: 'held', present: 3 }],
  'demo-dw-2': [],
}

type Send = <T>(path: string, init?: RequestInit) => Promise<T>
export class DelegatedWorkshopsClient {
  constructor(private readonly send: Send, private readonly useMocks: boolean) {}
  private base(id: string) { return `/api/delegado-regional/talleres/${encodeURIComponent(id)}` }
  async list(): Promise<DelegatedWorkshopList> {
    return this.useMocks ? { delegations: ['Delegación de demostración'], cities: ['Valparaíso', 'Viña del Mar'], workshops: demoWorkshops } : this.send<DelegatedWorkshopList>('/api/delegado-regional/talleres')
  }
  async summary(id: string): Promise<WorkshopSummary> { return this.useMocks ? (demoSummary[id] ?? demoSummary['demo-dw-1']) : this.send<WorkshopSummary>(`${this.base(id)}/resumen`) }
  async brothers(id: string): Promise<DelegatedBrother[]> { return this.useMocks ? (demoBrothers[id] ?? []) : (await this.send<{ items: DelegatedBrother[] }>(`${this.base(id)}/hermanos`)).items }
  async offices(id: string): Promise<DelegatedOffice[]> { return this.useMocks ? (demoOffices[id] ?? []) : (await this.send<{ items: DelegatedOffice[] }>(`${this.base(id)}/cargos`)).items }
  async attendance(id: string): Promise<DelegatedMeetingAttendance[]> { return this.useMocks ? (demoAttendance[id] ?? []) : (await this.send<{ items: DelegatedMeetingAttendance[] }>(`${this.base(id)}/asistencia`)).items }
  async instruction(id: string): Promise<DelegatedInstruction[]> { return this.useMocks ? (demoInstruction[id] ?? []) : (await this.send<{ items: DelegatedInstruction[] }>(`${this.base(id)}/docencia`)).items }
}
