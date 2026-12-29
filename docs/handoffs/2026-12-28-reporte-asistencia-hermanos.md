# Handoff 2026-12-28 — Reporte de asistencia a Tenidas por hermano (carta horizontal)

Agente: Claude (`agente:claude`). Rama: `claude/reporte-asistencia`.

## Pedido del Sponsor
«Reporte detallado que muestre hermano y su asistencia» para la Secretaría del Taller (antes solo existía el resumen de la última Tenida y el detalle por Tenida).

## Cambio (solo frontend, sin migraciones ni cambios de permisos)
- `attendanceReport.ts`: matriz hermanos × Tenidas, estadística por hermano (presentes, justificadas, ausentes, %) y reparto en hojas (10 Tenidas por hoja, 16 hermanos por hoja; los totales del período se repiten en cada hoja).
- `AttendanceReport.tsx`: vista previa y hoja de impresión (reutiliza `debt-report.css`, carta horizontal, una hoja por página).
- `AttendanceReportPanel.tsx` (lazy): elige el período (por defecto 1 de enero a hoy), lee `getAttendance` de cada Tenida realizada o cerrada (máximo las últimas 40) y arma el reporte. Visitantes excluidos.
- `LodgeManagementPage.tsx`: agrega la tarjeta/pestaña propia **«Asistencia por hermano»** en la mesa de trabajo de la Secretaría del Taller (`tab 'asistencia'`), solo con permiso de Secretaría (`canReadSecretariat`). Se monta solo al abrirla (no lee asistencia en las otras pestañas). Ubicación pedida por el Sponsor el 28-12 ~21:57: menú nuevo, no dentro de Resumen ni de Tenidas y actas.
- Ficha del Centro de ayuda `reporte-asistencia-hermanos` (novedad 2026-12-28).

## Ampliación (pedido del Sponsor: «por fecha de corte o hermano»)
- Filtros del panel: «Desde», «Hasta (fecha de corte)» y «Hermano» (todos o uno).
- Con un hermano elegido sale su **detalle**: una línea por Tenida (fecha, tipo, grado, Presente/Justificado/Ausente/Sin registro) más sus totales y porcentaje (`AttendanceDetailPages`, `buildMemberDetail`).

## Segunda ampliación (maqueta aprobada por el Sponsor: «Resumen de asistencia obligatoria»)
- Formato por defecto: tabla **Hermano · Grado · Tenidas obligatorias · Presentes · Excusas · Ausentes · % asistencia real** (porcentaje con hasta 2 decimales, formato chileno). «Detalle por Tenida» conserva la matriz hermanos × Tenidas.
- Período: Año en curso / Año anterior / Personalizado; «Hasta» es la fecha de corte.
- Obligación: una Tenida de «todos los grados» obliga a todos; una de grado obliga a ese grado y a los superiores. El grado del hermano se toma a la fecha de corte (`getMemberOptions` por grado con `asOf`); solo van hermanos con grado a esa fecha. Si esa consulta falla, se listan todos sin grado y todas las Tenidas obligan.
- % real = presentes ÷ obligatorias (las excusas no suman); sin obligatorias = 0 % y no entra al promedio.

## Reglas del reporte
- Porcentaje = presentes ÷ Tenidas obligatorias del período (ver segunda ampliación). «Sin registro» cuenta como ausente. Justificadas se muestran aparte (no suman al porcentaje).
- La demo usa la misma pantalla con la asistencia de su Tenida de ejemplo.

## Pruebas
`attendanceReport.test.tsx` (estadística, orden, paginación, hoja impresa). Sin cambios de backend.
