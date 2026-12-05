# QA525 corte v2 - captura RO del host y matriz STOP/rollback por gate (D2b, BORRADOR sin autoridad)

QA_DEPLOY=NO_GO. Sin GO, nonce, firma, secretos ni datos personales. Dictamen de ChatGPT (#1095 7296012093): condiciones 1-6.

## A. Gate RO de captura (P3-c): que se lee y que registro produce
Objetivo: reemplazar toda inferencia por datos leidos en glmdch y fijados por hash. Solo lectura; un unico archivo de
salida creado con O_EXCL root 0600 (fuera de /opt y /srv); nada de red, ni docker compose up/down, ni escritura en
produccion. Debe detenerse (STOP, sin salida parcial) ante cualquier ausencia, campo extra o discrepancia.

| Dato a capturar | Fuente en glmdch (solo lectura) | Destino en el paquete pinado |
|---|---|---|
| project, project_dir, env_file (iguales en api y web) y config_files_by_service{api,web}[path+sha256] (listas propias de cada servicio, 1-8 archivos cada una) | `docker inspect` de api/web + labels com.docker.compose.* ; sha256 de cada compose file | layout (qa525-cut-host-layout-v2; D3a STOP 2026-12-03 CAPTURE_API_WEB_DISAGREE, opcion C de ChatGPT #1095 7366819318) |
| services api/web, network, ports, override_dir | labels + inspect de red; puertos de los contenedores actuales | layout |
| public_version_url (https, sin redirect) | configuracion del gateway/QA ya publicada | layout |
| plan firmado (schema-cut-plan.json), pins | /root (root 0600) ya existentes; se verifica sha contra el plan_sha256 del paquete | plan + pins |
| env-files migrador y grants | existencia + root 0600 (NUNCA se lee contenido) | rutas en driver |
| script de grants y SQL de gate | sha256 contra grant_script_sha256 / postgate_sha256 del plan | rutas en driver |
| evidencia G6 fresca (review/receipt/restore + admission/approval) | state-v2 del G6 fresco: ruta absoluta + sha256 de cada una | extra.evidence_paths / evidence_pins |
| g6_expected y archive_epoch | review fresco: archive sha, offhost sha, repo-id, key-epoch; epoch del recibo | extra.g6_expected / archive_epoch |
| uat-spec | archivo canonico revisado en el repo (GET-only) copiado y hasheado | extra.uat_spec_sha256 |
| credencial UAT | existencia + root 0600 + exp > ahora+30 min (NUNCA se imprime) | A0 / uat |

Registro de salida: JSON canonico (sort_keys, separators compactos, LF) con solo rutas, hashes, tamanos y booleanos; su
sha256 se pega en #525 y es lo que se liga a `--extra-sha256`. Cualquier valor ausente = STOP `CAPTURE_MISSING_<CAMPO>`;
campo no previsto = STOP `CAPTURE_EXTRA_FIELD`; hash distinto del pin = STOP `CAPTURE_PIN_MISMATCH`.
Condicion 2 de ChatGPT: la captura NO crea los archivos pinados; la instalacion (P3-d) es un gate aparte.

## B. Matriz STOP / rollback / quien decide
| Gate | STOP tipico | Estado esperado | Siguiente paso (todos con autorizacion literal nueva) |
|---|---|---|---|
| P3-a reloj/GO | fecha fuera de ventana | nada escrito | descartar GO; GO nuevo |
| P3-b G6 fresco | backup/restore/review != PASS; hash off-host distinto | archivos G6 nuevos solamente | no continuar al corte; diagnostico RO |
| P3-c captura | ausente/extra/discrepancia | nada escrito salvo el registro O_EXCL (si se creo) | corregir fuente; repetir con texto nuevo |
| P3-d instalacion | hash distinto, destino existe | archivos parciales listados por el gate | gate de retiro RO-dictaminado; no borrar a mano |
| P3-e driver upgrade | hash del driver != pin | driver G6 0ff26bf6 intacto | no usar v2 |
| P3-f Keycloak 7200 s | readback != 7200 | realm con respaldo previo | restaurar 300 s con procedimiento propio (P5) |
| P3-g A0 | cualquier check != PASS | nada escrito | resolver causa; A0 nuevo |
| P4 corte | PRE_DDL_STOP / PARTIAL_SCHEMA_STOP / APP_PARTIAL_STOP / UAT_STOP | ver stops.md | sin reintento; restauracion G6 solo con dictamen + autorizacion; punto de no retorno = primer apply real |
| P5 Keycloak 300 s | readback != 300 | lifespan alto | repetir con texto nuevo |
| P6 smoke Talleres | alta/consulta falla | solo datos ficticios | investigar; ApplyEnabled sigue false |
| P7 ApplyEnabled | readback != true | configuracion previa guardada | revertir a false con gate propio |
| P8 subida Sponsor | sha/tamano distinto de lo que el Sponsor registro | archivos sin procesar | borrar solo con autorizacion; no hay lectura por IA |
| P9 PREVIEW | cualquier error de formato/clave/referencia | 0 escrituras | corregir fuente del Sponsor; nueva subida |
| P10 APPLY | STOP del importador | una transaccion: todo o nada | no reintentar sin autorizacion; reporte sin datos personales |
| P11 validacion | conteos != esperado | datos aplicados | decision del Sponsor sobre Cerrar/revertir (ledger reversible segun diseno 694) |

Prohibidos en todo gate: docker compose down/rm/prune, borrar journal/marcadores, reutilizar autorizacion o GO, sudo sin sudo -v previo,
dejar sudo activo (sudo -k al final), pegar secretos, tokens o contenido de archivos de datos en chat/GitHub/Pages/Drive.
