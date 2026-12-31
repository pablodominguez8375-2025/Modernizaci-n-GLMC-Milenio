# QA525 cut v2 - matriz de contrato P7-P11 (trazabilidad requisito -> prueba existente) - 2026-12-01

Estado: documental. Responde al dictamen de ChatGPT (#1095 7309731862): pruebas de contrato para P7-P11. Se verifico que el backend YA tiene
pruebas de integracion (PostgreSQL, corren en `PMGM CI` con `dotnet test`, ci.yml:69/236). Esta matriz las asigna a cada requisito y marca los huecos.
Archivos: `backend/tests/PMGM.Api.Tests/Integration/InitialLoadMasterFlowPostgreSqlTests.cs` (MF) e `InitialLoadApplyEndpointPostgreSqlTests.cs` (AE).
Nada se ejecuta en glmdch. QA_DEPLOY=NO_GO.

| Requisito (dictamen/D4a) | Cubierto por | Estado |
|---|---|---|
| Flag `ApplyEnabled` off -> apply/window/result = 404, incluso para el Master | MF `Master_flow...` l.132; MF `Http_pipeline...` l.245-247; AE `Http_shell_is_404_when_disabled...` | CUBIERTO |
| Sin Master / otro sujeto -> 403 (apply, open, result) | MF l.133-134, 140, 174, 263-265; AE `...forbidden_for_non_master...` | CUBIERTO |
| Apply antes de abrir ventana -> 409 `WINDOW_NOT_OPEN` | MF l.136-137, 276 | CUBIERTO |
| Abrir y cerrar la ventana no requieren ninguna referencia de aprobacion externa (decision del Sponsor 31-12-2026); no se registra aprobacion alguna | MF (apertura sin referencia) | CUBIERTO |
| Motivo ausente -> 422 `AUTHORIZATION_REQUIRED`; motivo > limite -> 413 | MF l.141-143, 149 | CUBIERTO |
| Recibo ligado a los mismos bytes: CSV alterado, recibo falsificado, ausente, "fingerprint" del cliente, JSON invalido -> rechazo con 0 escrituras | AE `Tampered_csv_forged...` | CUBIERTO |
| Recibo expirado -> 422 `RECEIPT_EXPIRED`, 0 escrituras | AE `Tampered_csv_forged...` | CUBIERTO |
| Lote no aplicable / ventana cerrada -> rechazo con 0 escrituras | AE `Not_applicable_batch_and_closed_window...` | CUBIERTO |
| Ventana terminal: tras cerrar, apply y preview = 409 | MF l.181-182, 291 | CUBIERTO |
| Aplicacion transaccional, auditoria del actor del servidor, replay sin escrituras, 3 paralelas = 1 aplicacion | AE `Valid_receipt_applies...`, `Three_parallel...` | CUBIERTO |
| Lectura de resultado solo conteos, sin PII | MF l.165-172 (`DoesNotContain` RUT) | CUBIERTO (RUT); ver hueco 2 |
| Flag off: contrato/preview dicen la verdad (sin apply, sin recibo, `canApply=false`) | MF l.248 | CUBIERTO |
| `ReceiptSecret` ausente o < 32 bytes -> 503 en apply | (no hay asercion explicita; el codigo lo hace en `ApplyAsync`) | **HUECO 1** |
| Respuestas sin secretos: `ReceiptSecret` nunca aparece en cuerpos de respuesta | (no hay asercion) | **HUECO 2** |
| PREVIEW antes de abrir (ensayo) no persiste nada y `canApply=false` | MF l.93 (flujo) parcial | VERIFICAR (hueco 3) |

## Huecos propuestos (codigo de prueba C#, SIN poder ejecutarlo aqui: no hay dotnet local; lo validara el CI)
1. `ReceiptSecret` ausente / corto / base64 invalido -> apply 503 y 0 escrituras.
2. Ninguna respuesta (preview, apply, open, close, result, contract) contiene el valor de `ReceiptSecret`.
3. Preview con ventana `not_opened`: respuesta con `canApply=false` y conteos de tablas inalterados.

Propuesta: agregarlos como pruebas nuevas en un commit aparte (D5b, codigo C#), aceptando que el CI es el primer lugar donde se ejecutan; si fallan por
un defecto de la prueba y no del codigo, se corrigen en un commit posterior, sin tocar el codigo de produccion. Requiere cotejo de ChatGPT antes.
