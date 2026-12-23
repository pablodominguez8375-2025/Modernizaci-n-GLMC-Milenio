# Handoff — Plancha de Autorización en PDF firmado (22-dic-2026)

Agente: claude. Encargo del Sponsor: Gran Secretaría emite un documento firmado en PDF que autoriza la ceremonia; debe poder subirlo y adjuntarlo, en lugar de que el sistema lo genere.

## Qué cambia
- Backend: `POST /api/gran-secretaria/ceremonias/{id}/autorizacion-firmada` (multipart `file` + `spaceReservationId` opcional). Mismas verificaciones que la emisión anterior (ceremonia Authorized, evento `ceremony.authorization.approved`, anexos del protocolo, una sola vigente) + PDF real (firma `%PDF`), máx. 15 MB, antimalware (ClamAV) y SHA-256; objeto en el almacén documental (`secretariat-signed/...`). Se guarda como `SecretariatDocument` (Plancha / CeremonyAuthorization) con columnas nuevas `FileObjectKey/FileName/FileContentType/FileSizeBytes/FileSha256` (migración `20261222230000`).
- `GET /api/gran-secretaria/documentos/{id}/archivo`: descarga solo para Gran Secretaría/Gran Logia admin y la Secretaría del Taller dueño de la ceremonia; auditoría `grand_secretariat.signed_document.downloaded`. Otros Talleres: 403.
- La lista de autorizaciones del Taller incluye `hasFile`; en Documentos de Tenidas aparece «Descargar Plancha firmada (PDF)».
- Frontend: la bandeja de Gran Secretaría reemplaza «Emitir Plancha» por «Subir Plancha firmada (PDF)». Demo con la misma conducta. Ficha `plancha-autorizacion-pdf-firmado`.
- Auditoría de subida: `grand_secretariat.ceremony_authorization.issued` con `signedPdf=true` y hash.

## Pendiente / límites
- El endpoint antiguo `POST .../autorizacion` (texto generado) sigue en la API pero ninguna pantalla lo usa; retirarlo requiere decisión del Sponsor.
- El PDF no se verifica criptográficamente (firma electrónica): solo se valida que sea PDF sano.
- Aplica a todos los tipos de ceremonia que hoy usan la Plancha (incluida iniciación si figura en la bandeja).
