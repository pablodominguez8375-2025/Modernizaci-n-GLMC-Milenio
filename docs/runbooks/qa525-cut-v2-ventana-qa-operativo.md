# QA525 - Ventana "QA OPERATIVO" (corte v2 + Talleres + Carga inicial) - BORRADOR

Estado: borrador para dictamen de ChatGPT. QA_DEPLOY=NO_GO. Este documento NO es una autorizacion, no contiene GO, nonce,
firma, secretos ni datos personales. Cada gate fisico requiere SU texto literal canonico, cotejo previo de ChatGPT,
registro previo en #525/#1095 y un solo comando a la vez ([TERMIUS] / [TERMUX]). Todo STOP cierra la operacion sin
reintento salvo nueva autorizacion literal. Objetivo del Sponsor (2026-11-30): QA glmdch operativo con Sistema>Talleres y
Carga inicial (Aplicar) aceptando datos reales o ficticios; sin eso no hay aprobacion QA.

## 0. Ventana y orden (no se saltan pasos)
No antes del fin de la observacion (2026-12-01 23:17Z / 20:17 CLT) salvo dictamen de ChatGPT + decision del Sponsor con hora.
La evidencia G6 vigente (sello 20261129T034708Z) caduca a las 48 h (2026-12-01 03:47:08Z): el corte usa un G6 FRESCO.

| Gate | Que hace | Efecto en glmdch | Autoriza |
|---|---|---|---|
| P3-a | Reloj + GO + nonce (metodo epoch futuro, margen 2700 s) | ninguno (lectura de fecha) | texto literal |
| P3-b | G6 fresco: backup -> restore aislado -> review (3 GO) | archivos G6 nuevos; produccion no se toca | 3 textos literales |
| P3-c | Captura RO del layout host (compose, contenedores, rutas, hashes) | solo lectura | texto literal |
| P3-d | Instalacion de archivos pinados (layout, uat-spec, extra, pins, plan, grants, gate, env-files, credencial UAT 0600) | escribe archivos root 0600 | texto literal |
| P3-e | DRIVER-INSTALL UPGRADE: instala driver v2 (hash nuevo; el G6 0ff26bf6 no se toca) | instala 1 archivo | texto literal |
| P3-f | Keycloak: lifespan 300->7200 s temporal, con respaldo y readback | cambia realm (reversible) | texto literal |
| P3-g | A0 `--a0 --pins-sha256 H` (solo lectura) | ninguno | texto literal |
| P4 | CORTE `--cut ...` (EF 100->104 + API/WEB + UAT GET) | PUNTO DE NO RETORNO en el primer apply real | texto literal ESPECIFICO |
| P5 | Restaurar Keycloak 7200->300 s con readback | cambia realm | texto literal |
| P6 | Smoke Talleres (datos ficticios) | datos ficticios en QA | texto literal |
| P7 | Habilitar `InitialLoad:ApplyEnabled` | cambia configuracion | texto literal propio |
| P8 | Subida DIRECTA por el Sponsor de Talleres.csv/Hermanos.csv/CargosVigentes.csv (3 talleres con consentimiento) | archivos de datos reales en glmdch | decision del Sponsor; ninguna IA lee los archivos |
| P9 | PREVIEW de solo lectura del importador (valida formato; error => lote bloqueado, 0 escrituras) | ninguno | texto literal |
| P10 | APPLY (una transaccion; duplicados exactos omitidos con reporte; idempotente) | escribe datos reales | texto literal propio, solo tras P9 sin STOP |
| P11 | Validacion de conteos/relaciones + pruebas funcionales; luego "Cerrar" solo con decision del Sponsor | lectura / auditoria | texto literal |

## 1. Comando de corte (P4) - forma exacta
`sudo python3 -I <driver v2> --cut --authorization-sha256 H --pins-sha256 H --extra-sha256 H --go PATH --go-sig PATH`
Orden de compuertas (todas antes del primer efecto): args -> libs por pin -> plan/pins/SQL -> derive -> A0 PASS -> extra pinado
-> GO firmado (namespace qa525-go-cut-v1@pmgm, command=cut, op_sha ligado a plan+extra+imagenes+migrador+SQL+destinos,
driver sha, TTL <= 900) -> colaboradores pinados -> cinco locks -> marcador de autorizacion -> marcador de nonce -> secuenciador
(preflight, verify_backup, quiesce_writes, schema, revalidate, apply_api_web, uat). Salida cerrada:
`QA525_MANUAL_CUT=PASS UAT_PASS` o `QA525_MANUAL_CUT=STOP <CODIGO>`.

## 2. STOP y recuperacion (resumen; detalle en qa525-manual-cut-e5c40d3a-stops.md)
- PRE_DDL_STOP: EF 100 intacto; inspeccion RO; si la API quedo parada, reinicio de la imagen vieja solo con gate propio.
- PARTIAL_SCHEMA_STOP: no reintentar migrador, no `down`, no revertir a ciegas; comparar historial EF y grants con el plan;
  restauracion G6 solo con dictamen y autorizacion literal.
- APP_PARTIAL_STOP: esquema 104 verificado; inspeccionar sondas por instancia; nuevo vuelo solo con paso revisado.
- UAT_STOP: `ApplyEnabled` sigue en false; sin carga de datos.
- Tras cualquier STOP posterior a P3-f: restaurar lifespan Keycloak 300 s con procedimiento propio (P5).
Prohibido siempre: `docker compose down`, prune, borrar journal o marcadores de nonce/autorizacion, reintentar con la misma autorizacion.

## 3. Datos reales (P8-P10) - reglas
Fuente = los 3 talleres con consentimiento; formato INITIAL-LOAD-CSV-v1 (carga completa). El Sponsor sube directo a QA;
Claude/ChatGPT NO revisan los archivos ni reciben su contenido (ni en chat, ni GitHub, ni Pages, ni Drive compartido).
Solo se registran nombre, tamano y sha256 si el Sponsor decide publicarlos. La revision juridica es externa al software.
Antes de APPLY: G6 fresco reciente (P3-b o posterior) y PREVIEW sin STOP. Tras APPLY: informe de conteos sin datos personales.

## 4. Textos canonicos
Cada gate tendra un archivo `docs/qa/QA525-<GATE>-AUTORIZACION.txt` ASCII, sin retorno final, sin acentos ni comillas
inversas, presentado en bloque de 4 comillas inversas; el Sponsor lo pega o adjunta; Claude verifica byte a byte (cmp) y hash
contra el archivo del repo y lo registra ANTES de ejecutar. Se generan al fijar los hashes reales (plan, extra, driver, GO).
