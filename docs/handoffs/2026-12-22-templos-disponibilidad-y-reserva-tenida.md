# Handoff 2026-12-22 — Templos y salas: disponibilidad, reservas y reserva automática al registrar la Tenida

Agente: Claude (PR #1253). Pedido del Sponsor (22-dic): (1) la Secretaría del Taller ve qué templos/salas están libres u ocupados; (2) la Gran Secretaría ve el detalle de las reservas (quién, cuándo); (3) al registrar la Tenida se elige entre los templos disponibles y se reserva automáticamente.

## Decisiones del Sponsor
- La Tenida lleva **hora de inicio** y **duración** (3 h por defecto).
- **Reserva directa**: sin aprobación de la Gran Secretaría; si otro Taller tomó el templo antes, el sistema avisa y se elige otro.
- **Solo templos** (las salas de Secretaría siguen pidiéndose a la Gran Secretaría).
- **Se libera automáticamente** al cancelar la Tenida.

## Qué se hizo
Backend
- `LodgeMeeting`: columnas nuevas nullable `StartsAtUtc`, `EndsAtUtc`, `SpaceId`, `SpaceReservationId` (migración `20261222190000_AddLodgeMeetingSpaceReservation`; también en `SupportLodgeDataHealthEndpoints`). Las Tenidas antiguas no cambian.
- `POST …/talleres/{id}/tenidas` acepta `startTime` («HH:mm», hora de Chile), `durationMinutes` (30–720) y `spaceId`. Con `spaceId`: solo Tenida presencial, solo templos activos, reserva dentro de una transacción Serializable con la misma verificación de choque de la Gran Secretaría (`LodgeMeetingSpaceReservation`); el nombre del templo pasa a `locationReference`. Respuesta 409 si ya está ocupado.
- **Nuevo** `POST /api/gestion-logial/tenidas/{id}/cancelar` (solo Tenida programada; Secretaría del Taller): cancela y libera la reserva (idempotente). Antes no existía forma de cancelar una Tenida.
- Auditoría: `lodge.meeting.space_reservation.created|rejected|released`, `lodge.meeting.cancelled`.
- Se reutiliza `GET /api/secretaria/espacios/disponibilidad` (Taller: solo libre/ocupado, sin nombres) y `GET /api/gran-secretaria/reservas` (Gran Secretaría; incluye canceladas, el front filtra `reserved`).
- Test de integración `LodgeMeetingTempleReservationHttpTests` (en shard `a`).

Frontend (demo = real)
- Registrar tenida: «Hora de inicio», «Duración», «Reservar templo automáticamente» (libres/ocupados según horario); «Cancelar Tenida» en la Tenida seleccionada.
- Secretaría del Taller › Templos y salas: «Disponibilidad de templos y salas» (solo lectura).
- Gran Secretaría › Templos y salas: «Reservas de templos y salas» agrupadas por día con Taller y horario.
- Demo: almacén compartido en `api/spaceRequests.ts` (`demoTempleBookings`), segundo templo demo «Templo Anexo».
- Centro de ayuda: ficha nueva `reservar-templo-tenida` (novedad 2026-12-22) y paso nuevo en `responder-espacio`.
- Presupuesto de carga inicial subido a 185 000 B (+1 KB).

## Pendientes / notas
- El calendario institucional sigue proyectando la Tenida como día completo (no usa aún la hora); mejora posible.
- Cambiar fecha/hora de una Tenida ya creada no existe (hay que cancelar y registrar de nuevo); la cancelación libera el templo.
- Instalar en QA requiere el Actualizador (migración nueva, `Autorizo` del Sponsor).
