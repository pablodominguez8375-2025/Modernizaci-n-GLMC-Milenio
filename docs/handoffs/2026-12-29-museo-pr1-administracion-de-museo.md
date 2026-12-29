# Handoff 2026-12-29 — Museo, PR 1: cargo y perfil «Administración de Museo»

Agente: Claude (`agente:claude`). Rama: `claude/museo`. Es el PR 1 de 3 del Museo de la Orden.

## Pedido del Sponsor (29-12-2026)
Un menú «Museo» al que entran todos los Hermanos. Lo administra un perfil nuevo de la Orden, que el Sponsor nombró **«Administración de Museo»** (cargo y perfil). Los perfiles de la Orden los asignan el **Máster, Régimen Interior, la Gran Secretaría y la Gran Maestra** (decisión que vale para todos los perfiles, no solo el Museo). Sin videos por ahora; sin comentarios de los Hermanos; el administrador define qué grados ven cada elemento y si se avisa por grado.

## Plan en tres PR
1. **Este PR:** cargo y perfil «Administración de Museo» + la Gran Maestra asigna cargos de la Orden. No hay menú Museo todavía.
2. Museo de texto: noticias, personajes históricos y línea de tiempo; visibilidad y avisos por grado.
3. Subida de fotos, álbumes y documentos históricos (escaneo ClamAV, WebP y miniaturas).

## Cambios
- Backend: rol `museum_admin` (`InstitutionalRoles.MuseumAdmin`), `CanManageMuseum` (alcance Orden; Gran Logia Admin o Administración de Museo), capacidad `canManageMuseum` en la sesión, cargo `administracion_museo` (semilla `BootstrapCodes`, conferral `OfficeRoleConferral`, `DynamicRoleConferral.OrderRoles`, perfil de «Ver como» `administracion-museo`).
- **Migración `20261229130000_AddOrderMuseumAdministrationOffice`**: inserta el cargo en `core.office_definitions` si falta (idempotente, mismo patrón que Bibliotecario/Comunicaciones). Sin tablas nuevas.
- `CanEditOrderOffices` suma a la **Gran Maestría** (rol `grand_master`). Mensaje 403 actualizado.
- Frontend: perfil de demo «Administración de Museo», la Gran Maestra de la demo ya puede registrar cargos de la Orden, cargo en la lista de la demo, opción en asignaciones de perfiles y en «Ver como», fila en la matriz de perfiles, `demoProfileCapabilities.json` (paridad demo = real).
- App: el menú «Cargos de la Orden» no exige la vista `secretariat` a quien no es Gran Secretaría (la Gran Maestra no la tiene).

## Verificación local
- `tsc -b` limpio; vitest 183 archivos / 860 pruebas; lint sin errores.
- Backend: pruebas de Autorización, Bootstrap, Office y paridad demo-servidor (666) en verde. Pruebas de integración solo corren en CI.

## Para QA / servidor real
- Requiere esta migración (solo agrega la fila del cargo). Sin cambios de Keycloak ni de tema.
- Después, el Máster, Régimen Interior, la Gran Secretaría o la Gran Maestra asignan el cargo desde «Cargos de la Orden».
- El menú «Museo» llega en el PR 2; la ficha del Centro de ayuda del Museo también.
