# Handoff 2026-12-17 — Vulnerabilidades: dependencias de desarrollo del frontend (Issue #1155, frente 1)

Agente: Claude. Rama: `claude/vuln-frontend-devdeps`.

## Alcance
vite >= 8.2.5, vitest y @vitest/mocker >= 4.1.12, source-map-js >= 1.2.2. Verificar `npm audit` completo sin altas ni críticas, build, pruebas y paridad de la demo. Proponer auditoría de devDependencies en el CI.
No llegan a la web publicada (archivos estáticos). Sin migraciones.

## Estado
Ver PR.
