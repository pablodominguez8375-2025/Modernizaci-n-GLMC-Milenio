# Perfiles de la Orden asignables — continuidad

Fecha: 2026-12-15
Rama: `feature/perfiles-orden-asignables`
Estado: implementación preparada para revisión y fusión hacia `dev`
Idioma funcional: español latino

## Decisión funcional

Los permisos técnicos se acumulan y no reemplazan los cargos institucionales del hermano.

- Los cargos propios del Taller continúan asignándose por los flujos institucionales de cargos vigentes.
- Los perfiles técnicos de la Orden se crean y asignan desde «Asignación de perfiles».
- La asignación es acumulativa: un hermano puede tener dos cargos de Taller y, simultáneamente, uno o más perfiles de la Orden.
- Una asignación superpuesta del mismo perfil, sujeto y alcance se rechaza para evitar duplicidad.

## Perfiles de la Orden habilitados

La lista de cargos base que puede conceder un perfil técnico de alcance Orden incluye:

- Comunicaciones
- Bibliotecario
- Gran Archivero
- Gestión Documental
- Jefatura de Docencia
- Gran Primer Vigilante
- Gran Segundo Vigilante
- Inmediato Ex Gran Maestro
- Gran Orador
- Gran Maestro
- Gran Secretaría
- Régimen Interior
- Gran Tesorería
- Gran Hospitalaria
- Privacidad

El Máster crea el perfil técnico en «Perfiles técnicos», selecciona alcance «Toda la Gran Logia (Orden)», el cargo base, menús y acciones. Luego lo asigna al usuario en «Asignación de perfiles».

## Respaldo obligatorio

Toda asignación cuyo perfil tenga alcance Orden exige:

1. Motivo, entre 10 y 500 caracteres.
2. Tipo de respaldo: decreto, resolución, acta o autorización.
3. Número o referencia del respaldo.
4. Fecha del respaldo.
5. Autoridad emisora.

La fecha «Hasta» es opcional. Si se informa, no puede ser anterior a «Desde». No existe una regla especial de vencimiento para Gran Tesorería ni Gran Hospitalaria.

Los datos quedan almacenados en la asignación y se muestran en el historial para auditoría.

## Compatibilidad

Los campos de respaldo son opcionales en el modelo de datos para mantener legibles asignaciones antiguas; las nuevas asignaciones de Orden sí los validan obligatoriamente. No se modifican las atribuciones institucionales finales ni se concede automáticamente firma, aprobación o cargo formal por el solo hecho de crear un perfil técnico.

## Archivos principales modificados

- `backend/src/PMGM.Api/Modules/Authorization/DynamicRoleConferral.cs`
- `backend/src/PMGM.Api/Modules/Authorization/DynamicAccessEndpoints.cs`
- `backend/tests/PMGM.Api.Tests/Integration/DynamicRoleConferralHttpTests.cs`
- `frontend/src/api/dynamicAccess.ts`
- `frontend/src/api/accessScopes.test.ts`
- `frontend/src/UserAccessAssignments.tsx`
- `frontend/src/AccessProfileDesigner.tsx`
- `frontend/src/help/helpGuides.ts`

## Validación y siguiente paso

Se actualizaron las validaciones cliente/servidor, la pantalla de asignación, la ayuda y las pruebas de integración. Falta ejecutar la validación automática de la rama y obtener la revisión de la solicitud antes de fusionar a `dev`. No se promueve `main` ni se despliega producción en este cambio.
