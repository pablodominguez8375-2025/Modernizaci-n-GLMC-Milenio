# Handoff 2026-12-17 — Vulnerabilidades: cadena de reconstrucción de Silo QA (Issue #1155, frente 2)

Agente: Claude. Rama: `claude/vuln-silo-rebuild`. Base `dev@77ebfd8c`.

## Problema
«QA Silo supply and recovery» (`validate / rebuild`) en rojo con `BLOCKED_VULNERABILITIES`: glibc 2.34-275 (CVE-2026-136270), Go stdlib 1.27.4 (CVE-2026-97044/47/48/49/50/53) y golang.org/x/net v0.62.0 en `silo` y `mcli`.

## Alcance
Actualizar `infrastructure/silo/Dockerfile.qa-rebuild`, `scripts/qa/rebuild-silo-candidate.py`, `scripts/qa/verify-silo-supply.py` si aplica, `tests/test_silo_rebuild_contract.py`, `tests/test_qa_silo_supply.py` y el VEX: Go >= 1.27.5, x/net >= 0.64.0, glibc >= 2.34-290. Sin excepciones del escáner no justificadas. No toca `main`, `glmdch` ni `infrastructure/real/`.

## Estado
Ver PR.

## Hecho (ruta A: actualizar la cadena; no se cambia de release del proveedor)
- `Dockerfile.qa-rebuild`: `golang:1.27.5-alpine@sha256:8a75a689dd0c842764e6df05ff6d8a06fd2c2824f3668352f747bef28e6b39fa` (índice OCI; hash del cuerpo == Docker-Content-Digest en registry-1.docker.io, 2026-12-17; manifiesto linux/amd64 `bb0124fd…`, config `GOLANG_VERSION=1.27.5`, `GOTOOLCHAIN=local`); `go1.27.5`; `golang.org/x/net@v0.64.0` en `silo` y `mcli`; `dnf upgrade` de `glibc glibc-common glibc-minimal-langpack pcre2 pcre2-syntax` (el repositorio UBI publica glibc 2.34-290.el9_9.3, mayor que la corregida 2.34-290.el9_9.2).
- `rebuild-silo-candidate.py`: toolchain `go1.27.5`, stdlib esperada `v1.27.5`, `XNET_SECURITY_FLOOR = v0.64.0`, `SERVER_BINARY = 0faa744f9f6ab7b4b1a3c90abe96d45ceedcb051065f7b8bd3c6a8e00b416905`.
- Pruebas de contrato actualizadas. Locales: rebuild_contract 18, archive_contract 6, qa_silo_supply 16, qa_storage_guards 13, qa_glmdch_silo_candidate 5, provision_diagnostics 7, s3_supplier_gate 13: todas OK. `test_silo_real_iam` necesita daemon Docker (no disponible aquí) y falla igual en dev sin estos cambios.

## Cómo se obtuvo el hash nuevo (para la revisión independiente)
Construcción local reproducible con el toolchain oficial (go.dev) y el commit fuente fijado `dd905b29f45d`, mismas banderas (`-trimpath -buildvcs=false -tags=kqueue`, mismos `-ldflags`). Control: con go1.27.4 + x/net v0.62.0 el mismo método reproduce EXACTAMENTE el pin anterior `ff5046da…`. Con go1.27.5 + x/net v0.64.0: silo `0faa744f…`, mcli `f5092374…`.
`go get x/net@v0.64.0` arrastra además x/crypto 0.58.0→0.60.0, x/sync 0.24.0→0.25.0, x/sys 0.49.0→0.50.0, x/term 0.47.0→0.48.0 y x/text 0.43.0→0.44.0 (requisitos de x/net); go-jose sigue en v4.1.6. A diferencia de la revisión del 06-nov («solo x/net cambia»), esta vez cambian estos cinco módulos x/*; el CI debe reproducir el hash y la revisión debe aceptarlos.

## Pendiente
CI exact-head de «QA Silo supply and recovery» (debe dejar de bloquear; solo debe quedar el CVE-2026-39414 cubierto por el VEX), revisión cruzada (ChatGPT) del hash y de los módulos x/*, «fusiona #1238» del Sponsor. QA `glmdch` no se toca; el Silo de QA solo cambia con actualización manual y «Autorizo».
