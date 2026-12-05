# QA525 cut v2 - requisitos reales de P6-P11 (Talleres y Carga inicial) - 2026-12-01

Origen: lectura del codigo en dev@e5c40d3a (`backend/src/PMGM.Api/Modules/Bootstrap/**`). Solo documentacion; nada ejecutado en glmdch.
Corrige el alcance de P7 del runbook `qa525-cut-v2-ventana-qa-operativo.md`: habilitar solo `ApplyEnabled` NO basta.

## Requisitos por endpoint (todos `POST/GET /api/platform/bootstrap/initial-load/...`)
| Paso | Endpoint | Exige (segun codigo) |
|---|---|---|
| Contrato | GET contract | usuario SuperAdmin de plataforma; `status` = PREVIEW_ONLY o APPLY_AVAILABLE |
| P9 PREVIEW | POST preview | Master registrado (`InitialLoad:MasterSubject` + `InitialLoad:MasterIssuer` configurados, JWT del emisor); ventana NO cerrada (NotOpened = ensayo sin persistir); no exige ApplyEnabled; el recibo requiere `InitialLoad:ReceiptSecret` |
| Abrir ventana | POST window/open | `ApplyEnabled=true` (si no, 404); Master; `InitialLoad:ExternalApprovalDigest` = 64 hex minusculas (referencia a la autorizacion externa; sin ella `SERVER_EVIDENCE_UNAVAILABLE`) |
| P10 APPLY | POST apply | `ApplyEnabled=true`; Master; `ReceiptSecret` (base64, >= 32 bytes, si no 503); ventana ABIERTA (`WINDOW_NOT_OPEN`); recibo de preflight vigente emitido sobre los MISMOS bytes; lote aplicable |
| P11 lectura | GET result | `ApplyEnabled=true`; Master; solo conteos |
| Cerrar ventana | POST window/close | Master; **TERMINAL**: tras cerrar, la carga inicial queda sellada para siempre (`INITIAL_LOAD_CLOSED`) |

## Consecuencias para el plan
1. **P7 se amplia**: configurar y verificar (readback) `InitialLoad:ApplyEnabled`, `ReceiptSecret` (secreto aleatorio generado EN el servidor; nunca en chat/GitHub), `ExternalApprovalDigest` (hash que aporta el Sponsor) y confirmar `MasterSubject`/`MasterIssuer`. Cambiar variables del API implica recrear el contenedor: es un gate propio con respaldo del valor previo y rollback, no un simple flag.
2. **Orden**: P9 PREVIEW (ensayo, ventana NotOpened) -> decision del Sponsor -> abrir ventana (accion del Master, con motivo) -> PREVIEW de nuevo (el recibo expira y `canApply` exige ventana abierta) -> P10 APPLY -> P11 result. No cerrar la ventana hasta terminar TODOS los lotes previstos.
3. **Subida de archivos**: la UI (`InitialLoadPrepare.tsx`) envia los CSV al API desde el navegador del Master; el Sponsor los carga ahi, autenticado como Master. No hace falta SSH ni copiar archivos al servidor. Confirmar en QA al llegar a P8.
4. **Pre-requisito a verificar en la captura RO**: que `MasterSubject`/`MasterIssuer` existan en la configuracion del QA y que el Sponsor sea ese Master; sin eso PREVIEW responde 403.
5. Las respuestas del API llevan solo codigos y conteos; ningun dato personal en chat/GitHub.

QA_DEPLOY=NO_GO. Sin autorizacion de gate.
