# QA525 — Runbook de actualización manual de QA glmdch (vigente desde el 15-12-2026)

Procedimiento único para llevar QA **glmdch** (`sistema.granlogiamixta.cl`) a un commit de `dev`. Lo puede ejecutar cualquier IA o persona siguiendo estos pasos al pie de la letra. Reemplaza a los runbooks del corte da274d65 y del driver v4/v5, que ya no se usan.

## 0. Reglas que no se negocian

- **La IA nunca entra a glmdch.** Prepara los comandos y el Sponsor los ejecuta:
  - `[TERMUX]`: celular del Sponsor (puente; glmdch no tiene salida a internet);
  - `[TERMIUS]`: shell SSH en glmdch, usuario `soporte`, puerto 22107.
- **Frases literales del Sponsor**, sin sinónimos («Sí» o «Dale» no valen):
  - «fusiona #N» antes de fusionar cualquier PR;
  - «Autorizo» antes de **cada** paso que cambie algo en el host. Los pasos de solo lectura no la necesitan.
- **Un STOP no se repite.** Primero se diagnostica en solo lectura, luego se corrige y recién entonces se vuelve a intentar.
- **Nunca pedir en el chat** claves, passphrases, tokens ni llaves privadas. Nunca copiar nombres, RUT ni correos reales en el chat, GitHub, Pages ni Drive compartido.
- No usar `git add -A`. No tocar `main`.
- **Registrar todo en el Issue #1010:** pedido, PR fusionado, release con hashes, «Autorizo», resultado (PASS o STOP). Agregar una línea en la memoria del Proyecto (`areas/actualizador-auto-web.md`) y, si el cambio es grande, un doc `claude/qa525-…` en el Proyecto.

## 1. Datos fijos

| Dato | Valor |
|---|---|
| Repo / rama | `pablodominguez8375-2025/Modernizacion-GLMC-Centenario`, `dev` |
| Host | `soporte@sistema.granlogiamixta.cl`, puerto `22107` |
| Host key fijada en Termux | `~/.ssh/pmgm-glmdch-known_hosts` (ED25519 `SHA256:Pp9QkjDBXS/wZo0afhRbvc6pNuEMW4WDYZyz5zf7kTQ`) |
| Proyecto compose | `centenario-qa-lab2` (`api`, `web`, `postgres`, `keycloak`, `gateway`) |
| Script de actualización (en el host) | `/home/soporte/qa525-manual-update-r3.py`, sha256 `cb7e4750afd8a472afecf706b8694544dd330f18c8c9b92f81f4ea7524e349d8` (fuente: `scripts/qa/operators/qa525-manual-update.py`, PR #1165) |
| Hash del tema Keycloak (no cambia salvo aviso) | `b1a5e094bb98b583fb35d15fe706978b48ad3734b54ecb691f735c13e50a82db` |
| Timer del actualizador automático | `pmgm-qa525-autoweb.timer`. El script manual exige que esté apagado. |
| Respaldos | `/var/backups/pmgm/qa525-manual-update-<sha12>-<ts>.dump`, generados automáticamente antes de migrar |

## 2. Procedimiento

### Paso A: revisar el pedido (IA, solo lectura)

1. Averiguar qué versión tiene QA: la última `PASS sha=…` en #1010, o `/qa-version.json`.
2. Revisar qué entra: `git log --oneline <sha_QA>..<sha_pedido>`.
3. Revisar si hay migraciones: `git diff --name-only <sha_QA> <sha_pedido> | grep Migrations/`.
   - Si hay, leer el `.cs` y decirle al Sponsor qué hace: si es solo aditiva o si **modifica datos existentes** (UPDATE, rellenos, etc.).
   - Si el pedido dice «sin migraciones» y no coincide con lo que se ve, **avisar antes de seguir**. Ya pasó una vez con `AddVisitorAttendance`.
4. Revisar el CI de `dev` en ese sha. Los rojos externos conocidos se informan pero no bloquean:
   - `validate / rebuild` de Silo (CVE glibc en la imagen del proveedor);
   - auditoría de NuGet con error 500;
   - «Frontend lint and build» por el presupuesto de bundle.
5. Si el pedido requiere chequeos previos (por ejemplo, que los cargos asignados estén vigentes), preparar la consulta de solo lectura con `psql` dentro de `centenario-qa-lab2-postgres-1`. La consulta debe devolver conteos, nunca nombres ni RUT.

### Paso B: PR de solicitud (IA)

```
git checkout -B claude/qa525-manual-request-<tema> origin/dev
echo '<fecha> <resumen sin datos personales> (#PRs)' >> ops/qa525/manual-update/request.txt
git add ops/qa525/manual-update/request.txt && git commit -m "qa525 manual-update: solicitar imagenes qa-manual para llevar #… a glmdch"
git push -u origin HEAD   # y abrir el PR hacia dev (gh api …/pulls)
```

- El PR toma el HEAD de `dev`. Si `dev` avanzó más allá del sha pedido, avisar qué más entra.
- Esperar «fusiona #N» del Sponsor y fusionar como squash con `sha=<head>`.
- El merge dispara `.github/workflows/qa-manual-update-images.yml`, que publica la release `qa-manual-<sha_merge>` con `manifest.json`, `api-image.tar.gz`, `web-image.tar.gz` y `keycloak-theme.tar.gz`.
- Leer los 4 sha256 con `gh api repos/…/releases/tags/qa-manual-<S> --jq '.assets[]|"\(.name) \(.digest)"'` y registrarlos en #1010.

### Paso C: descarga y subida (Sponsor, `[TERMUX]`)

```
S=<sha_merge_completo>; B=https://github.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario; D=~/qa525-manual-$S; mkdir -p $D && cd $D && for f in manifest.json api-image.tar.gz web-image.tar.gz keycloak-theme.tar.gz; do curl -fL -C - --retry 5 -o $f $B/releases/download/qa-manual-$S/$f || break; done; printf '%s  %s\n' <MANIFEST> manifest.json <API> api-image.tar.gz <WEB> web-image.tar.gz <THEME> keycloak-theme.tar.gz | sha256sum -c && scp -P 22107 -o UserKnownHostsFile=~/.ssh/pmgm-glmdch-known_hosts -o StrictHostKeyChecking=yes -r $D soporte@sistema.granlogiamixta.cl:/home/soporte/
```

- Lo esperado es 4 líneas `OK` y la subida al 100 %.
- **Si el `scp` se corta** («Connection closed» después de pedir la clave, o «Could not resolve hostname»), repetir **solo el scp**:
  ```
  S=<sha>; cd ~ && scp -P 22107 -o UserKnownHostsFile=~/.ssh/pmgm-glmdch-known_hosts -o StrictHostKeyChecking=yes -r ~/qa525-manual-$S soporte@sistema.granlogiamixta.cl:/home/soporte/
  ```
- No reintentar muchas veces seguidas: el servidor puede bloquear la IP.

### Paso D: instalación (Sponsor, `[TERMIUS]`, solo después de «Autorizo»)

```
S=<sha_merge_completo>; M=<MANIFEST>; cd ~ && printf '%s  %s\n' $M qa525-manual-$S/manifest.json <API> qa525-manual-$S/api-image.tar.gz <WEB> qa525-manual-$S/web-image.tar.gz <THEME> qa525-manual-$S/keycloak-theme.tar.gz cb7e4750afd8a472afecf706b8694544dd330f18c8c9b92f81f4ea7524e349d8 qa525-manual-update-r3.py | sha256sum -c && sudo -k && sudo systemctl stop pmgm-qa525-autoweb.timer && sudo /usr/bin/python3 -I qa525-manual-update-r3.py --check $S /home/soporte/qa525-manual-$S $M > /tmp/qa525-chk.txt; cat /tmp/qa525-chk.txt; grep -q '=CHECK_OK ' /tmp/qa525-chk.txt && sudo /usr/bin/python3 -I qa525-manual-update-r3.py --run $S /home/soporte/qa525-manual-$S $M; sudo systemctl start pmgm-qa525-autoweb.timer; systemctl is-active pmgm-qa525-autoweb.timer; sudo -k
```

- Lo esperado:
  ```
  QA525_MANUAL_UPDATE=CHECK_OK current=<sha12 anterior> target=<sha12> …
  QA525_MANUAL_UPDATE=PASS sha=<sha12> api=… web=… backup_sha256=…
  active
  ```
- **No agregar `| tee` al `--run`.** El 11-12 se colgó así: STOP `UNEXPECTED_TIMEOUTEXPIRED`. La versión r3 ya aísla la entrada estándar, pero la regla se mantiene.
- Puede tardar varios minutos sin mostrar nada, sobre todo si hay migraciones. **No interrumpir.** Para ver el avance, abrir **otra** sesión y correr esto (solo lectura):
  ```
  ps -eo pid,etime,cmd | grep '[q]a525-manual-update'; sudo docker ps --format '{{.Names}} {{.Image}} {{.Status}}'
  ```
- Verificación opcional de la versión que sirve la web (`curl` al puerto público desde el propio host da `000` por hairpin, no es una caída):
  ```
  curl -s http://$(sudo docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' centenario-qa-lab2-web-1)/qa-version.json
  ```
  Muestra el **sha del merge del PR de solicitud**, no el de `dev`.

### Paso E: cierre (IA)

- Registrar el PASS en #1010 y en la memoria del Proyecto.
- Darle al Sponsor la lista de pruebas en el navegador.

## 3. Qué hacer ante un STOP

| Salida | Significado | Acción |
|---|---|---|
| `STOP AUTOWEB_TIMER_ACTIVE` | El timer seguía activo | Usar el comando completo del Paso D, que lo apaga |
| `STOP ALREADY_RUN_FOR_THIS_SHA` | Ya hubo un intento con ese sha y ese RUN_ID | No repetir. Hace falta un RUN_ID nuevo en el script (PR) o un sha nuevo |
| `STOP MIGRATIONS_TIMEOUT_APP_UNCHANGED` / `MIGRATIONS_FAILED_APP_UNCHANGED` | El migrador no terminó; la app no se tocó | Leer `/var/lib/pmgm-qa525/manual-update/<sha>.<run>/migrator.log` (root 0600) en solo lectura, sin pegar datos personales. Revisar la base: `__EFMigrationsHistory` y `pg_stat_activity`, sin locks |
| Hash `FAILED` en `sha256sum -c` | Archivo incompleto o alterado | Volver a descargar/subir. **Nunca** saltarse la verificación |
| Otro `STOP …` | — | Diagnóstico en solo lectura y luego PR de corrección |

**Vuelta atrás** si la app queda mal después de un PASS: restaurar el respaldo `qa525-manual-update-<sha12>-*.dump` con `pg_restore` como superusuario y volver a la release anterior. Es una operación de alto riesgo: se prepara como script aparte y necesita un «Autorizo» propio.

## 4. Configuración del host que **se conserva** entre actualizaciones

El script recrea la API usando los `config_files` de su etiqueta compose, así que estos overrides (root 0600) se mantienen solos:

| Archivo | Qué hace |
|---|---|
| `/etc/pmgm/qa525-api-issuer.json` | `Authentication__Issuer` (#1135) |
| `/etc/pmgm/qa525-api-demodata-off.json` | `DemoData__Enabled=false` |
| `/etc/pmgm/qa525-api-accounts-lifecycle.json` | Gestión de cuentas (#768): `EnableLifecycleMutations` y `RequireLiveTokenIntrospection` en `true` |

En Keycloak (realm `pmgm`) también quedaron aplicados, y también se conservan:
- el mapper `pmgm-account-admin-audience` en `pmgm-web` (#1176);
- `editUsernameAllowed=true`, con `username` editable solo por admin (#1179).

## 5. Pendientes del actualizador a la fecha

- La **política g2** del actualizador automático venció el 13-12 a las 12:00 CLT. Hasta firmar la g3 (y fijar por digest las bases `node:24-alpine` y `nginx:stable-alpine`), **todo** va por esta vía manual.
- El primer `scp` desde Termux se corta a menudo. Falta un diagnóstico en solo lectura de sshd/fail2ban.
