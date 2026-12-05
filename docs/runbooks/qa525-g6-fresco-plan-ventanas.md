# QA525 G6 fresco - plan de gates y ventanas encadenadas (D6b, BORRADOR sin autoridad) - 2026-12-01

QA_DEPLOY=NO_GO. Sin GO, nonce, firma ni secretos. Base: secuencia real del 2026-11-28/29 (docs de Proyecto `qa525-estado-continuidad-20261128/29-*`) y dictamen ChatGPT #1095 7329769914 (no se omite ningun paso).
Repo e `init` ya existen (restic_repo_id 9136b39f..., key_epoch 764c4c98...): NO se repite `init`. Driver instalado 0ff26bf6 (no cambia).

## Que se puede preparar hoy y que NO
Los textos de autorizacion ya aprobados (docs/qa/QA525-G6-*-AUTORIZACION.txt) llevan valores que nacen EN EL MOMENTO: epoch de glmdch, nonce, hash de operacion, hash del GO y de su firma, tamanos, nombres con el sello del backup (STAMP) y el hash del propio texto. Por eso NO se pueden escribir completos por adelantado: hoy solo se preparan plantillas y comandos fijos; el texto final de cada gate se genera con los valores reales tras la lectura de reloj y la firma del GO.

## Gates (orden minimo; cada uno = autorizacion literal + cotejo ChatGPT + `sudo -k`)
| # | Gate | Tipo | Valores que nacen al ejecutar |
|---|---|---|---|
| 1 | Lectura de reloj en glmdch | RO | epoch |
| 2 | Preflight G6 | RO, GO firmado | GO, op hash, nonce, ventana |
| 3 | Gate watchdog (timer pmgm-g6-minio-restart, 14 min) | escritura acotada | hash del texto |
| 4 | Backup G6 (STOP/START MinIO por el Sponsor, <=600 s) | escritura | GO, STAMP, archive sha, snapshot, manifest |
| 5 | Lectura post-backup | RO | verifica timer disparado, MinIO healthy |
| 6 | COPY-OUT -> scp a Termux -> subir a Drive -> re-descarga y hash | escritura acotada + manual | file id Drive |
| 7 | COPY-IN | escritura acotada | hash |
| 8 | Preflight con imagen (postgres@sha256:2d2b8998...f9e3) | RO, GO firmado | GO |
| 9 | Restore aislado | escritura aislada, GO firmado | GO |
| 10 | Review (hash off-host) | GO firmado | GO |

## Como acortar sin quitar seguridad (propuesta para dictamen)
1. **Una sola lectura de reloj** sirve para planificar varias ventanas de GO consecutivas (epoch de glmdch + offsets); el Sponsor firma en Termux, en una sola sesion, los GOs de los gates 2, 4, 8, 9 y 10 con ventanas escalonadas (ttl <=900 s cada una). Riesgo: si un paso se atrasa, su GO vence y se rehace (no hay efecto, solo tiempo).
2. Cotejo de ChatGPT **por fase** (G6 completo) en lugar de por comando, manteniendo STOP y autorizacion literal propia por gate.
3. Lecturas RO (gates 1, 5 y capturas de layout/estado) en un solo bloque de comandos de un paso cada uno.
4. Mientras corre el backup/copias, ChatGPT y Claude preparan en paralelo la captura RO, la instalacion de archivos y el driver v2 (no comparten estado con el G6).
