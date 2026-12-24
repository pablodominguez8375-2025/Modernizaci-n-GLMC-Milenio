# Handoff — Revisión por departamento, fase 2: avisos (24-dic-2026)

Agente: Claude (chat «Desarrollo»). Decisión del Sponsor: el destinatario es el hermano que tiene el cargo; aviso por correo + aviso interno.

## Cambio
- `CeremonyDepartmentNotices`: resuelve cargo vigente (`OfficeAssignment`) → miembro → correo de la ficha (`Person.Email`) y cuenta enlazada (`core.member_identity_links`). Canal interno si hay cuenta; correo si hay correo; si no hay ninguno se omite.
- Plantillas nuevas (migración `20261224190000`, contexto Notifications): `ceremony.department.review_requested` y `ceremony.department.returned`.
- Cuándo avisa:
  - Aumento de Salario / Exaltación enviados a revisión (`POST /solicitudes/{id}/enviar`, incluye reenvío): avisa a Régimen Interior, Gran Tesorero, Gran Hospitalario y Gran Maestro.
  - Corrección/rechazo de Tesorería u Hospitalaria: avisa al Venerable Maestro y al Secretario del Taller con el motivo.
- Best-effort: si fallan los avisos se registra una advertencia y la decisión/envío ya guardado se mantiene. La respuesta agrega `noticesCreated`.
- Tests: unitarios (`CeremonyDepartmentNoticesTests`) e integración ampliada (`CeremonyDepartmentReviewHttpTests`: aviso interno + correo al Venerable).

## Pendiente
- Aviso de «solicitud enviada» también para Iniciación y Afiliación/Incorporación (otros puntos de entrada: CandidateWorkflowEndpoints, Admission).
- Fase 3: bandeja por departamento, descarga de anexos, paridad demo, ficha de ayuda; luego decisión obligatoria.
- Los oficios de Régimen Interior/Gran Maestro se asumen con códigos `regimen_interior` y `gran_maestro` en `OfficeAssignment`.
