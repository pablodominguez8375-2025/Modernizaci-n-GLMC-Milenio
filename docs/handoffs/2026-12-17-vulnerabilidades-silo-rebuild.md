# Handoff 2026-12-17 — Vulnerabilidades: cadena de reconstrucción de Silo QA (Issue #1155, frente 2)

Agente: Claude. Rama: `claude/vuln-silo-rebuild`. Base `dev@77ebfd8c`.

## Problema
«QA Silo supply and recovery» (`validate / rebuild`) en rojo con `BLOCKED_VULNERABILITIES`: glibc 2.34-275 (CVE-2026-136270), Go stdlib 1.27.4 (CVE-2026-97044/47/48/49/50/53) y golang.org/x/net v0.62.0 en `silo` y `mcli`.

## Alcance
Actualizar `infrastructure/silo/Dockerfile.qa-rebuild`, `scripts/qa/rebuild-silo-candidate.py`, `scripts/qa/verify-silo-supply.py` si aplica, `tests/test_silo_rebuild_contract.py`, `tests/test_qa_silo_supply.py` y el VEX: Go >= 1.27.5, x/net >= 0.64.0, glibc >= 2.34-290. Sin excepciones del escáner no justificadas. No toca `main`, `glmdch` ni `infrastructure/real/`.

## Estado
Ver PR.
