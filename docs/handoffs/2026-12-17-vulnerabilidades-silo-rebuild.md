# Handoff 2026-12-17/18 — Vulnerabilidades: cadena de reconstrucción de Silo QA (Issue #1155, frente 2)

Agente: Claude. PR #1238 (fusionado, `922d3f0c`) y PR de limpieza posterior tras el dictamen independiente de ChatGPT (#1155, 18-dic).

## Problema
«QA Silo supply and recovery» (`validate / rebuild`) estaba en rojo con `BLOCKED_VULNERABILITIES`: glibc (CVE-2026-136270), Go stdlib (CVE-2026-97044/47/48/49/50/53), golang.org/x/net (CVE-2026-97044/47) y pcre2 (CVE-2026-103111/86145/89161) en `silo` y `mcli`.

## Estado vigente (ruta A: se actualiza la cadena; se conserva el release del proveedor)
- `Dockerfile.qa-rebuild`: `golang:1.27.5-alpine@sha256:8a75a689dd0c842764e6df05ff6d8a06fd2c2824f3668352f747bef28e6b39fa` (hash del cuerpo del índice OCI == Docker-Content-Digest en registry-1.docker.io; manifiesto linux/amd64 `bb0124fd…`, `GOLANG_VERSION=1.27.5`, `GOTOOLCHAIN=local`); `golang.org/x/net@v0.64.0` en `silo` y `mcli`; `dnf upgrade` de glibc, glibc-common, glibc-minimal-langpack, pcre2 y pcre2-syntax (UBI baseos: glibc 2.34-290.el9_9.3).
- `rebuild-silo-candidate.py`: toolchain `go1.27.5`, stdlib esperada `v1.27.5`, `XNET_SECURITY_FLOOR = v0.64.0`, `SERVER_BINARY = 0faa744f9f6ab7b4b1a3c90abe96d45ceedcb051065f7b8bd3c6a8e00b416905` (la VEX de CVE-2026-39414 queda atada a este hash).
- Proveedor conservado por digest `pgsty/silo@sha256:aaac6bce…`; fuentes fijadas `dd905b29f45d` (silo) y `0e24a70a` (mc). El Silo que corre en QA no cambia; `infrastructure/real/` no se toca.

## Evidencia
- Construcción local reproducible (toolchain oficial go.dev, commit fuente fijado, `-trimpath -buildvcs=false`, mismos `-ldflags`): silo `0faa744f…`, mcli `f5092374…`. El mismo método, aplicado a la configuración anterior, reprodujo exactamente su pin, lo que valida el método.
- CI de #1238 (`validate / rebuild`, head `8b74544e`) reprodujo el hash; Trivy v0.76.0 dejó solo CVE-2026-39414 (minio, sin corrección, cubierto por la VEX); IAM/recuperación real PASS; `scanner_exception_applied=false`.
- `go get x/net@v0.64.0` arrastra x/crypto v0.60.0, x/sync v0.25.0, x/sys v0.50.0, x/term v0.48.0 y x/text v0.44.0 (requisitos de x/net); go-jose queda en v4.1.6.
- Pruebas offline OK: rebuild_contract, archive_contract, qa_silo_supply, qa_storage_guards, qa_glmdch_silo_candidate, provision_diagnostics, s3_supplier_gate. `test_silo_real_iam` necesita Docker: se omite localmente y pasa en CI.

## Dictamen independiente (ChatGPT, #1155, 18-dic)
Aceptados: módulos x/*, VEX atada al hash vigente, digests, limitación de Docker local. Bloqueante único: referencias a pines antiguos en comentarios e historial. Corregido en el PR de limpieza (solo comentarios y este handoff; ningún pin activo cambia). Falta nueva revisión independiente exact-head.

## Reglas
QA `glmdch` solo cambia con actualización manual y «Autorizo» del Sponsor. No tocar `main`.
