# Handoff 2026-12-22 — Biblioteca: botón «Ver» (PDF) y portada personalizada

Agente: Claude. Pedido del Sponsor (22-dic): (1) visualizar los PDF de la Biblioteca sin descargarlos; (2) portada personalizada en TODAS las categorías; un solo PR (#1248).

## Qué cambia
**«Ver» (solo PDF)**
- Botón «Ver» en cada tarjeta cuyo archivo es PDF. Abre un visor en pantalla (iframe con el PDF en un `blob:`), con «Descargar», «Abrir en otra pestaña» y «Cerrar». Word/Excel/PowerPoint siguen solo con «Descargar».
- Sin cambios de backend: usa el mismo endpoint y los mismos permisos/auditoría que «Descargar» (`GET /api/biblioteca/{id}/contenido`). Nada cambia en grado ni acceso.
- Algunos celulares no muestran PDF dentro de un iframe: el visor lo avisa y ofrece «Abrir en otra pestaña»/«Descargar».

**Portada personalizada (todas las categorías)**
- Backend: `LibraryCoverEndpoints.cs` — `GET/PUT/DELETE /api/biblioteca/{documentId}/portada`. Imagen PNG o JPG, máx. 2 MB; se valida tipo declarado + firma real, análisis antimalware (ClamAV) y huella SHA-256; se guarda en el almacén documental (`library-covers/{documentId}/{guid}`), se borra la anterior al reemplazar y todo queda en auditoría (`library.cover.set|removed|signature_rejected|malware_rejected`).
- Quién edita (`LibraryMagazineMetadataAuthorization.CanEditCover`): el Bibliotecario (perfil propio, con la restricción dinámica de la vista Biblioteca) en TODAS las categorías; Comunicaciones solo en Revista y Boletín que le pertenecen. Grants de colaborador NO la otorgan. Documentos retirados no.
- Quién lee: igual que el documento (publicado + grado, o editor autorizado). Nunca pública; se pide con token y se muestra como `blob:`. `Cache-Control: private, no-store`, `nosniff`.
- Datos: migración `20261222120000_AddLibraryDocumentCover` (4 columnas nullable en `core.institutional_documents`: `CoverObjectKey`, `CoverContentType`, `CoverSha256`, `CoverUpdatedAtUtc`). Lo histórico queda sin portada (ícono de categoría).
- Catálogo: `LibraryCatalogItemDto.HasCover` (nuevo campo al final del registro).
- UI: la tarjeta muestra la imagen como portada (con la etiqueta de categoría encima); si no hay o falla, el ícono de siempre. Editores ven «Elegir/Cambiar portada» y «Quitar portada» en la tarjeta publicada.

**Demo = sistema real:** misma pantalla en Pages. La demo trae portadas de ejemplo (SVG) en `demo-magazine-3` y `demo-book-1`, «Ver» muestra un PDF de ejemplo y el Bibliotecario/Comunicaciones demo pueden cambiar/quitar portadas (en memoria). Los medios de ejemplo están en `api/libraryDemoMedia.ts`, cargados bajo demanda (presupuesto de carga inicial subido 0,3 KB).

**Centro de ayuda:** ficha `biblioteca` reescrita (Ver, Descargar, portada) con `novelty: 2026-12-22`.

## Archivos
Backend: `Modules/DocumentManagement/LibraryCoverEndpoints.cs` (nuevo), `LibraryMagazineMetadataAuthorization.cs`, `LibraryCatalogEndpoints.cs`, `DocumentContentEndpoints.cs` (`CanReadPublishedDocument` pasa a `internal`), `Entities/DocumentManagementEntities.cs`, `Data/DocumentManagementDbContext.cs`, `Migrations/20261222120000_AddLibraryDocumentCover.cs`, `Program.cs`, `tests/.../Integration/LibraryCoverHttpTests.cs` (nuevo, agregado a `.github/backend-integration-shards.json` shard a).
Frontend: `LibraryCardParts.tsx` (nuevo), `LibraryPage.tsx`, `api/documentApi.ts`, `api/libraryDemoMedia.ts` (nuevo), `documents.css`, `help/helpGuides.ts`, `LibraryViewerAndCover.test.tsx` (nuevo), `initial-load-budget.test.ts`.

## Pruebas
Local: tsc OK; vitest 171 archivos / 807 pruebas; lint sin advertencias nuevas; backend 2101 unitarias OK; integración con PostgreSQL local: `LibraryCoverHttpTests` + Library/WorkPaper/DocumentManagement/Communications (115) OK. CI del PR debe confirmarlo.

## Límites y pendientes
- La portada se elige desde la tarjeta de una publicación ya publicada; no hay selector de portada en el formulario de carga de borradores (mejora futura si el Sponsor lo pide).
- No se extrae la portada de la primera página del PDF (decisión: manual).
- QA: llega con la próxima actualización manual (hay migración: la API la aplica al iniciar). Requiere «Autorizo» en el chat Actualizador. En QA, verificar con Bibliotecario: subir/cambiar/quitar portada y «Ver» un PDF; con un Hermano: ve la portada solo si puede leer la publicación.
