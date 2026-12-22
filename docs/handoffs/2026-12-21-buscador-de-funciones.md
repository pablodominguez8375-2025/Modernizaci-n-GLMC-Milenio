# Handoff 2026-12-21 — Buscador de funciones en la barra superior

Agente: Claude. Pedido del Sponsor (21-dic): «poner un buscador de funciones para los usuarios, así cualquier usuario puede buscar la función que necesita».

## Hallazgo
Ya existía un buscador global (`GlobalSearch.tsx`, Ctrl K) que encuentra módulos (menús) y lleva a «Fichas de miembros». No encontraba FUNCIONES dentro de un módulo («cómo crear un usuario», «marcar un aviso»).

## Cambio
- `guideSearch.ts` (nuevo): convierte las guías del Centro de ayuda que la persona puede usar (`visibleGuides`, misma regla por cargo) en resultados del buscador, con sección «Ayuda · <tema>».
- `App.tsx`: pasa módulos + guías al buscador; al elegir una guía abre el Centro de ayuda directamente en ese paso a paso (`HelpCenterPage` recibe `initialGuideId`; se remonta con `key` para poder reabrir).
- `GlobalSearch.tsx`: placeholder «Buscar módulo, función o hermano» y mensaje de «sin resultados» con ejemplo.
- Ficha `buscar` actualizada y marcada `novelty: 2026-12-21`.
- Sin cambios de API, permisos ni menús: paridad demo/real intacta. Una persona nunca ve guías de cargos que no tiene.

## Pruebas
`guideSearch.test.ts` (4 casos: encuentra la función con acceso, no la muestra sin acceso, sin tildes/mayúsculas y abre la guía elegida, sección del tema). tsc OK; vitest 796 OK.

## Pendiente / límites
- En celular (≤720 px) el buscador de la barra superior está oculto por falta de espacio (`header-p2.css`). Decisión del Sponsor: poner el buscador dentro del «Menú» en el celular.
- Las guías cubren las funciones que ya tienen ficha; el buscador mejora a medida que se agregan fichas.
