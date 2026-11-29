# QA525 corte v2 - commit A: A0 de solo lectura (notas)

Estado: BORRADOR. QA_DEPLOY=NO_GO. Sin GO, sin nonce, sin firma. No se ejecuta nada en glmdch.

Driver: scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py (nuevo, versionado; el driver G6 instalado no se modifica).

Comando (solo lectura, sin marcador, sin locks, sin escritura): --a0 --pins-sha256 HEX64

Entradas en el host (root, 0600, un solo enlace, sin symlink), todas marcadas TO_CONFIRM_BY_COTEJO:
- pins JSON (hash = HEX64 del argumento), plan firmado, script de grants, SQL de gate, env-files de migrador y grants.

Salida cerrada: lineas A0_<CHECK>=PASS|STOP:<CODIGO>, y A0_OVERALL=A0_PASS_READ_ONLY_EVIDENCE o A0_STOP.
Cualquier fallo de archivo, pin o plan devuelve un STOP fijo (QA525_MANUAL_CUT_A0=STOP <CODIGO>) sin eco del host.

Fuera de alcance de este commit: modo corte (sigue fail-closed), colaboradores de vuelo API/WEB (commit B), GO y autorizaciones (commit C).
