# Handoff — Etiqueta «UI QA v0.N» automática en la demo (24-dic-2026)

Agente: Claude (chat «Desarrollo»). Pedido del Sponsor: la demo mostraba siempre «UI QA v0.192» aunque el SHA cambiara.

## Causa
`frontend/src/App.tsx` tenía la etiqueta escrita a mano (`'UI QA v0.192'`) y dos tests la fijaban literalmente.

## Cambio
- `.github/workflows/showcase-pages.yml`: paso «Number the showcase build» exporta `VITE_SHOWCASE_BUILD=$(git rev-list --count HEAD)` (el checkout ya usa `fetch-depth: 0`).
- `App.tsx`: `UI QA v0.${import.meta.env.VITE_SHOWCASE_BUILD || '192'}` (sin variable, por ejemplo en local, conserva 192).
- Tests `institutional-theme.test.ts` y `header-p2.test.ts` ajustados a la nueva expresión.

## Efecto
Cada publicación en Pages sube el número sola (= commits del historial de `dev`). El número será mayor que 192 porque cuenta todo el historial. El SHA junto a «DEMO ·» ya cambiaba; ahora la versión también.

## Verificación
vitest 819/819, tsc limpio, lint limpio, pytest `test_qa827_showcase_push_gate.py` 7 OK.
No toca la API real, `glmdch` ni migraciones.
