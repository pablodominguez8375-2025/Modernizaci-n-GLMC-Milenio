# Handoff 2026-12-22 — Silo del servidor real: parche de glibc (CVE-2026-146838)

Agente: Claude. Pedido: el Actualizador avisó que «Escanear Silo del servidor real (Trivy)» falla (glibc y minio). El Sponsor eligió «Parchar la imagen».

## Hallazgos
- glibc / glibc-common / glibc-minimal-langpack 2.34-290.el9_9.2: CVE-2026-146838 (HIGH, corrección 2.34-290.el9_9.3). Red Hat: desbordamiento en conversión multibyte (CP1255, solo locale yi_US), atacante local, complejidad alta. Riesgo práctico bajo, pero la puerta del e2e falla ante cualquier HIGH/CRITICAL con corrección.
- minio CVE-2026-39414 (s3select): ya conocido y documentado; sin FixedVersion en Trivy (pseudo-versión del fork). El ledger del fork lo declara corregido en commits de abril/junio, anteriores al commit de RELEASE.2026-12-16 (diciembre); la aplicación no usa S3 Select. No bloquea (el e2e solo falla con corrección disponible).
- El proveedor NO ha publicado imagen más nueva que RELEASE.2026-12-16 (latest = e4c99e23…).

## Cambio (PR #1250)
- `infrastructure/real/silo/Dockerfile` (nuevo): parte de la imagen del proveedor por digest (`e4c99e23…`, RELEASE.2026-12-16) y actualiza SOLO `glibc`, `glibc-common` y `glibc-minimal-langpack` desde los repositorios UBI sobre su rootfs (misma técnica que `infrastructure/silo/Dockerfile.qa-rebuild`). Conserva ENV/ENTRYPOINT/CMD/VOLUME/EXPOSE del proveedor (verificados contra su config en Docker Hub) y registra la versión final en `/licenses/real-runtime-glibc.txt`. El binario `silo` y `mcli` del proveedor no se tocan.
- `docker-compose.real.yml`: `minio` y `minio-init` usan `centenario-real-silo:glibc-corregido`; `minio` lo construye (`build.context: ./silo`).
- `scripts/real/instalar.sh`: ya no hace `pull` de Silo; lo construye junto con `migrator web` (la VM ya necesita internet para pull/build).
- e2e `Escanear Silo del servidor real`: ahora construye esa imagen y la escanea con Trivy (falla con HIGH/CRITICAL con corrección; exige que el compose no use la imagen del proveedor sin parche).
- `tests/test_real_installer.py`: prueba que el compose usa la imagen parchada y que el Dockerfile parte de un digest del proveedor.
- `docs/installation/SERVIDOR-REAL.md`: fila Silo actualizada.

## Notas
- Los repositorios UBI cambian con el tiempo; la versión de glibc queda registrada en la imagen y en el log del e2e. Reconstruir más adelante puede traer una versión más nueva (esperado).
- Cuando el proveedor publique una imagen con glibc corregido: volver a fijar su digest en el compose y borrar `infrastructure/real/silo/`.
- minio CVE-2026-39414 se mantiene como riesgo aceptado ya documentado (sin corrección según Trivy; el ledger del fork lo da por corregido en commits anteriores al release; la app no usa S3 Select). No bloquea el e2e.
- Si la VM real ya está instalada con la imagen anterior, la próxima ejecución de `instalar.sh` la reconstruye y recrea `minio` (el volumen `silo_data` se conserva). Hacerlo antes de cargar datos reales es lo más simple.
