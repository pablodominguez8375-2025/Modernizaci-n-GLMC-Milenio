# Handoff · Portada de libro y encabezados editables (30-12-2026)

**Rama:** `claude/etapa-imagenes-portadas-encabezados` · **PR a `dev`** con label `agente:claude` · Pedido del Sponsor (30-12, 12:49 y 13:51).

## Qué se construyó
1. **Portada opcional del libro físico.** Se sube al dar de alta (campo «Portada (opcional)» + descripción) o desde «Editar libro» (cambiar o quitar). Se ve como icono en el listado y en el detalle; sin portada queda el icono de siempre. PNG/JPG hasta **1 MB**. Si la portada falla, el libro queda registrado y se avisa.
2. **Encabezado homologado** (`frontend/src/ModuleHeading.tsx` + `module-heading.css`) en **Biblioteca Virtual, Biblioteca física, Museo y Documentos oficiales**: franja azul institucional con título, párrafo y contador, e imagen de fondo con velo azul para legibilidad.
3. **Edición por el administrador de cada módulo** («Editar encabezado»): párrafo (hasta 400 caracteres; vacío = texto original) e imagen de fondo PNG/JPG hasta **5 MB** con descripción obligatoria. El título no cambia.

## Quién edita (servidor, `ModuleBannerEndpoints.CanEdit`)
| Módulo | Clave | Edita |
|---|---|---|
| Biblioteca Virtual / Biblioteca física | `biblioteca-virtual`, `biblioteca-fisica` | Perfil Bibliotecario (`IsLibrarianProfile`) |
| Museo | `museo` | `CanManageMuseum` |
| Documentos oficiales | `documentos-oficiales` | `CanManageGrandArchive` (Gran Archivero) |

Todo usuario autenticado **ve** los encabezados; solo los administradores los modifican. En la demo, `moduleBanners()` en `pmgmApi.ts` aplica la misma regla (Bibliotecario = `demo:librarian`; Museo y Gran Archivero por capacidades del perfil).

## Seguridad de las imágenes (`SafeImageUpload`)
Solo `image/png` e `image/jpeg` (nada de SVG/GIF), `Content-Length` obligatorio, tamaño máximo, **firma real del archivo**, **antimalware**, SHA-256, almacén documental (`IDocumentObjectStore`), auditoría de aceptación y rechazo, lectura solo autenticada (`private, max-age`), `nosniff`. La imagen anterior se elimina del almacén al reemplazarla o quitarla.

## Datos
Migración `20261230180000_AddModuleBannersAndBookCovers` (PmgmDbContext): tabla `core.module_banners` y 5 columnas **nulas** nuevas en `core.physical_books` (`Cover*`). No toca datos existentes. Sin cambios en Keycloak ni cargas de datos.

## Rutas nuevas
`GET/PUT /api/encabezados/{modulo}`, `GET/POST/DELETE /api/encabezados/{modulo}/imagen`, `GET/POST/DELETE /api/biblioteca-fisica/libros/{id}/portada`. El catálogo agrega `hasCover`, `coverVersion`, `coverAlt`.

## Ayuda
Fichas nuevas (`novelty` 2026-12-30): `biblioteca-fisica-portada`, `encabezados-bibliotecas`, `encabezado-museo`. **Pendiente:** el Gran Archivero no tiene ficha propia porque el Centro de ayuda no tiene una clave de acceso para su perfil (`HelpAccessKey`); agregarla en una etapa posterior.

## Decisiones y pendientes
- Miniatura generada en servidor **no** se hizo: la portada se limita a 1 MB y se escala por CSS (`object-fit: cover`).
- Retención del historial de préstamos parametrizable y lenguaje institucional etapas 2+ siguen pendientes (ver Estado Maestro).
- Pruebas: `ModuleBannerRulesTests` (19), `moduleBanners.test.ts`, `ModuleHeading.test.tsx`; revisión visual local en 1280 y 360 px.
