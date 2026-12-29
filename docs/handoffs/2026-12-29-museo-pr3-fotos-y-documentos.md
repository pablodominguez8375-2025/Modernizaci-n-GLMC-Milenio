# Handoff · Museo PR 3 de 3 — fotografías, galerías y documentos históricos

Agente: Claude (chat «Desarrollo»). Rama `claude/museo-fotos-documentos`. Continúa #1310 (perfil) y #1311 (texto).

## Qué entrega
- Tipo de contenido **Galería** (pestaña «Galerías») y archivos para cualquier contenido: **fotografías PNG/JPG (≤ 5 MiB)** y **documentos escaneados PDF (≤ 25 MiB)**, hasta 40 por contenido.
- Cada pieza lleva **título, historia/comentario y crédito** escritos por Administración de Museo. Solo lectura para los Hermanos; sin videos ni comentarios.
- Seguridad: tipo declarado + firma real + ClamAV (mismo patrón que las portadas de la Biblioteca), almacén documental S3 (`museum/{entrada}/{guid}`), lectura autenticada con la misma regla del contenido (publicado + grado); nunca pública. Auditoría `museo.archivo.*`.
- Endpoints `/api/museo/{id}/archivos` (GET/POST), `/api/museo/archivos/{fileId}` (GET/PUT/DELETE). Migración `20261229160000_AddMuseumFiles`.
- Frontend: cliente bajo demanda `api/museumFiles.ts` (vía `documentApi.museumFiles()`), visor de imágenes autenticado y apertura de PDF; demo = real con archivos en memoria.

## Decisiones/limitaciones
- **Sin conversión a WebP ni miniaturas**: la plataforma no tiene procesador de imágenes; se sirve el original (límite 5 MiB). Es una mejora posible a futuro.
- La demo guarda los archivos en memoria (se pierden al recargar).

## Para el corte a QA/real
Suma la migración `AddMuseumFiles` (6 pendientes desde `1773f6a3`). El almacén documental (S3/ClamAV) ya existe en el servidor.
