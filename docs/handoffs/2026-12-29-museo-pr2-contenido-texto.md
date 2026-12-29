# Handoff · Museo PR 2 de 3 — contenido de texto

Agente: Claude (chat «Desarrollo»). Rama `claude/museo-contenido`. Continúa PR #1310 (cargo/perfil «Administración de Museo»).

## Qué entrega
- Menú **Museo** (bajo «Biblioteca y documentos»), de solo lectura para todo Hermano activo; sin comentarios ni videos.
- Tres tipos de contenido: **noticias**, **personajes históricos** (biografía, categoría, años, fuentes) y **hitos** de la línea de tiempo.
- **Grado mínimo** por contenido (1 Aprendiz = todos, 2 desde Compañero, 3 solo Maestros), definido por Administración de Museo. El servidor filtra por el grado efectivo del Hermano; un borrador, un contenido despublicado o de grado superior responde 404 a quien no administra.
- **Aviso por grado** opcional al publicar (bandeja interna, plantilla `museum.entry.published`, idempotente por contenido y destinatario; solo membresías activas con grado suficiente).
- Panel «Administrar» (`canManageMuseum`): crear, editar, publicar, despublicar, eliminar (solo borradores/despublicados). Todo auditado (`museo.contenido.*`).
- Fichas del Centro de ayuda: `museo-leer` y `museo-administrar` (novelty 2026-12-29).

## Backend
`Modules/Museum/*` (entidad, reglas, endpoints `/api/museo`, anunciador), tabla `core.museum_entries`, migraciones `20261229140000_AddMuseumEntries` y `20261229141000_AddMuseumPublishedNotification`, capability `CanReadMuseum`, vista dinámica `museum` (autenticado) y menú «Museo» en el catálogo.

## Demo = real
`api/museumDemo.ts` replica reglas y mensajes. La demo lee como Maestro (no modela el grado del Hermano).

## Pendiente (PR 3)
Fotos, álbumes y documentos históricos (ClamAV, WebP, miniaturas). Sin videos.

## Para el corte a QA/real
Suma 2 migraciones a las ya anotadas (AddInstitutionalSpaceCity, AddPlatformAccountProfiles, AddOrderMuseumAdministrationOffice). Sin cambios de Keycloak.
