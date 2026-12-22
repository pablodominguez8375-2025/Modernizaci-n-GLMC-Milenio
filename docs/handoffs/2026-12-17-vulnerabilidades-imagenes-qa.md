# Vulnerabilidades — imágenes que corren en QA (frente 3 de #1155)

Fecha: 2026-12-17. Escáner: Trivy v0.76.0 (sha256 e24b1c51…, igual que `verify-silo-supply.py`), base de vulnerabilidades del 17-dic, `--image-src remote`, severidad HIGH/CRITICAL. Base de código: dev@77ebfd8c. No se tocó `main`, `glmdch` ni `infrastructure/real/`. Las imágenes llegan a QA solo por actualización manual con «Autorizo».

| Imagen (compose srv01) | HIGH/CRIT | Con corrección | Acción |
|---|---|---|---|
| API: `mcr.microsoft.com/dotnet/aspnet:10.0` (Ubuntu 24.04) | 0 | — | ninguna |
| Web: `nginx:stable-alpine` (Alpine 3.24.4) | 6 (busybox, busybox-binsh, ssl_client: CVE-2026-140044 → r32, CVE-2026-38754 → r33) | todas | **Corregido en este PR**: `RUN apk upgrade --no-cache` en `frontend/Dockerfile` |
| ClamAV: `clamav/clamav:1.4` (Alpine 3.25.0) | 0 | — | ninguna |
| Keycloak: `quay.io/keycloak/keycloak:26.7.3` (UBI 9.8) | 31 (5 CRITICAL: ca-certificates, netty-handler, openjdk-21, bouncycastle 1.84, freemarker 2.3.32; HIGH: jackson, guava, glibc, pcre2, sqlite-libs, openjdk…) | 30 de 31 | **Subir a 26.8.3**: queda 1 hallazgo (openjdk, CVE-2026-91403, sin corrección publicada). 26.7.4 NO sirve (sigue con 31). Es cambio de versión menor: requiere probar realm/temas y el proveedor de claves en un entorno de prueba antes de QA/real. Lo ejecuta el chat Actualizador; no se cambia aquí `infrastructure/` sin su coordinación |
| Postgres: `postgres:17` (Debian 13.8) | 105 (2 CRITICAL: libxml2 sin corrección, stdlib Go 1.24.6 de `gosu`) | la mayoría **sin corrección** (util-linux, gnupg, perl, sqlite, krb5…) | **Cambiar a `postgres:17-alpine`** (mismo motor 17): quedan 31, todos de `stdlib` Go 1.24.6 del binario `gosu` del entrypoint, con corrección upstream pendiente; ninguno de paquetes del sistema. Requiere probar migración de datos en entorno de prueba (misma versión mayor, pero cambia libc/locale: reindexar si se usan collations glibc → riesgo real; evaluar antes) |
| Silo actual: `pgsty/silo@sha256:aaac6bce…` | 36 | glibc, pcre2, x/net, stdlib Go, go-jose, klauspost/compress; solo minio CVE-2026-39414 sin corrección (VEX) | Frente 2 (#1238) reconstruye con Go 1.27.5, x/net 0.64.0, glibc/pcre2 corregidos |

## Riesgo y priorización
- Explotabilidad: Postgres, ClamAV y Silo no se exponen a Internet (red interna del compose). Keycloak y nginx sí están detrás del proxy: prioridad Keycloak > web.
- No se usaron excepciones ni VEX nuevos en este frente.

## Propuestas (requieren decisión del Sponsor)
1. Keycloak 26.7.3 → 26.8.3 (recomendado antes del servidor real si hay tiempo de probar; si no, justo después del go-live).
2. Postgres: **no** cambiar de Debian a Alpine antes del go-live sin ensayo de datos (collations). Alternativa: mantener `postgres:17` y reconstruir cuando Debian publique las correcciones; controlar en el escaneo semanal.
3. Subir las bases por digest (`@sha256:`) tras escanear, para que el escaneo y lo que corre sean lo mismo.
