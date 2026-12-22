# Handoff 2026-12-17 — Vulnerabilidades: dependencias de desarrollo del frontend (Issue #1155, frente 1)

Agente: Claude. Rama: `claude/vuln-frontend-devdeps`.

## Alcance
vite >= 8.2.5, vitest y @vitest/mocker >= 4.1.12, source-map-js >= 1.2.2. Verificar `npm audit` completo sin altas ni críticas, build, pruebas y paridad de la demo. Proponer auditoría de devDependencies en el CI.
No llegan a la web publicada (archivos estáticos). Sin migraciones.

## Estado
Ver PR.

## Hecho
- `vite` ~8.2.6 (8.2.5 no existe en npm; 8.2.6 es el siguiente), `vitest` ^4.1.12 (arrastra `@vitest/mocker` 4.1.12), `source-map-js` 1.3.0 (vía postcss). El lockfile también movió rolldown/oxc, dependencias internas de vite.
- `npm audit` completo (con dev): 0 vulnerabilidades (antes: 1 crítica, 1 alta, 2 moderadas).
- CI: nuevo paso «Audit all npm dependencies including development tools» (`--audit-level=critical`) tras la auditoría de producción.
- Verificado local: tsc OK, vitest 168 archivos / 792 pruebas, build OK, lint solo avisos previos, `DemoProfileParityTests` OK.
- Nota: el lockfile se regeneró con npm 11 (el CI usa Node 24); npm 10.9 falla con un error interno al resolver peers de vitest.

## Pendiente
CI exact-head y «fusiona #1237» del Sponsor. No llega a la web publicada ni a QA (solo herramientas de desarrollo).
