#!/usr/bin/env bash
# Proyecto Centenario — restauración del servidor real desde un respaldo de respaldar.sh (#1155).
#
#   sudo bash scripts/real/restaurar.sh /ruta/centenario-real-respaldo-AAAAMMDDTHHMMSSZ.tar.gz[.enc]
#
# Sirve para una VM limpia (recuperación ante desastre) o para volver atrás en el mismo servidor:
#  1. verifica la huella y el MANIFEST del respaldo;
#  2. instala su real.env en /etc/pmgm si no existe (si existe, debe ser idéntico);
#  3. ejecuta instalar.sh (deja el stack arriba con las mismas claves);
#  4. detiene api, web y keycloak; restaura pmgm y pmgm_keycloak; repone los documentos de Silo;
#  5. levanta todo y comprueba filas, objetos, /health/ready y el emisor OIDC.
# Archivo cifrado: definir PMGM_REAL_BACKUP_PASSPHRASE en el entorno de sudo (no en el chat).
set -euo pipefail
trap 'echo "RESTAURACION_ERROR línea $LINENO (código $?)" >&2' ERR

ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
die(){ echo "RESTAURACION_BLOQUEADA: $*" >&2; exit 1; }
step(){ echo; echo "== $*"; }
[ "$(id -u)" = 0 ] || die "ejecutar con sudo"
bundle="${1:-}"
[ -f "$bundle" ] || die "uso: restaurar.sh /ruta/al/respaldo.tar.gz[.enc]"

step "1/5 Verificando el respaldo"
if [ -f "$bundle.sha256" ]; then
  ( cd "$(dirname "$bundle")" && sha256sum -c --quiet "$(basename "$bundle").sha256" ) || die "la huella sha256 no coincide"
  echo "HUELLA_OK"
fi
work="$(mktemp -d /var/tmp/centenario-restaurar-XXXXXX)"
trap 'rm -rf "$work"' EXIT
chmod 700 "$work"
case "$bundle" in
  *.enc)
    [ -n "${PMGM_REAL_BACKUP_PASSPHRASE:-}" ] || die "respaldo cifrado: falta PMGM_REAL_BACKUP_PASSPHRASE"
    PASS="$PMGM_REAL_BACKUP_PASSPHRASE" openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -pass env:PASS \
      -in "$bundle" | tar -C "$work" -xzf - || die "no se pudo descifrar el respaldo" ;;
  *) tar -C "$work" -xzf "$bundle" ;;
esac
dir="$(find "$work" -mindepth 1 -maxdepth 1 -type d -name 'centenario-real-respaldo-*' | head -1)"
[ -n "$dir" ] && [ -f "$dir/MANIFEST.json" ] || die "el archivo no es un respaldo del servidor real"
python3 - "$dir" <<'PY' || die "el MANIFEST no coincide con los archivos"
import hashlib, json, os, sys
base = sys.argv[1]
m = json.load(open(os.path.join(base, "MANIFEST.json")))
assert m["formato"] == "centenario-real-respaldo-v1"
for rel, want in m["archivos"].items():
    h = hashlib.sha256()
    with open(os.path.join(base, rel), "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    assert h.hexdigest() == want, rel
print("MANIFEST_OK creado=%s sha=%s filas=%s objetos=%s" % (m["creado_utc"], m["source_sha"][:12], m["filas"], m["objetos_silo"]))
PY

step "2/5 Archivo de configuración protegido"
if [ -f "$ENV_FILE" ]; then
  cmp -s "$ENV_FILE" "$dir/real.env" || die "$ENV_FILE existe y es distinto del respaldo; restaure en una VM limpia o reemplácelo a mano"
  echo "ENV_IDENTICO"
else
  install -d -m 750 -o root -g root "$(dirname "$ENV_FILE")"
  install -m 600 -o root -g root "$dir/real.env" "$ENV_FILE"
  echo "ENV_INSTALADO $ENV_FILE"
fi

step "3/5 Instalando el stack con las mismas claves"
PMGM_REAL_ENV_FILE="$ENV_FILE" bash "$ROOT/scripts/real/instalar.sh" </dev/null

set -a; # shellcheck disable=SC1090
. "$ENV_FILE"; set +a
export PMGM_REAL_STATE_DIR="${PMGM_REAL_STATE_DIR:-/var/lib/centenario-real}"
export PMGM_REAL_TLS_DIR="${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
compose=(docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file "$ENV_FILE" -f "$ROOT/infrastructure/real/docker-compose.real.yml")

step "4/5 Restaurando bases y documentos"
"${compose[@]}" stop api web keycloak </dev/null
for db in pmgm pmgm_keycloak; do
  "${compose[@]}" exec -T postgres psql -U pmgm_app -d postgres -Atqc \
    "select pg_terminate_backend(pid) from pg_stat_activity where datname='$db' and pid<>pg_backend_pid()" </dev/null >/dev/null
  "${compose[@]}" exec -T postgres pg_restore -U pmgm_app -d "$db" --clean --if-exists --single-transaction --exit-on-error \
    < "$dir/$db.dump" || die "pg_restore de $db falló (base sin cambios: transacción única)"
  echo "BASE_RESTAURADA $db"
done
"${compose[@]}" run --rm --no-deps -T -u root -v "$dir/silo:/respaldo:ro" --entrypoint /bin/sh minio-init -c '
  set -e
  mcli alias set b http://minio:9000 "$BACKUP_ACCESS_KEY" "$BACKUP_SECRET_KEY" >/dev/null
  mcli mirror --quiet --overwrite /respaldo b/pmgm-documents >/dev/null' </dev/null >/dev/null || die "reposición de documentos falló"
echo "DOCUMENTOS_REPUESTOS"

step "5/5 Levantando y verificando"
"${compose[@]}" up -d api web keycloak </dev/null >/dev/null
count_rows='select coalesce(sum((xpath($$/row/c/text()$$, query_to_xml(format($$select count(*) as c from %I.%I$$, table_schema, table_name), false, true, $$$$)))[1]::text::bigint),0) from information_schema.tables where table_type=$$BASE TABLE$$ and table_schema not in ($$pg_catalog$$,$$information_schema$$)'
for db in pmgm pmgm_keycloak; do
  got="$("${compose[@]}" exec -T postgres psql -U pmgm_app -d "$db" -Atqc "$count_rows" </dev/null)"
  want="$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["filas"][sys.argv[2]])' "$dir/MANIFEST.json" "$db")"
  # Keycloak y la API escriben sesiones o auditoría al arrancar: se admite crecer, nunca perder filas.
  [ "$got" -ge "$want" ] || die "$db tiene $got filas, el respaldo tenía $want"
  echo "FILAS_OK $db respaldo=$want ahora=$got"
done
host="$(python3 -c 'import os,urllib.parse as u;print(u.urlparse(os.environ["PMGM_REAL_PUBLIC_URL"]).hostname)')"
port="$(python3 -c 'import os,urllib.parse as u;print(u.urlparse(os.environ["PMGM_REAL_PUBLIC_URL"]).port or 443)')"
c=(curl -fsS --max-time 10 --resolve "$host:$port:127.0.0.1")
[ "${PMGM_REAL_TLS:-internal}" = acme ] || c+=(-k)
ok=false
for _ in $(seq 1 60); do "${c[@]}" -o /dev/null "$PMGM_REAL_PUBLIC_URL/health/ready" 2>/dev/null && { ok=true; break; }; sleep 5; done
[ "$ok" = true ] || die "/health/ready no respondió tras restaurar"
iss=""
for _ in $(seq 1 60); do
  iss="$("${c[@]}" "$PMGM_REAL_PUBLIC_URL/identity/realms/pmgm/.well-known/openid-configuration" 2>/dev/null | python3 -c 'import json,sys;print(json.load(sys.stdin)["issuer"])' 2>/dev/null)" && break
  sleep 5
done
[ "$iss" = "$PMGM_REAL_PUBLIC_URL/identity/realms/pmgm" ] || die "issuer OIDC distinto tras restaurar"
objects="$("${compose[@]}" run --rm --no-deps -T --entrypoint /bin/sh minio-init -c '
  mcli alias set b http://minio:9000 "$BACKUP_ACCESS_KEY" "$BACKUP_SECRET_KEY" >/dev/null
  mcli ls --recursive b/pmgm-documents | wc -l' </dev/null)"
want_obj="$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["objetos_silo"])' "$dir/MANIFEST.json")"
[ "$objects" -ge "$want_obj" ] || die "Silo tiene $objects objetos, el respaldo tenía $want_obj"
echo "RESTAURACION_OK objetos_silo=$objects url=$PMGM_REAL_PUBLIC_URL"
