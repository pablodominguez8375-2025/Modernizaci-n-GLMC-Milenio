import type { CalendarEvent, PublishActivityRequest, PublishActivityResult } from './calendarApi'
import { demoPublished } from './calendarDemoStore'

/** Cargado de forma diferida (fuera del presupuesto inicial): cuerpo real de publicación y simulación de la demo. */
export function publishBody(request: PublishActivityRequest) {
  return {
    title: request.title, eventType: 'activity', startsAtUtc: request.startsAtUtc, endsAtUtc: request.endsAtUtc, timeZoneId: 'America/Santiago',
    locationDisplay: request.locationDisplay || null, spaceId: null, organizationId: request.organizationId,
    scopeType: request.organizationId ? 'lodge' : 'order', scopeReference: null, visibility: request.organizationId ? 'lodge' : 'institutional',
    status: 'confirmed', occupancyOnlyWhenRestricted: false, responsibleSubject: null,
    grade: request.grade === 'all' ? null : request.grade, notifyMembers: request.notifyMembers,
  }
}

export function demoAnnounceActivity() { return { eligible: 40, queued: 0, alreadyNotified: 40, notAllowed: 0 } }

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
