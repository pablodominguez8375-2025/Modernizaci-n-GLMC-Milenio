# Carga inicial sin ExternalApprovalDigest (31-12-2026)

Registro: Issue #1155. Pedido del Sponsor antes del corte v1.0.0.

## Decisión del Sponsor
No existe un documento de aprobación externa para la Carga inicial. La revisión jurídica es externa al software y no es una condición técnica de la carga (decisión del 21-11-2026).

## Qué cambia
- `InitialLoadAdminEndpoints.ConfiguredEvidenceSource` ya no lee `InitialLoad:ExternalApprovalDigest`. Abrir y cerrar la ventana ya no fallan con `SERVER_EVIDENCE_UNAVAILABLE` (503) por falta de ese valor.
- `InitialLoadWindowTransitionGuard.Plan` y `InitialLoadWindowAtomicTransition.Materialize` ya no reciben ni exigen digest. `InitialLoadTransitionEvidence` ya no lo transporta.
- La ventana abierta o cerrada ya no escribe nada en `LegalApprovalDigest` (queda `NULL`). La evidencia y la auditoría no mencionan ninguna aprobación jurídica ni referencia externa.
- Migración `20261231120000_RelaxInitialLoadWindowLegalDigest` (BootstrapDbContext): la restricción `ck_initial_load_window_state` acepta digest `NULL` en `open`/`closed`. Un digest ya escrito por una versión anterior sigue siendo válido (64 hex minúsculas), pero no se exige. El trigger de inmutabilidad queda igual.
- `InitialLoadWindowStatusReader.Project` acepta digest nulo en `open`/`closed`.
- Infraestructura: se retiró `InitialLoad__ExternalApprovalDigest` de `infrastructure/real/docker-compose.real.yml` y `PMGM_REAL_INITIAL_LOAD_EXTERNAL_APPROVAL_DIGEST` de `real.env.example`. No existían en los perfiles QA/srv01, pilot ni first.
- `scripts/qa/operators/qa525-cut-v2-capture-state-ro.py` ya no lee ni informa `external_approval_digest` (nadie más consumía ese campo). Prueba `tests/test_qa525_cut_v2_capture_state.py` ajustada.
- Runbooks y matriz de contrato QA525 actualizados.

## Se mantiene sin cambios
Solo el Máster verificado por el servidor; auditoría primero; motivo obligatorio (10 a 500 caracteres); `InitialLoad:ApplyEnabled` (bandera apagada = 404); `InitialLoad:ReceiptSecret`; cierre definitivo (después de cerrar, 409).

## Pruebas
270 pruebas `InitialLoad*` en verde (unitarias y PostgreSQL): abrir/cerrar sin digest, bandera apagada 404, no-Máster 403, motivo inválido, relectura tras aplicar, 409 tras cerrar, ninguna respuesta incluye `ReceiptSecret`. La apertura deja `LegalApprovalDigest` nulo y la auditoría sin menciones de aprobación.

## Para el corte v1.0.0 / chat «Montaje real»
- Incluye una migración (Bootstrap): se aplica sola al iniciar la API.
- En el servidor real no hace falta definir ninguna variable nueva; si `PMGM_REAL_INITIAL_LOAD_EXTERNAL_APPROVAL_DIGEST` sigue en un `.env`, se ignora.
- Demo de Pages y ayuda: no mencionaban la aprobación externa; sin cambios.
