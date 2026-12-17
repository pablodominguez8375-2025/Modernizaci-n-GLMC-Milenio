# Handoff 2026-12-17 — El Venerable ve las solicitudes de ceremonia en curso

Agente: Claude. Rama: `claude/venerable-ve-solicitudes`.

## Alcance
- Gestión Logial (modo Venerable del panel de solicitudes de ascenso): además de los borradores por confirmar, muestra en solo lectura las solicitudes en curso del Taller (enviadas, observadas, autorizadas, rechazadas) con el motivo de la observación.
- Solo frontend; el endpoint `GET /api/ceremonias/talleres/{id}/solicitudes-ascenso` ya permite al Venerable listar.
- Demo y sistema real iguales (mismo componente).

## Pendiente / estado
Ver PR. No hay migraciones ni cambios de permisos.

## Hecho
- `AdvancementRequestPanel.tsx`: `venerableRequestList` (pendientes de confirmar primero, luego el resto en solo lectura); título «Solicitudes de ascenso del Taller»; mensaje vacío ajustado. El botón «Confirmar acuerdo del Taller» sigue solo en borradores sin confirmar.
- Ficha de ayuda `solicitar-ceremonia-ascenso` actualizada (sin `novelty`: no es función nueva).
- Prueba nueva en `AdvancementRequestPanel.test.ts`.
- Verificado: tsc OK, vitest (panel + ayuda) 20/20, lint solo avisos previos.

## Pendiente
CI exact-head y «fusiona #1232» del Sponsor. Luego pasar al Actualizador (solo frontend, sin migraciones).
