# Pantalla del Máster y Gran Secretaría para insinuados (31-dic-2026)
Continúa `2026-12-31-master-edita-fichas-insinuados.md` y `2026-12-31-corregir-inicio-publicacion-insinuado.md` (reúne ambos PR #1353 y #1354).
- Máster: pestañas «Fichas de insinuados» (edición de la ficha, `CandidateWorkshopIntakePage`) y «Publicación y plazos» (bandeja de revisión sin aprobar ni rechazar). `MasterCandidatesPage.tsx`; no ve el «Circuito de Iniciación».
- Gran Secretaría y Máster: sección «Corregir inicio de la publicación» (fecha + motivo) en la ficha; llama a `PUT /api/insinuados/solicitudes/{id}/publicacion/inicio`.
- Servidor: el Máster también lee el listado de Talleres, la bandeja de insinuados, la bandeja de revisión y el flujo (solo lectura).
- Sin migraciones. Sin cambios en la demostración (el Máster no es un perfil de demostración).
