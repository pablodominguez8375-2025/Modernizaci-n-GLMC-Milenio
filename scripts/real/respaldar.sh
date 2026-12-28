#!/usr/bin/env bash
# Proyecto Centenario — respaldo del servidor real (#1155).
#
#   sudo bash scripts/real/respaldar.sh                      # crea un respaldo completo
#   sudo bash scripts/real/respaldar.sh --programar 03:30    # respaldo diario con systemd (hora local)
#   sudo bash scripts/real/respaldar.sh --conectar-drive ID  # 1 vez: copia externa a una carpeta de Google Drive
#   sudo bash scripts/real/respaldar.sh --configurar-alerta  # 1 vez: correo de alerta si un respaldo falla
#
# Copia externa: si existe /etc/pmgm/rclone.conf con el remoto «respaldo» (lo crea --conectar-drive),
# cada respaldo CIFRADO se sube también allí y se verifica su tamaño; se conservan los últimos
# PMGM_REAL_BACKUP_REMOTE_KEEP (30). Un respaldo sin cifrar nunca sale del servidor.
#
# Incluye: bases pmgm y pmgm_keycloak (pg_dump), documentos de Silo (usuario de respaldo,
# nunca la raíz) y /etc/pmgm/real.env, sin el cual no se puede restaurar (Máster, recibos HMAC,
# claves de base de datos). Por eso el archivo es root 0600 y debe guardarse fuera del servidor.
# Si PMGM_REAL_BACKUP_PASSPHRASE está definida en real.env, el archivo sale cifrado (AES-256, PBKDF2).
# No detiene servicios. Nunca imprime secretos.
set -euo pipefail
trap 'echo "RESPALDO_ERROR línea $LINENO (código $?)" >&2' ERR

ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
die(){ echo "RESPALDO_BLOQUEADO: $*" >&2; exit 1; }
[ "$(id -u)" = 0 ] || die "ejecutar con sudo"
[ -f "$ENV_FILE" ] || die "no existe $ENV_FILE"
[ "$(stat -c '%U:%a' "$ENV_FILE")" = "root:600" ] || die "$ENV_FILE debe ser root y 0600"

RCLONE_CONF="${PMGM_REAL_RCLONE_CONF:-/etc/pmgm/rclone.conf}"
rc(){ rclone --config "$RCLONE_CONF" "$@"; }

if [ "${1:-}" = --conectar-drive ]; then
  carpeta="${2:-}"
  [[ "$carpeta" =~ ^[A-Za-z0-9_-]{10,}$ ]] || die "uso: --conectar-drive ID_DE_CARPETA (el ID que va después de /folders/ en el enlace)"
  command -v rclone >/dev/null || die "falta rclone (sudo apt-get install -y rclone)"
  # Cliente OAuth propio (Google Cloud de la cuenta institucional, tipo «App de escritorio», pantalla
  # de consentimiento «Interna»): evita el límite compartido del cliente de rclone (403 rate_limit_exceeded).
  echo "Client ID del cliente OAuth propio (termina en .apps.googleusercontent.com; Enter = cliente de rclone):"
  IFS= read -r client_id
  client_secret=""
  if [ -n "$client_id" ]; then
    [[ "$client_id" =~ ^[0-9]+-[a-z0-9]+\.apps\.googleusercontent\.com$ ]] || die "el Client ID no tiene el formato esperado"
    echo "Client secret (no se muestra en pantalla):"
    IFS= read -r -s client_secret; echo
    [ -n "$client_secret" ] || die "falta el Client secret"
  fi
  echo "Pegue el token que mostró «rclone authorize» (empieza con { y termina con }) y presione Enter."
  echo "No se muestra en pantalla."
  IFS= read -r -s token; echo
  printf %s "$token" | python3 -c 'import json,sys; d=json.load(sys.stdin); sys.exit(0 if d.get("refresh_token") and d.get("access_token") else 1)' \
    || die "el token no es válido (debe ser el JSON completo, con refresh_token)"
  install -d -m 750 -o root -g root "$(dirname "$RCLONE_CONF")"
  tmp="$(mktemp)"; chmod 600 "$tmp"
  printf '[respaldo]\ntype = drive\nscope = drive\nroot_folder_id = %s\ntoken = %s\n' "$carpeta" "$token" > "$tmp"
  if [ -n "$client_id" ]; then printf 'client_id = %s\nclient_secret = %s\n' "$client_id" "$client_secret" >> "$tmp"; fi
  unset token client_secret
  install -m 600 -o root -g root "$tmp" "$RCLONE_CONF"; rm -f "$tmp"
  marca=".centenario-conexion-$(date -u +%Y%m%dT%H%M%SZ)"
  printf 'prueba de conexión\n' | rc rcat "respaldo:$marca"
  rc lsf "respaldo:" --include "$marca" | grep -qx "$marca" || die "no se pudo escribir en la carpeta de Drive"
  rc deletefile "respaldo:$marca"
  echo "DRIVE_CONECTADO carpeta=${carpeta:0:6}… (config en $RCLONE_CONF, root 0600; NO GUARDAR: se puede volver a conectar)"
  exit 0
fi

if [ "${1:-}" = --configurar-alerta ]; then
  conf="${PMGM_REAL_ALERT_CONF:-/etc/pmgm/alerta.conf}"
  url="${PMGM_REAL_ALERT_URL:-smtps://smtp.gmail.com:465}"
  # Los destinatarios NO se cargan a mano: alertar.sh los lee en cada alerta desde las cuentas
  # Máster y Superusuario del sistema (con correo real). Aquí solo se pide la cuenta que envía.
  echo "Cuenta remitente de Google (la misma del correo del sistema):"; IFS= read -r de
  [[ "$de" =~ ^[^[:space:]@]+@[^[:space:]@]+$ ]] || die "cuenta remitente inválida"
  clave=""
  case "$url" in smtp://127.0.0.1*|smtp://localhost*) ;; *)
    echo "Contraseña de aplicación de Google para esa cuenta (no se muestra en pantalla):"
    IFS= read -r -s clave; echo; clave="${clave// /}"
    [ -n "$clave" ] || die "falta la contraseña de aplicación" ;;
  esac
  for v in "$de" "$clave" "$url"; do case "$v" in *\"*|*\'*|*\$*|*\`*|*\\*) die "valor con caracteres no permitidos" ;; esac; done
  tmp="$(mktemp)"; chmod 600 "$tmp"
  { printf 'ALERTA_DE="%s"\nALERTA_URL="%s"\n' "$de" "$url"
    if [ -n "$clave" ]; then printf 'ALERTA_USUARIO="%s"\nALERTA_CLAVE="%s"\n' "$de" "$clave"; fi; } > "$tmp"
  unset clave
  install -d -m 750 -o root -g root "$(dirname "$conf")"
  install -m 600 -o root -g root "$tmp" "$conf"; rm -f "$tmp"
  PMGM_REAL_ALERT_CONF="$conf" bash "$ROOT/scripts/real/alertar.sh" "Prueba de alerta: si recibe este correo, las alertas del respaldo funcionan" </dev/null \
    || die "no se pudo enviar el correo de prueba (revise la contraseña de aplicación)"
  n="$(PMGM_REAL_ALERT_CONF="$conf" bash "$ROOT/scripts/real/alertar.sh" --destinatarios)"
  echo "ALERTA_CONFIGURADA destinatarios_automaticos=$n (Máster y Superusuarios con correo real; config en $conf, root 0600; prueba enviada)"
  [ "$n" != 0 ] || echo "AVISO: ninguna cuenta Máster o Superusuario tiene correo real; las alertas irán a $de hasta que lo tengan."
  exit 0
fi

if [ "${1:-}" = --programar ]; then
  hora="${2:-03:30}"
  [[ "$hora" =~ ^([01][0-9]|2[0-3]):[0-5][0-9]$ ]] || die "hora inválida (HH:MM)"
  cat > /etc/systemd/system/centenario-real-respaldo.service <<UNIT
[Unit]
Description=Proyecto Centenario - respaldo del servidor real
After=docker.service
Requires=docker.service
OnFailure=centenario-real-alerta@%n.service

[Service]
Type=oneshot
Environment=PMGM_REAL_ENV_FILE=$ENV_FILE
ExecStart=/usr/bin/env bash $ROOT/scripts/real/respaldar.sh
UNIT
  cat > /etc/systemd/system/centenario-real-alerta@.service <<UNIT
[Unit]
Description=Proyecto Centenario - alerta por correo (%i falló)

[Service]
Type=oneshot
ExecStart=/usr/bin/env bash $ROOT/scripts/real/alertar.sh "FALLÓ el respaldo del servidor real" %i
UNIT
  cat > /etc/systemd/system/centenario-real-respaldo.timer <<UNIT
[Unit]
Description=Respaldo diario del servidor real (Proyecto Centenario)

[Timer]
OnCalendar=*-*-* $hora:00 America/Santiago
Persistent=true

[Install]
WantedBy=timers.target
UNIT
  systemctl daemon-reload
  systemctl enable --now centenario-real-respaldo.timer >/dev/null
  echo "PROGRAMADO diario $hora America/Santiago ($(systemctl show -p NextElapseUSecRealtime --value centenario-real-respaldo.timer))"
  exit 0
fi

set -a; # shellcheck disable=SC1090
. "$ENV_FILE"; set +a
export PMGM_REAL_STATE_DIR="${PMGM_REAL_STATE_DIR:-/var/lib/centenario-real}"
export PMGM_REAL_TLS_DIR="${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
BACKUP_DIR="${PMGM_REAL_BACKUP_DIR:-/var/backups/centenario-real}"
KEEP="${PMGM_REAL_BACKUP_KEEP:-7}"
compose=(docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file "$ENV_FILE" -f "$ROOT/infrastructure/real/docker-compose.real.yml")
[ -n "$("${compose[@]}" ps --status running -q postgres)" ] || die "postgres no está corriendo"
[ -n "$("${compose[@]}" ps --status running -q minio)" ] || die "silo no está corriendo"

stamp="$(date -u +%Y%m%dT%H%M%SZ)"
name="centenario-real-respaldo-$stamp"
install -d -m 700 -o root -g root "$BACKUP_DIR"
work="$(mktemp -d "$BACKUP_DIR/.tmp-XXXXXX")"
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/$name/silo"
chmod 700 "$work"

count_rows='select coalesce(sum((xpath($$/row/c/text()$$, query_to_xml(format($$select count(*) as c from %I.%I$$, table_schema, table_name), false, true, $$$$)))[1]::text::bigint),0) from information_schema.tables where table_type=$$BASE TABLE$$ and table_schema not in ($$pg_catalog$$,$$information_schema$$)'
declare -A rows
for db in pmgm pmgm_keycloak; do
  "${compose[@]}" exec -T postgres pg_dump -U pmgm_app -d "$db" -Fc --no-password </dev/null > "$work/$name/$db.dump" \
    || die "pg_dump de $db falló"
  rows[$db]="$("${compose[@]}" exec -T postgres psql -U pmgm_app -d "$db" -Atqc "$count_rows" </dev/null)"
done

uid="$(id -u)"
"${compose[@]}" run --rm --no-deps -T -u root -v "$work/$name/silo:/respaldo" --entrypoint /bin/sh minio-init -c '
  set -e
  mcli alias set b http://minio:9000 "$BACKUP_ACCESS_KEY" "$BACKUP_SECRET_KEY" >/dev/null
  mcli mirror --quiet --overwrite b/pmgm-documents /respaldo >/dev/null
  chown -R '"$uid"' /respaldo' </dev/null >/dev/null || die "copia de documentos de Silo falló"
objects="$(find "$work/$name/silo" -type f | wc -l)"

install -m 600 "$ENV_FILE" "$work/$name/real.env"
sha=""
[ -f "$ROOT/BUILD-INFO.txt" ] && sha="$(awk -F= '$1=="SOURCE_SHA"{print $2}' "$ROOT/BUILD-INFO.txt")"
[ -n "$sha" ] || sha="$(git -C "$ROOT" rev-parse HEAD 2>/dev/null || echo desconocido)"
python3 - "$work/$name" "$stamp" "$sha" "${rows[pmgm]}" "${rows[pmgm_keycloak]}" "$objects" <<'PY'
import hashlib, json, os, sys
base, stamp, sha, pmgm, kc, objects = sys.argv[1:]
files = {}
for root, _, names in os.walk(base):
    for n in sorted(names):
        p = os.path.join(root, n)
        rel = os.path.relpath(p, base)
        if rel == "MANIFEST.json":
            continue
        h = hashlib.sha256()
        with open(p, "rb") as f:
            for chunk in iter(lambda: f.read(1 << 20), b""):
                h.update(chunk)
        files[rel] = h.hexdigest()
manifest = {"formato": "centenario-real-respaldo-v1", "creado_utc": stamp, "source_sha": sha,
            "filas": {"pmgm": int(pmgm), "pmgm_keycloak": int(kc)}, "objetos_silo": int(objects),
            "archivos": files}
with open(os.path.join(base, "MANIFEST.json"), "w") as f:
    json.dump(manifest, f, indent=1, sort_keys=True)
PY

out="$BACKUP_DIR/$name.tar.gz"
tar -C "$work" -czf "$work/$name.tar.gz" "$name"
if [ -n "${PMGM_REAL_BACKUP_PASSPHRASE:-}" ]; then
  PASS="$PMGM_REAL_BACKUP_PASSPHRASE" openssl enc -aes-256-cbc -pbkdf2 -iter 600000 -salt \
    -pass env:PASS -in "$work/$name.tar.gz" -out "$work/$name.tar.gz.enc"
  out="$out.enc"; mv "$work/$name.tar.gz.enc" "$out"
else
  mv "$work/$name.tar.gz" "$out"
fi
chmod 600 "$out"
( cd "$BACKUP_DIR" && sha256sum "$(basename "$out")" > "$(basename "$out").sha256" && chmod 600 "$(basename "$out").sha256" )

# Retención: conserva los últimos $KEEP respaldos.
mapfile -t old < <(ls -1t "$BACKUP_DIR"/centenario-real-respaldo-*.tar.gz* 2>/dev/null | grep -v '\.sha256$' | tail -n +"$((KEEP + 1))")
for f in "${old[@]}"; do rm -f -- "$f" "$f.sha256"; done

echo "RESPALDO_OK $out filas_pmgm=${rows[pmgm]} filas_keycloak=${rows[pmgm_keycloak]} objetos_silo=$objects sha256=$(cut -c1-16 "$out.sha256")…"
if [ -f "$RCLONE_CONF" ]; then
  case "$out" in *.enc) ;; *) die "copia externa configurada, pero el respaldo NO está cifrado (falta PMGM_REAL_BACKUP_PASSPHRASE): no se sube" ;; esac
  command -v rclone >/dev/null || die "copia externa configurada, pero falta rclone"
  base="$(basename "$out")"
  rc copyto "$out" "respaldo:$base"
  rc copyto "$out.sha256" "respaldo:$base.sha256"
  remoto="$(rc lsjson "respaldo:$base" | python3 -c 'import json,sys; d=json.load(sys.stdin); print(d[0]["Size"] if d else -1)')"
  [ "$remoto" = "$(stat -c %s "$out")" ] || die "la copia externa no coincide en tamaño (local $(stat -c %s "$out"), remoto $remoto)"
  RKEEP="${PMGM_REAL_BACKUP_REMOTE_KEEP:-30}"
  mapfile -t viejos < <(rc lsf "respaldo:" --include 'centenario-real-respaldo-*.tar.gz.enc' | sort -r | tail -n +"$((RKEEP + 1))")
  for f in "${viejos[@]}"; do rc deletefile "respaldo:$f"; rc deletefile "respaldo:$f.sha256" 2>/dev/null || true; done
  echo "COPIA_EXTERNA_OK $base tamaño=$remoto conservados=$(rc lsf "respaldo:" --include 'centenario-real-respaldo-*.tar.gz.enc' | wc -l)"
else
  echo "GUARDAR FUERA DEL SERVIDOR: el respaldo incluye real.env (claves). Copiarlo a un destino seguro (o usar --conectar-drive)."
fi
