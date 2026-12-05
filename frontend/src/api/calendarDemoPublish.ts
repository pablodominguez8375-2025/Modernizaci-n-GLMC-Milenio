import type { CalendarEvent, PublishActivityRequest, PublishActivityResult } from './calendarApi'
import { demoPublished } from './calendarDemoStore'

/** Cargado de forma diferida: sólo la demostración publica sin servidor. */
export function demoPublishActivity(request: PublishActivityRequest): PublishActivityResult {
  const event: CalendarEvent = {
    id: crypto.randomUUID(), title: request.title.trim(), eventType: 'activity', startsAtUtc: request.startsAtUtc, endsAtUtc: request.endsAtUtc,
    timeZoneId: 'America/Santiago', locationDisplay: request.locationDisplay?.trim() || null, spaceId: null, organizationId: request.organizationId,
    visibility: request.organizationId ? 'lodge' : 'institutional', status: 'confirmed', sourceModule: 'calendar', sourceEntityType: 'manual',
    sourceEntityId: null, responsibleSubject: null, isMasked: false, grade: request.grade === 'all' ? null : request.grade,
  }
  demoPublished.push(event)
  const reached = request.grade === 'master' ? 12 : request.grade === 'fellow_craft' ? 28 : 40
  return { event, announcement: request.notifyMembers ? { status: 'completed', eligible: reached, queued: reached, alreadyNotified: 0, notAllowed: 0 } : null }
}
