#!/usr/bin/env bash
# Proyecto Centenario — respaldo del servidor real (#1155).
#
#   sudo bash scripts/real/respaldar.sh                      # crea un respaldo completo
#   sudo bash scripts/real/respaldar.sh --programar 03:30    # respaldo diario con systemd (hora local)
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

if [ "${1:-}" = --programar ]; then
  hora="${2:-03:30}"
  [[ "$hora" =~ ^([01][0-9]|2[0-3]):[0-5][0-9]$ ]] || die "hora inválida (HH:MM)"
  cat > /etc/systemd/system/centenario-real-respaldo.service <<UNIT
[Unit]
Description=Proyecto Centenario - respaldo del servidor real
After=docker.service
Requires=docker.service

[Service]
Type=oneshot
Environment=PMGM_REAL_ENV_FILE=$ENV_FILE
ExecStart=/usr/bin/env bash $ROOT/scripts/real/respaldar.sh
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
echo "GUARDAR FUERA DEL SERVIDOR: el respaldo incluye real.env (claves). Copiarlo a un destino seguro."
