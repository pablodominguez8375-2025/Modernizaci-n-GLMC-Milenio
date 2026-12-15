# Registro de continuidad — perfiles de Orden disponibles para asignación

Fecha: 15-12-2026
Proyecto: Plan Modernización GLMC Centenario
Idioma funcional: español latino
Estado: corrección implementada en rama `fix/perfiles-orden-disponibles`
PR: #1207 — https://github.com/pablodominguez8375-2025/Modernizaci-n-GLMC-Milenio/pull/1207

## 1. Solicitud del Sponsor

Se solicitó que los códigos y conceptos del proyecto estén en español latino y que los perfiles institucionales de la Orden puedan asignarse desde «Asignación de perfiles».

La regla funcional solicitada es:

- Los cargos propios del Taller se mantienen en «Cargos vigentes» y sus flujos institucionales.
- Los perfiles de Orden —Comunicaciones, Archivo, Gran Maestro, Gran Orador, Gran Secretaría, Régimen Interior, Tesorería, Hospitalaria y otros— deben poder asignarse desde «Asignación de perfiles».
- Un hermano puede acumular varios cargos de Taller y uno o más perfiles de Orden.
- Toda asignación de Orden debe registrar motivo y respaldo: decreto, resolución, acta o autorización, referencia, fecha y autoridad emisora.
- La fecha de término es opcional, también para Gran Tesorería y Gran Hospitalaria.
- El registro debe quedar documentado para continuidad y seguimiento por otras IA.

## 2. Qué se implementó inicialmente

La primera implementación:

- Permitió los roles de Orden en el backend y frontend.
- Agregó validación de motivo y respaldo documental.
- Mostró los campos de respaldo en la pantalla de asignación.
- Permitió fecha de término opcional.
- Actualizó pruebas, ayuda y auditoría.
- Se fusionó previamente en `dev` mediante el PR #1204.

## 3. Problema observado en la prueba real

La captura del Sponsor mostró:

- Mensaje: «No hay perfiles técnicos creados todavía».
- Selector de perfil vacío.
- El usuario estaba correctamente seleccionado, pero no existía ningún perfil asignable para elegir.

## 4. Causa comprobada

La causa no era el usuario ni la pantalla de asignación.

El catálogo guardado solo contenía perfiles de sistema. La interfaz excluía esos perfiles correctamente porque no deben asignarse como perfiles técnicos comunes. Los cargos de Orden solo habían sido agregados como opciones para que un administrador creara perfiles manualmente en «Perfiles técnicos», pero no se habían creado perfiles institucionales iniciales.

Resultado: el sistema conocía los cargos, pero no tenía objetos de perfil disponibles para asignar.

## 5. Corrección en desarrollo

La rama `fix/perfiles-orden-disponibles` corrige el problema de raíz:

- Crea perfiles institucionales predefinidos de Orden.
- Los agrega automáticamente también a catálogos ya existentes.
- Los muestra directamente en «Asignación de perfiles».
- Los marca como institucionales asignables.
- Los protege contra edición, eliminación o modificación accidental de permisos.
- Mantiene la validación de motivo y respaldo documental.
- Mantiene separado el flujo de cargos propios del Taller.
- Conserva compatibilidad con perfiles y asignaciones anteriores.

Perfiles predefinidos incluidos:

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

## 6. Archivos modificados

- `backend/src/PMGM.Api/Modules/Authorization/DynamicAccessEndpoints.cs`
- `backend/src/PMGM.Api/Modules/Authorization/DynamicRoleConferral.cs`
- `frontend/src/api/dynamicAccess.ts`
- `frontend/src/UserAccessAssignments.tsx`

## 7. Criterios de aceptación

La corrección se considera correcta cuando:

1. El catálogo existente carga perfiles de Orden aunque antes no tuviera ninguno.
2. El selector deja de mostrar «No hay perfiles técnicos creados todavía».
3. Aparecen los perfiles institucionales con nombres en español.
4. Se puede seleccionar un perfil para el hermano elegido.
5. Al elegir un perfil de Orden aparecen los campos de motivo y respaldo.
6. El backend acepta la asignación solo con esos respaldos completos.
7. La asignación queda visible en el historial.
8. Una segunda asignación de otro perfil se acumula sin eliminar la anterior.
9. Los cargos de Taller continúan funcionando por su flujo propio.
10. Los perfiles institucionales no pueden borrarse ni modificarse accidentalmente.

## 8. Estado y continuidad

- PR actual: #1207.
- Rama actual: `fix/perfiles-orden-disponibles`.
- Base: `dev`.
- Validaciones automáticas iniciadas: CI, frontend, showcase Pages e instalable QA.
- No fusionar hasta revisar el resultado de las validaciones.
- No promover `main`.
- No desplegar producción con este cambio sin validación funcional del selector.

## 9. Próxima acción para cualquier IA

1. Consultar el PR #1207 y su estado de CI.
2. Si las validaciones pasan, revisar que el catálogo agregue perfiles a snapshots existentes.
3. Ejecutar o revisar una prueba de asignación real con un hermano de prueba.
4. Fusionar a `dev`.
5. Actualizar este registro y el documento maestro de Drive.
6. Informar al Sponsor que debe cerrar y volver a abrir la pantalla o recargar el catálogo después de la actualización.


## 10. Regla permanente de paridad Demo GitHub Pages ↔ QA

La demo publicada en GitHub Pages y el entorno QA deben mantenerse funcionalmente alineados.

Regla general del proyecto:

- Toda funcionalidad que exista en la demo GitHub Pages y aporte una mejora debe trasladarse a QA.
- Toda funcionalidad que exista en QA y aporte una mejora debe trasladarse a la demo GitHub Pages.
- Antes de copiar cambios se deben comparar ambos entornos y conservar la versión más completa, sin sobrescribir ni perder funcionalidades existentes.
- Demo y QA no deben evolucionar como líneas independientes cuando una mejora ya fue validada en uno de ellos.
- Después de cada sincronización se debe verificar la funcionalidad en el entorno receptor y registrar commit, fecha, origen, destino, cambios trasladados y resultado.
- Si las implementaciones difieren, se debe integrar la solución superior en una rama de trabajo, ejecutar pruebas y luego actualizar ambos destinos según el flujo autorizado.
- Esta regla no autoriza por sí sola la promoción a `main` ni el despliegue productivo; esos pasos conservan sus controles correspondientes.

Criterio para decidir qué versión aporta más: mayor cobertura funcional, cumplimiento de los requisitos del Sponsor, compatibilidad con datos existentes, pruebas aprobadas, seguridad y mejor experiencia en español latino.
