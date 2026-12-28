# Handoff 2026-12-28 — Reporte de cobro por hermano (carta horizontal)

Agente: Claude (`agente:claude`). Rama: `claude/reporte-cobro`.

## Pedido del Sponsor
Un reporte imprimible en carta horizontal, estilo «Reposiciones pendientes por hermano», para cobrar: en Hospitalaria por hermano fallecido y en Tesorería por meses adeudados.

## Cambio (solo frontend, sin migraciones)
- `debtCollectionReport.ts`: matriz hermanos × columnas, reparte en hojas (6 columnas, 12 filas), solo hermanos con deuda en esa hoja.
- `DebtCollectionReport.tsx` + `debt-report.css`: vista previa y hoja de impresión (`@page` carta horizontal, una hoja por página). `candidate-print.css` deja pasar `.debt-print-sheet`.
- Hospitalaria del Taller → pestaña «Reposiciones» → «Reporte de cobro por hermano» (columnas = fallecidos, con fecha; celdas = saldo).
- Tesorería del Taller → «Reportes» → «Reporte de cobro por hermano» (columnas = meses vencidos o del mes con saldo; cuotas futuras no se cobran). Requiere acción `print`.
- Datos: los mismos endpoints existentes; sin cambios de backend. Demo y sistema real usan el mismo componente.
- Centro de ayuda: fichas `reporte-cobro-tesoreria` y `reporte-cobro-hospitalaria` (claves de acceso `lodgeTreasury`, `lodgeHospitalaria`).
- Pruebas: `debtCollectionReport.test.ts`, `DebtCollectionReport.test.tsx`.

## Pendiente
Revisión visual del Sponsor en Pages. Corte de QA nuevo.
