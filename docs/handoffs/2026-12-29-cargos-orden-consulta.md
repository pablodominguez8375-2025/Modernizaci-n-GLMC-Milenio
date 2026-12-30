# Cargos de la Orden: consulta de solo lectura (29-12-2026)

Decisión del Sponsor: pueden **ver** «Cargos de la Orden» la Gran Secretaría, la Gran Maestría, Régimen Interior, la Gran Tesorería y la Gran Hospitalaria; en el Taller, Tesorería, Secretaría, Venerable y Hospitalaria. Editar, designar y cerrar cargos sigue en Régimen Interior, Gran Secretaría, Gran Maestría y Máster.

## Cambios
- Backend: `CanReadOrderOffices` en `InstitutionalAccess`; capacidad `canReadOrderOffices` en la sesión; `GET` del listado usa lectura, el resto sigue exigiendo edición. Prueba `OrderOfficeReadAuthorizationTests`.
- Frontend: `OrderOfficePage` con `canEdit` (solo lectura oculta formulario y acciones); menú en la sección institucional y sección propia «La Orden» cuando no hay gestión institucional; `orderOffices` fuera de `viewCodes` (lección del Museo).
- Demo = real: `canReadOrderOffices` en `demoProfiles.ts` y `demoProfileCapabilities.json`.
- Ayuda: ficha `cargos-de-la-orden-consulta`.
- Auditoría de demo: sidebar de `lodge` pasa a 19 entradas y exige «Cargos de la Orden».

## Verificación local
tsc, vitest (869), backend Autorización/Paridad (565), auditoría móvil completa: 27 perfiles, 843 estados, 0 errores de consola.

## Pendiente
Fusión con «fusiona #N» del Sponsor. Sin migraciones nuevas.
