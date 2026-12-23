# Afiliación e incorporación: Formulario de Solicitud de Ceremonias como evidencia (2026-12-23)

Agente: Claude (chat Desarrollo). Continúa `2026-12-23-retiro-cartas-adjuntas.md` (#1260).

## Proceso confirmado por el Sponsor (23-12-2026 19:44 CLT)
1. El Hermano escribe una carta al Taller pidiendo afiliarse o incorporarse; con ella comienza la solicitud.
2. La solicitud de ceremonia de afiliación o incorporación lleva además el **Formulario de Solicitud de Ceremonias 2026** (dirigido a la Gran Secretaría), también adjunto.
3. Aprobada la solicitud, la Gran Secretaría emite la Plancha de Autorización.
4. Realizado el juramento de afiliación, se informa la fecha y el proceso se cierra (`POST /api/admisiones/expedientes/{id}/materializar`, ya existente).

Fuente oficial: carpeta Drive «Documentos Oficiales de la Orden» (Protocolo 2026 de insinuaciones, afiliaciones y solicitudes de ceremonias; Reglamento General art. 2.1–2.6; Decreto 1759 con derechos distintos para afiliación e incorporación; Memoria 2026 tablas 5 y 6 separadas). La incorporación es una afiliación de quien viene de otra Obediencia, pero el sistema mantiene dos tipos.

## Cambio
- Nuevo tipo de evidencia `ceremony_request_form` (`AdmissionWorkflowCodes.EvidenceType.CeremonyRequestForm`) y requisito `AdmissionCodes.Requirement.CeremonyRequestForm`.
- `AdmissionEligibilityInput.CeremonyRequestFormAttached` (al final, por defecto false). Obligatorio en afiliación e incorporación; cuenta solo la evidencia aprobada por la revisión documental.
- Frontend: opciones «Carta de solicitud del Hermano al Taller» y «Formulario de Solicitud de Ceremonias 2026» en la evidencia del expediente; demo con el mismo requisito; ficha `carta-solicitud-afiliacion` reescrita (tres documentos y cierre).
- Sin migración.

## Efecto
Los expedientes abiertos sin el formulario aparecen «no cumple» hasta que la Secretaría lo suba y Gran Secretaría lo revise. Avisar a las Secretarías antes de llevarlo a QA.

## Pruebas
`AdmissionEligibilityPolicyTests` (nuevo caso `Missing_ceremony_request_form_blocks_both_admission_types`), `AdmissionResidualEligibilityTests`, `AdmissionMaterializationHttpTests` (evidencia del formulario). Frontend: tsc, vitest `src/help src/api`.

## Abierto
- La Carta de Retiro Voluntario sigue solo en PDF con verificación de firma de puño y letra (Protocolo 2026).
- La pantalla del «juramento» no existe con ese nombre: la fecha se informa en `materializar` (requiere Tenida cerrada con acta, extracto y Plancha vinculados).
