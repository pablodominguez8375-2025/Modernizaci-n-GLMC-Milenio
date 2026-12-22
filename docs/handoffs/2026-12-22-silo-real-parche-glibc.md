# Handoff 2026-12-22 — Silo del servidor real: parche de glibc (CVE-2026-146838)

Agente: Claude. Pedido: el Actualizador avisó que «Escanear Silo del servidor real (Trivy)» falla (glibc y minio). El Sponsor eligió «Parchar la imagen».

## Hallazgos
- glibc / glibc-common / glibc-minimal-langpack 2.34-290.el9_9.2: CVE-2026-146838 (HIGH, corrección 2.34-290.el9_9.3). Red Hat: desbordamiento en conversión multibyte (CP1255, solo locale yi_US), atacante local, complejidad alta. Riesgo práctico bajo, pero la puerta del e2e falla ante cualquier HIGH/CRITICAL con corrección.
- minio CVE-2026-39414 (s3select): ya conocido y documentado; sin FixedVersion en Trivy (pseudo-versión del fork). El ledger del fork lo declara corregido en commits de abril/junio, anteriores al commit de RELEASE.2026-12-16 (diciembre); la aplicación no usa S3 Select. No bloquea (el e2e solo falla con corrección disponible).
- El proveedor NO ha publicado imagen más nueva que RELEASE.2026-12-16 (latest = e4c99e23…).

## Cambio
En curso (reclamo). Se completa al terminar.
