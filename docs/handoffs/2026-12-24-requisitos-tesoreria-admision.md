# Requisitos de Tesorería visibles en admisión (24-dic-2026)

Regla del Sponsor: para pedir una ceremonia el Taller debe estar a plomo con el Gran Tesorero y tener pagado el derecho de ceremonia.

- Nuevo `AdmissionTreasuryRequirements.tsx`: consulta `GET /api/ceremonias/solicitudes/{id}/elegibilidad` (misma política que autorizar) y muestra sólo `gran_tesoreria` y `ceremony_right_payment`. Se ve en el expediente cuando existe la decisión `ceremony_request_created`.
- Demo: `getCeremonyEligibility` devuelve requisitos de ejemplo para solicitudes `demo-*-ceremony`.
- Ficha `requisitos-tesoreria-admision`. Sin cambios de backend ni migración.
