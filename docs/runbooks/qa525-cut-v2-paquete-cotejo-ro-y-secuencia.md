# QA525 corte v2 - paquete documental de cotejo RO y secuencia fisica propuesta (D5d, BORRADOR sin autoridad) - 2026-12-01

QA_DEPLOY=NO_GO. Sin GO, nonce, firma, secretos ni datos personales. No solicita autorizacion fisica (dictamen #1095 7329665552).
Complementa `qa525-cut-v2-captura-ro-y-matriz-stop.md` (D2b): aqui se agregan los hechos que D4a mostro que faltaban y el orden de los gates.

## 1. Hechos a confirmar en glmdch (solo lectura) antes de fijar rutas/hashes
| # | Hecho | Por que | Forma de captura (RO, sin leer secretos) | STOP |
|---|---|---|---|---|
| 1 | Rutas pinadas del driver v2 (10 archivos) no existen hoy y sus padres son root 0755 sin escritura de grupo/otros | D3b instala con O_EXCL y exige destino ausente | `stat`/existencia de cada ruta y de su padre | destino existe o padre inseguro |
| 2 | `/opt/centenario/qa525-manual-cut-e5c40d3a` = {lib, driver G6 0ff26bf6}; `lib` = 11 librerias pinadas | D3c exige listados exactos | listado + sha256 de cada archivo | listado/hash distinto |
| 3 | Compose real de api/web (project, working_dir, config_files, env_file, red, puertos) | D3a captura el layout | `docker ps/inspect` por labels | contenedor ambiguo, api/web discrepan |
| 4 | `InitialLoad:MasterSubject` y `MasterIssuer` configurados y coinciden con el Master `admin` | preview/apply exigen Master registrado (D4a) | presencia de las claves en la configuracion del API (valores solo por hash/booleano) | ausente o distinto |
| 5 | Estado actual de `InitialLoad:ApplyEnabled`, `ReceiptSecret`, `ExternalApprovalDigest` | P7 los configura | solo booleanos: presente/ausente/forma valida (nunca el valor) | n/a (informativo) |
| 6 | Keycloak realm pmgm `accessTokenLifespan` | P3-f lo sube 300->7200 s | readback RO | distinto de 300 |
| 7 | Reloj de glmdch (epoch) | GO con epoch futuro (+2400 s, ttl 900) | `date -u +%s` | n/a |

## 2. Secuencia fisica propuesta (cada linea = gate separado, texto canonico propio, cotejo de ChatGPT, autorizacion literal del Sponsor, `sudo -k` al final)
1. G6 fresco (caduco 2026-12-01 03:47:08Z): lectura de reloj -> preflight -> gate watchdog -> backup (STOP/START MinIO por el Sponsor) -> lectura posterior -> copia a Drive/off-host -> preflight con imagen -> restore -> review. Repo e init ya existen (restic_repo_id 9136b39f..., key_epoch 764c4c98...): no se repite `init`.
2. Cotejo RO de la seccion 1 (un solo gate o dos, segun ChatGPT).
3. P3-c captura -> P3-d instalar 10 archivos -> P3-e instalar driver v2.
4. P3-f Keycloak 7200 s (respaldo + readback) -> A0 (PASS) -> P4 corte -> P5 Keycloak 300 s -> P6 smoke.
5. P7 configuracion Apply (ApplyEnabled, ReceiptSecret generado en el servidor, ExternalApprovalDigest, readback sin valores) -> P8 subida por el Master -> P9 PREVIEW -> abrir ventana -> PREVIEW -> P10 APPLY -> P11 result. No cerrar la ventana hasta el ultimo lote.

## 3. Decisiones pendientes del Sponsor (no bloquean el repositorio)
- Hash `ExternalApprovalDigest` (referencia a la autorizacion de los 3 talleres) antes de P7.
- Editor extra de la carpeta Drive del backup: retirar o restringir antes de datos reales.
- Disponibilidad para firmar GOs (ttl 900 s) en las ventanas de cada gate.
