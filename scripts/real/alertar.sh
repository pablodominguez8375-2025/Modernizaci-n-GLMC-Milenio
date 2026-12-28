#!/usr/bin/env bash
# Proyecto Centenario — alerta por correo cuando falla el respaldo del servidor real (#1155).
#   bash scripts/real/alertar.sh "Asunto" [unidad-systemd]
# La lanza systemd (OnFailure=centenario-real-alerta@%n). Lee /etc/pmgm/alerta.conf (root 0600),
# que crea «respaldar.sh --configurar-alerta». Sin ese archivo no hace nada. Nunca imprime la clave.
# Destinatarios: se leen en cada alerta desde las cuentas del sistema (Keycloak, realm pmgm): el Máster
# (rol platform_superadmin) y los Superusuarios (pmgm_account_kind=superuser), habilitados y con un correo
# real (no *.invalid). Así siguen los cambios de cuentas sin tocar la configuración. Si no hay ninguno,
# la alerta va a la cuenta remitente del sistema, para que nunca se pierda.
set -euo pipefail
ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
CONF="${PMGM_REAL_ALERT_CONF:-/etc/pmgm/alerta.conf}"
[ -f "$CONF" ] || { echo "ALERTA_OMITIDA: no existe $CONF"; exit 0; }
[ "$(stat -c '%U:%a' "$CONF")" = "root:600" ] || { echo "ALERTA_BLOQUEADA: $CONF debe ser root y 0600" >&2; exit 1; }
# shellcheck disable=SC1090
. "$CONF"
destinatarios(){
  local sql="select distinct lower(u.email) from user_entity u join realm r on r.id = u.realm_id where r.name = 'pmgm' and u.enabled and u.email is not null and u.email not like '%.invalid' and (exists (select 1 from user_role_mapping m join keycloak_role k on k.id = m.role_id where m.user_id = u.id and k.name = 'platform_superadmin') or exists (select 1 from user_attribute a where a.user_id = u.id and a.name = 'pmgm_account_kind' and a.value = 'superuser')) order by 1"
  [ -f "$ENV_FILE" ] || return 0
  docker compose -p "$(. "$ENV_FILE"; echo "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}")" --env-file "$ENV_FILE" \
    -f "$ROOT/infrastructure/real/docker-compose.real.yml" exec -T postgres psql -U pmgm_app -d pmgm_keycloak -Atqc "$sql" </dev/null 2>/dev/null \
    | grep -E '^[^[:space:]@]+@[^[:space:]@]+$' || true
}
if [ "${1:-}" = --destinatarios ]; then destinatarios | wc -l; exit 0; fi
asunto="${1:-Alerta}"; unidad="${2:-}"
mapfile -t destinos < <(destinatarios)
nota=""
if [ "${#destinos[@]}" -eq 0 ]; then
  destinos=("$ALERTA_DE")
  nota="Aviso: ninguna cuenta Máster o Superusuario tiene un correo real; esta alerta va a la cuenta del sistema."
fi
ALERTA_PARA="$(IFS=,; echo "${destinos[*]}")"
host="$(hostname)"; ahora="$(TZ=America/Santiago date '+%Y-%m-%d %H:%M %Z')"
mensaje="$(mktemp)"; trap 'rm -f "$mensaje"' EXIT
{
  printf 'From: Servidor real Centenario <%s>\r\nTo: %s\r\n' "$ALERTA_DE" "$ALERTA_PARA"
  printf 'Subject: [Centenario real] %s\r\nContent-Type: text/plain; charset=UTF-8\r\n\r\n' "$asunto"
  printf 'Servidor: %s\r\nFecha: %s\r\n\r\n' "$host" "$ahora"
  [ -z "$nota" ] || printf '%s\r\n\r\n' "$nota"
  if [ -n "$unidad" ]; then
    printf 'Últimas líneas de %s (no contienen claves):\r\n\r\n' "$unidad"
    journalctl -u "$unidad" -n 30 --no-pager -o cat 2>/dev/null | sed 's/$/\r/' || true
  fi
  printf '\r\nRevise el servidor con: sudo journalctl -u centenario-real-respaldo -n 100\r\n'
} > "$mensaje"
opts=(--silent --show-error --max-time 60 --url "$ALERTA_URL" --mail-from "$ALERTA_DE" --upload-file "$mensaje")
case "$ALERTA_URL" in smtps://*) opts+=(--ssl-reqd) ;; smtp://*:587) opts+=(--ssl-reqd) ;; esac
for d in "${destinos[@]}"; do opts+=(--mail-rcpt "$d"); done
if [ -n "${ALERTA_USUARIO:-}" ]; then
  # La clave va por un archivo temporal de curl (-K), nunca en la línea de comandos.
  cfg="$(mktemp)"; chmod 600 "$cfg"; trap 'rm -f "$mensaje" "$cfg"' EXIT
  printf 'user = "%s:%s"\n' "$ALERTA_USUARIO" "$ALERTA_CLAVE" > "$cfg"
  opts+=(-K "$cfg")
fi
curl "${opts[@]}"
echo "ALERTA_ENVIADA a=${#destinos[@]} destinatario(s)${nota:+ (cuenta del sistema)}"
