# Delegado Regional — etapa 1 (servidor) (2026-12-30)

Pedido del Sponsor: cargo institucional «Delegado Regional», asignado por la Gran Maestría o la Gran Secretaría, que ve Talleres fuera de Santiago según las ciudades que se le asignen (un Delegado puede tener varias) y solo en lectura.
Decisiones del Sponsor: solo lectura de datos del Taller; la ciudad es la ya registrada en cada Taller; asignan la Gran Maestría y la Gran Secretaría.

## Qué hace
- El cargo `delegado_regional` (Gran Logia, varios titulares) ahora confiere el rol `regional_delegate` **sin** alcance de toda la Orden ni Taller propio (`OfficeRoleConferral.IsRegionalDelegate`; `RoleFor` sigue devolviendo null a propósito).
- Tabla `core.regional_delegate_cities` (migración `20261230200000_AddRegionalDelegateCities`): ciudades por cargo vigente, única por ciudad normalizada (sin tildes ni mayúsculas).
- `GET /api/delegados-regionales` y `GET /api/delegados-regionales/ciudades`: quien consulta cargos de la Orden. `PUT /api/delegados-regionales/{cargoId}/ciudades`: quien registra cargos de la Orden (Máster, Régimen Interior, Gran Secretaría, Gran Maestría); auditado.
- `GET /api/delegado-regional/talleres`: solo el rol Delegado Regional; Talleres vigentes de sus ciudades con número, nombre, oriente, ciudad, cantidad de Hermanos y cargos vigentes. Sin RUT ni contacto. Auditado.

## Pendiente (etapa 2)
Pantallas: asignar ciudades en «Cargos de la Orden», vista «Talleres a mi cargo», demo con la misma estructura (`DemoProfileParityTests`), ficha de ayuda, pruebas de integración de los endpoints, y decidir con el Sponsor si el Delegado debe ver más datos (asistencia, resúmenes).
