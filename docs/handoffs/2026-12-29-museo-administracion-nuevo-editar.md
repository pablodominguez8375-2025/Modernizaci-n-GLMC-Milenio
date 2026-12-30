# Handoff · Museo: administración en «Nuevo contenido» y «Editar contenido» (29-12-2026)

Agente: claude · rama `claude/museo-admin-nuevo-editar` (desde `dev` a695f7eb).

## Pedido del Sponsor
Separar «Administrar» en dos tarjetas de menú: **Nuevo contenido** (con subir foto o documento, vista previa y ubicación de la foto arriba/izquierda/derecha) y **Editar contenido** (filtros por tipo/estado/público + buscador, pensando en listados muy largos).

## Qué cambia
- `MuseumAdmin.tsx` (nuevo): tarjetas «Nuevo contenido» / «Editar contenido»; editor con fotos y documentos preparados en el formulario (se suben al guardar), vista previa «Así lo verá un Hermano», ubicación de la foto principal. Editar: búsqueda (300 ms), filtros tipo/estado/público, 10 por página.
- `museumShared.tsx` (nuevo): constantes y `MuseumArticle` (misma ficha para el lector y la vista previa); el lector muestra la primera foto según la ubicación elegida y el resto como galería.
- Backend: columna `ImagePlacement` (`top|left|right`, por defecto `top`) en `museum_entries` (migración `20261229190000_AddMuseumImagePlacement`); `GET /api/museo/gestion` ahora acepta `tipo`, `estado`, `grado`, `q`, `pagina`, `tamano` y responde `{items,total,page,pageSize}` (antes devolvía hasta 500 sin filtros).
- Demo: `MuseumDemo.manage(...)` con los mismos filtros/paginación; paridad con el servidor.
- Centro de ayuda: ficha «Publicar contenido en el Museo» actualizada.

## Pruebas
Frontend vitest completo, tsc, lint; backend Museum/DemoProfileParity/Migration. Auditoría completa de la demo local (`capture-showcase-views.mjs`).

## Pendiente
Sin orden manual de fotos (la primera subida es la principal). QA/montaje real: aplicar la migración nueva.
