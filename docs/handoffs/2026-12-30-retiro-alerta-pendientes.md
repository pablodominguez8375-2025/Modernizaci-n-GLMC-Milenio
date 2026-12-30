# Handoff — Alerta de pendientes antes de la carta de retiro voluntario (2026-12-30)

**Pedido del Sponsor (30-12 12:41):** así como el Hermano debe estar al día con Tesorería del Taller y Hospitalaria, debe estarlo con Biblioteca física; esas alertas deben llegar a la Secretaría y al Venerable del Taller antes de hacer la carta de retiro voluntario.

## Decisión de diseño (mía; el Sponsor puede cambiarla)
- Es una **alerta, no un bloqueo**: el Sponsor habló de «alertar». Si quiere bloquear, es un cambio pequeño en `WithdrawalEndpoints.CreateAsync`.
- Solo retiro **voluntario**.

## Qué hace
- `GET /api/gestion-logial/retiros/situacion?organizationId&memberId` (gestión del Taller): Tesorería (meses de cuota vencidos, `GraduateDuesStandingReader`), Hospitalaria (reposiciones por fallecimiento con saldo, `DeathReplenishmentObligation`), Biblioteca física (préstamos activos, atrasados, apartados). No expone títulos de libros.
- El formulario «Registrar carta de retiro» muestra el aviso al elegir al Hermano.
- Al crear un retiro voluntario con pendientes se encola un aviso interno (plantilla `withdrawal.clearance_pending`, migración `20261230170000`, NotificationDbContext) al Venerable Maestro y a la Secretaría del Taller. Un fallo del aviso no deshace la solicitud.
- Demo: mock devuelve «al día».
- Ayuda: ficha `cartas-de-retiro-adjuntas` actualizada (y tuteo corregido).

## Pendiente / límites
- Hospitalaria mide reposiciones por fallecimiento por Hermano; los aportes mensuales son por Taller y no entran.
- Para QA: migración nueva en NotificationDbContext.
