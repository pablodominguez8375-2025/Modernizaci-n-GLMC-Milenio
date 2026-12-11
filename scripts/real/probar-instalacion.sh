#!/usr/bin/env bash
# Prueba funcional del servidor real ya instalado (#1155). Solo para VM de ensayo o CI:
# exige PMGM_REAL_SYNTHETIC_USERS=true. No imprime secretos ni tokens.
#   sudo bash scripts/real/probar-instalacion.sh
set -euo pipefail
ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
die(){ echo "PRUEBA_FALLA: $*" >&2; exit 1; }
[ "$(id -u)" = 0 ] || die "ejecutar con sudo"
set -a; # shellcheck disable=SC1090
. "$ENV_FILE"; set +a
[ "${PMGM_REAL_SYNTHETIC_USERS:-false}" = true ] || die "solo con usuarios sintéticos (VM de ensayo o CI)"
compose=(docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file "$ENV_FILE" -f "$ROOT/infrastructure/real/docker-compose.real.yml")
URL="$PMGM_REAL_PUBLIC_URL"
host="$(python3 -c 'import sys,urllib.parse as u;print(u.urlparse(sys.argv[1]).hostname)' "$URL")"
port="$(python3 -c 'import sys,urllib.parse as u;print(u.urlparse(sys.argv[1]).port or 443)' "$URL")"
c=(curl -sS --max-time 20 --resolve "$host:$port:127.0.0.1")
[ "${PMGM_REAL_TLS:-internal}" = acme ] || c+=(-k)

token(){
  "${c[@]}" -X POST "$URL/identity/realms/pmgm/protocol/openid-connect/token" \
    --data-urlencode grant_type=password --data-urlencode client_id=pmgm-web --data-urlencode scope=openid \
    --data-urlencode "username=$1" --data-urlencode "password=$2" \
    | python3 -c 'import json,sys;d=json.load(sys.stdin);print(d.get("access_token",""))'
}
code(){ "${c[@]}" -o /dev/null -w '%{http_code}' -H "Authorization: Bearer $1" -H 'Content-Type: application/json' -X POST -d '{}' "$URL/api/platform/bootstrap/initial-load/preview"; }

pass=0
"${c[@]}" -f -o /dev/null "$URL/health/ready" && { echo "OK  health/ready"; pass=$((pass+1)); } || die "health/ready"
iss="$("${c[@]}" "$URL/identity/realms/pmgm/.well-known/openid-configuration" | python3 -c 'import json,sys;print(json.load(sys.stdin)["issuer"])')"
[ "$iss" = "$URL/identity/realms/pmgm" ] && { echo "OK  issuer OIDC = Authentication__Issuer"; pass=$((pass+1)); } || die "issuer $iss"

synthetic="$(token qa.hermano1 "$PMGM_REAL_SYNTHETIC_USER_PASSWORD")"
[ -n "$synthetic" ] && { echo "OK  login usuario sintético"; pass=$((pass+1)); } || die "login sintético"
claims="$(printf %s "$synthetic" | cut -d. -f2 | tr '_-' '/+' | python3 -c 'import base64,json,sys;s=sys.stdin.read().strip();print(json.loads(base64.b64decode(s+"="*(-len(s)%4)))["iss"])')"
[ "$claims" = "$URL/identity/realms/pmgm" ] && { echo "OK  iss del token = emisor público"; pass=$((pass+1)); } || die "iss del token"
[ "$(code "$synthetic")" = 403 ] && { echo "OK  Carga inicial: no-Máster recibe 403"; pass=$((pass+1)); } || die "no-Máster no recibió 403"

master="$(token "${PMGM_REAL_MASTER_USERNAME:-admin}" "$PMGM_REAL_MASTER_PASSWORD")"
[ -n "$master" ] || die "login Máster (¿contraseña temporal? use PMGM_REAL_MASTER_PASSWORD_TEMPORARY=false en ensayo)"
mc="$(code "$master")"
case "$mc" in 401|403|404|5*) die "Carga inicial para el Máster devolvió $mc" ;; esac
echo "OK  Carga inicial: el Máster NO recibe 403 (HTTP $mc)"; pass=$((pass+1))

"${compose[@]}" run --rm --no-deps -T --entrypoint /bin/sh minio-init -c '
  set -e
  mcli alias set d http://minio:9000 "$DOCUMENT_ACCESS_KEY" "$DOCUMENT_SECRET_KEY" >/dev/null
  echo prueba-e2e-centenario | mcli pipe d/pmgm-documents/e2e/prueba.txt >/dev/null
  [ "$(mcli cat d/pmgm-documents/e2e/prueba.txt)" = prueba-e2e-centenario ]
  mcli rm d/pmgm-documents/e2e/prueba.txt >/dev/null
  if mcli mb d/bucket-no-permitido >/dev/null 2>&1; then exit 7; fi' </dev/null \
  && { echo "OK  Silo: usuario documental escribe/lee/borra y no crea buckets"; pass=$((pass+1)); } || die "Silo"

echo "PRUEBA_OK $pass/7"
