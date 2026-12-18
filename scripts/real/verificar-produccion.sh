#!/usr/bin/env bash
# Proyecto Centenario — verificación solo lectura del modo producción (#1155).
#   sudo bash scripts/real/verificar-produccion.sh
# Comprueba que el servidor real NO tiene usuarios de prueba, que el único usuario del realm
# es el Máster, que su clave inicial es temporal (hasta el primer ingreso) o ya fue cambiada,
# que el cliente web no acepta claves directas y que la consola de administración está cerrada.
# No cambia nada y no imprime secretos.
set -euo pipefail
ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
die(){ echo "PRODUCCION_FALLA: $*" >&2; exit 1; }
[ "$(id -u)" = 0 ] || die "ejecutar con sudo"
set -a; # shellcheck disable=SC1090
. "$ENV_FILE"; set +a
export PMGM_REAL_STATE_DIR="${PMGM_REAL_STATE_DIR:-/var/lib/centenario-real}"
export PMGM_REAL_TLS_DIR="${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
compose=(docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file "$ENV_FILE" -f "$ROOT/infrastructure/real/docker-compose.real.yml")
URL="$PMGM_REAL_PUBLIC_URL"
host="$(python3 -c 'import sys,urllib.parse as u;print(u.urlparse(sys.argv[1]).hostname)' "$URL")"
port="$(python3 -c 'import sys,urllib.parse as u;print(u.urlparse(sys.argv[1]).port or 443)' "$URL")"
c=(curl -sS --max-time 20 --resolve "$host:$port:127.0.0.1")
[ "${PMGM_REAL_TLS:-internal}" = acme ] || c+=(-k)

[ "${PMGM_REAL_SYNTHETIC_USERS:-false}" = false ] || die "PMGM_REAL_SYNTHETIC_USERS no está en false"
echo "OK  configuración sin usuarios de prueba"

"${c[@]}" -f -o /dev/null "$URL/health/ready" || die "health/ready"
echo "OK  health/ready"

grant="$("${c[@]}" -X POST "$URL/identity/realms/pmgm/protocol/openid-connect/token" \
  --data-urlencode grant_type=password --data-urlencode client_id=pmgm-web \
  --data-urlencode "username=${PMGM_REAL_MASTER_USERNAME:-admin}" --data-urlencode "password=$PMGM_REAL_MASTER_PASSWORD" \
  | python3 -c 'import json,sys;d=json.load(sys.stdin);print("TOKEN" if d.get("access_token") else d.get("error",""))')"
[ "$grant" != TOKEN ] || die "el cliente web entregó un token con clave directa"
echo "OK  el cliente web no acepta clave directa ($grant)"

code="$("${c[@]}" -o /dev/null -w '%{http_code}' "$URL/identity/admin/")"
[ "$code" = 404 ] || die "la consola de administración responde $code"
echo "OK  consola de administración cerrada desde afuera (404)"

"${compose[@]}" exec -T -e KCPW="$PMGM_REAL_KEYCLOAK_ADMIN_PASSWORD" keycloak sh -c '
  /opt/keycloak/bin/kcadm.sh config credentials --config /tmp/kcadm.config --server http://localhost:8080/identity \
    --realm master --user kc-admin-interno --password "$KCPW" >/dev/null 2>&1 || exit 3
  /opt/keycloak/bin/kcadm.sh get users --config /tmp/kcadm.config -r pmgm --fields username,requiredActions
  rm -f /tmp/kcadm.config' </dev/null > /tmp/pmgm-usuarios.json || die "no se pudo consultar Keycloak"
python3 - "${PMGM_REAL_MASTER_USERNAME:-admin}" < /tmp/pmgm-usuarios.json <<'PY' || exit 1
import json, sys
users = json.load(sys.stdin)
names = sorted(u["username"] for u in users)
master = sys.argv[1]
if names != [master]:
    print("PRODUCCION_FALLA: usuarios del realm = %d (se esperaba solo %s)" % (len(names), master), file=sys.stderr)
    sys.exit(1)
pending = "UPDATE_PASSWORD" in (users[0].get("requiredActions") or [])
print("OK  único usuario del realm: %s; %s" % (master, "clave inicial temporal (pendiente de cambio)" if pending else "clave ya cambiada por el Máster"))
PY
rm -f /tmp/pmgm-usuarios.json
echo "PRODUCCION_OK"
