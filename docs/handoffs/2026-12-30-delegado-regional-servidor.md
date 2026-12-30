# Delegado Regional y Delegaciones — etapa 1 (servidor) (2026-12-30)

Pedido del Sponsor: cargo institucional «Delegado Regional», asignado por la Gran Maestría o la Gran Secretaría, que ve Talleres fuera de Santiago y solo en lectura. Las **Delegaciones** actuales son Valparaíso, Ñuble y Bío Bío, Norte, Maule, Araucanía y Perú, y debe poder **crearse el nombre y las ciudades que gestiona**.
Decisiones del Sponsor: solo lectura de datos del Taller; la ciudad es la ya registrada en cada Taller; asignan la Gran Maestría y la Gran Secretaría; **una ciudad pertenece a una sola Delegación**.

## Modelo
- Delegación (`core.regional_delegations`): nombre único (sin tildes ni mayúsculas), estado activa o dada de baja. La migración `20261230200000_AddRegionalDelegations` siembra las seis actuales **sin ciudades** (no se inventan; las asigna la Gran Secretaría).
- Ciudades de la Delegación (`core.regional_delegation_cities`): índice único por ciudad normalizada.
- Asignación (`core.regional_delegate_delegations`): cargo vigente del Delegado + Delegación; un Delegado puede tener varias.

## Servidor
- El cargo `delegado_regional` confiere el rol `regional_delegate` **sin** alcance de toda la Orden ni Taller propio (`OfficeRoleConferral.IsRegionalDelegate`; `RoleFor` sigue devolviendo null a propósito).
- `GET/POST/PUT /api/delegaciones`, `POST /api/delegaciones/{id}/baja` (libera ciudades y asignaciones), `GET /api/delegaciones/ciudades` (ciudades de los Talleres y su Delegación): leer = quien consulta cargos de la Orden; crear, editar y dar de baja = quien registra cargos de la Orden (Máster, Régimen Interior, Gran Secretaría, Gran Maestría). Todo auditado.
- `GET /api/delegados-regionales` y `PUT /api/delegados-regionales/{cargoId}/delegaciones`.
- `GET /api/delegado-regional/talleres`: solo el rol Delegado Regional; Talleres vigentes de las ciudades de sus Delegaciones (número, nombre, oriente, ciudad, Hermanos, cargos vigentes). Sin RUT ni contacto. Auditado.

## Pendiente (etapa 2)
Pantallas (administrar Delegaciones y asignarlas en «Cargos de la Orden», vista «Talleres a mi cargo»), demo con la misma estructura (`DemoProfileParityTests`), ficha de ayuda, pruebas de integración y definir si el Delegado ve más datos (asistencia, resúmenes).
