# Handoff 2026-12-22 — Actas de Tenida: solo archivos

Agente: Claude. Pedido del Sponsor (22-dic): el acta ya no se escribe en la plataforma; el Secretario sube archivos (PDF o Word). La Gran Secretaría ve solo el extracto; el acta completa y la plancha de trabajo son privadas del Taller.

Decisiones: retirar crear/aprobar actas escritas y el generador de extracto; las versiones ya escritas quedan en solo lectura; subir Extracto, Acta y Plancha también desde la propia Tenida (además de Secretaría › Documentos).

## Estado
En curso (reclamo).

## Qué se hizo (reemplaza el estado anterior)
- «Gestión Logial › Tenidas y actas»: se retiró «Redactar acta» y «Generar Extracto de Acta». Ahora hay «Subir extracto, acta y plancha», que abre Secretaría › Documentos con la Tenida elegida (prop `focusMeetingId` de `LodgeSecretariatPanel`). Las versiones escritas antes se ven en solo lectura.
- La subida ya existía en Secretaría › «Documentos de Tenidas, Reuniones y Consejos»: Extracto (PDF), Acta completa (PDF/Word, privada) y Plancha de trabajo (PDF/Word, con Hermano autor, privada). Gran Secretaría solo recibe el extracto remitido.
- Ficha de ayuda nueva `subir-documentos-tenida` (novedad 2026-12-22).

## Decisión importante / pendiente
- **El backend NO se tocó**: `POST/aprobar …/actas` siguen existiendo porque `AdvancementDispensationEvidenceService` (dispensa de la Cámara del Medio) exige una versión de acta aprobada (`FullMinuteId`). Mientras no exista la UI de dispensa, nada en pantalla las usa. Retirarlas del API requiere antes que la dispensa acepte el acta completa subida (`FullMinuteDocumentVersionId`).
