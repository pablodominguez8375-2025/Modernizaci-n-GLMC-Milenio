#!/usr/bin/env bash
# Proyecto Centenario — verificación solo lectura del modo producción (#1155).
#   sudo bash scripts/real/verificar-produccion.sh
# Comprueba que el servidor real NO tiene usuarios de prueba, que el único usuario del realm
# es el Máster, que su clave inicial es temporal (hasta el primer ingreso) o ya fue cambiada,
# que el cliente web no acepta claves directas y que la consola de administración está cerrada.
# No cambia nada y no imprime secretos.
set -euo pipefail
trap 'echo "PRODUCCION_ERROR línea $LINENO (código $?)" >&2' ERR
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

# Lectura directa (solo SELECT) de la base de Keycloak: usuarios del realm pmgm y acciones pendientes.
sql="select u.username || '|' || coalesce(string_agg(r.required_action, ','), '') from user_entity u join realm m on m.id = u.realm_id left join user_required_action r on r.user_id = u.id where m.name = 'pmgm' and u.service_account_client_link is null group by u.username order by u.username"
"${compose[@]}" exec -T postgres psql -U pmgm_app -d pmgm_keycloak -Atqc "$sql" </dev/null > /tmp/pmgm-usuarios.txt || die "no se pudo consultar la base de Keycloak"
python3 - "${PMGM_REAL_MASTER_USERNAME:-admin}" /tmp/pmgm-usuarios.txt <<'PY' || { rm -f /tmp/pmgm-usuarios.txt; exit 1; }
import sys
rows = [l.strip().split("|", 1) for l in open(sys.argv[2]) if l.strip()]
names = [r[0] for r in rows]
master = sys.argv[1]
if names != [master]:
    print("PRODUCCION_FALLA: usuarios del realm = %d (se esperaba solo %s)" % (len(names), master), file=sys.stderr)
    sys.exit(1)
pending = "UPDATE_PASSWORD" in rows[0][1].split(",")
print("OK  único usuario del realm: %s; %s" % (master, "clave inicial temporal (pendiente de cambio)" if pending else "clave ya cambiada por el Máster"))
PY
rm -f /tmp/pmgm-usuarios.txt
echo "PRODUCCION_OK"
