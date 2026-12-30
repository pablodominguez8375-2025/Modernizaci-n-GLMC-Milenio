# Handoff — Renombre del repositorio (2026-12-30)

El Sponsor renombró el repositorio a **`pablodominguez8375-2025/Modernizacion-GLMC-Centenario`** (antes `Modernizaci-n-GLMC-Milenio`). El nombre antiguo redirige para git y API; la demo de Pages **ya no** responde en la URL antigua:

- Demo: https://pablodominguez8375-2025.github.io/Modernizacion-GLMC-Centenario/

## Qué cambia este PR
Workflows (`showcase-pages`, `qa-release-envelope`, `preuat-installable-package`), `scripts/ai-pr-status.sh`, `scripts/deploy-srv01-from-pages.sh`, `scripts/qa-ui/pasada-ui-qa.mjs`, README, START-HERE, AGENTS, ADR-001.

## Qué NO se cambió (a propósito)
- `infrastructure/**` (Dockerfile del Silo: su workflow `validate / rebuild` verifica la firma contra el nombre antiguo fijado en `scripts/qa`; se migra junto con ellos).
- `scripts/qa/**`, `ops/qa525/**` y `tests/**`: sus bytes están fijados por hash (tests «pinned reviewed bytes», instalador autoweb generado). Cambiarlos exige re-fijar hashes y una revisión del chat «Actualizador automático». Siguen funcionando porque GitHub redirige el nombre antiguo.
- `docs/**`, `changelog/**`: historial; los enlaces antiguos redirigen. El verificador de snapshot de estado exige el nombre antiguo.

## Pendiente (otro PR, con el chat Actualizador)
Migrar `scripts/qa/**` y `ops/qa525/**` al nombre nuevo re-fijando hashes, y `qa-current.json`/`pagesBase` (se regenera con el próximo build de Pages).

## Actualización (migración completa)
La rama `claude/migracion-nombre-completa` completa el renombre sobre #1332: `scripts/qa`, `ops/qa525`, tests, Dockerfiles del Silo y documentación pasan al nombre nuevo.
- `scripts/qa/qa525-vnext-cache.py` acepta **exactamente** el nombre antiguo y el nuevo (atestaciones firmadas antes y después del renombre); `tests/fixtures/qa525-real-dev-6eed4-signed-statement.json` conserva el nombre antiguo porque está firmado.
- Re-fijados: `PINNED_CODE` de `qa-lite-bootstrap.py`, `PREFLIGHT_SHA256` del preflight, instalador autoweb regenerado. **El chat «Actualizador» debe revisar estos bytes antes de usarlos en el host.**
- Los demás scripts de host llaman a GitHub con el nombre nuevo; el nombre antiguo sigue redirigiendo.
