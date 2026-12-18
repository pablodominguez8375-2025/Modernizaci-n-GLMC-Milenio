# Handoff — F2/F3 ceremonias (Claude retoma #1226), 2026-12-16

Rama `claude/f2-f3-ceremonias`, desde `claude/f1-dispensa-flujo-real` (PR #1229) + merge de la cabeza de #1226 (ChatGPT `bf2fb571`, autoría conservada). La rama de ChatGPT no se tocó.

## Qué se corrigió sobre #1226
- **Motivo de observación perdido:** el auditor descarta por diseño el campo `Notes`; el motivo de la revisión de Gran Secretaría nunca se guardaba. Ahora se persiste como `CeremonyValidation` (`grand_secretariat_review`), el historial lo devuelve en `notes` y el listado del Taller expone `reviewNote`/`reviewAction`.
- **Dispensa:** ya no existe `lodge_dispensation`; el protocolo informa `dispensation.status` leyendo `AdvancementDispensationCase`.
- **Anexos:** el Taller los registra con interfaz (checklist + referencia) y el listado devuelve `annexes`/`annexesStatus`; el registro se bloquea si la solicitud está autorizada, realizada o rechazada.
- **Reenvío:** el Taller ve el motivo, corrige anexos y pulsa «Reenviar a Gran Secretaría» (`/enviar` ya admitía observada).
- **Test roto por la nueva exigencia:** `Concurrent_issuance…` emitía una Plancha de Exaltación sin anexos verificados; se siembran anexos verificados.
- Ficha de ayuda de F1 restaurada (se había perdido en el merge) con los pasos de anexos y reenvío.
- Pruebas HTTP: anexos (403/400/200), observación visible al Taller y reenvío; demo equivalente (`AdvancementRequestPanel.test.ts`).

## Paridad demo (revisión de coordinación en #1230)
- Checklist de anexos de la demo incluye `cuota_hospitalidad` (condicional, solo Santiago).
- La verificación de anexos conserva su motivo en un registro propio (el auditor descarta `Notes`).
- **Simulación declarada:** la demo simula la compuerta de envío (requisitos del Taller pendientes si el hermano lleva menos de 12 meses de membresía; la dispensa real no rechazada permite enviar). El servidor real evalúa asistencias, instrucciones y planchas con reglas versionadas; la cifra de 12 meses es solo de la demo.

## Pendiente
- Interfaz para crear el caso de dispensa (Cámara de Maestros) — solo existe la API.
- Anexos aún autodeclarados (referencia de texto, sin vínculo a documento).
- Vistos buenos de Régimen Interior, Gran Tesorería/Hospitalaria y Gran Maestría usan los flujos existentes; falta revisar su presentación en la bandeja.
- F3 (Tenida) quedó como la dejó #1226: revisar en UAT.
- Cerrar #1226 como reemplazado solo con decisión del Sponsor.
