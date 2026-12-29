#!/usr/bin/env bash
# Proyecto Centenario — alerta por correo cuando falla el respaldo del servidor real (#1155).
#   bash scripts/real/alertar.sh "Asunto" [unidad-systemd]
#   bash scripts/real/alertar.sh --destinatarios      # cuántos destinatarios automáticos hay
#
# La lanza systemd (OnFailure=centenario-real-alerta@%n). NO tiene configuración propia:
# - Envía con el MISMO correo que el software (Parámetros del sistema › Correo electrónico):
#   servidor, puerto, seguridad, cuenta remitente y la clave de aplicación guardada cifrada en la base
#   (se descifra con PMGM_SMTP_ENCRYPTION_KEY de real.env, como lo hace la API).
# - Destinatarios: el Máster (rol platform_superadmin) y los Superusuarios (pmgm_account_kind=superuser)
#   habilitados y con correo real (no *.invalid), leídos de Keycloak en cada alerta. Si no hay ninguno,
#   va a la cuenta remitente del sistema, para que nunca se pierda.
# Si el correo del software no está configurado, no envía nada (queda en el registro). Nunca imprime la clave.
set -euo pipefail
ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
[ -f "$ENV_FILE" ] || { echo "ALERTA_OMITIDA: no existe $ENV_FILE"; exit 0; }
set -a; # shellcheck disable=SC1090
. "$ENV_FILE"; set +a
export PMGM_REAL_STATE_DIR="${PMGM_REAL_STATE_DIR:-/var/lib/centenario-real}"
export PMGM_REAL_TLS_DIR="${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
compose=(docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file "$ENV_FILE" -f "$ROOT/infrastructure/real/docker-compose.real.yml")
psqlq(){ "${compose[@]}" exec -T postgres psql -U pmgm_app -d "$1" -Atqc "$2" </dev/null 2>/dev/null; }

destinatarios(){
  psqlq pmgm_keycloak "select distinct lower(u.email) from user_entity u join realm r on r.id = u.realm_id where r.name = 'pmgm' and u.enabled and u.email is not null and u.email not like '%.invalid' and (exists (select 1 from user_role_mapping m join keycloak_role k on k.id = m.role_id where m.user_id = u.id and k.name = 'platform_superadmin') or exists (select 1 from user_attribute a where a.user_id = u.id and a.name = 'pmgm_account_kind' and a.value = 'superuser')) order by 1" \
    | grep -E '^[^[:space:]@]+@[^[:space:]@]+$' || true
}
if [ "${1:-}" = --destinatarios ]; then destinatarios | wc -l; exit 0; fi

# Correo del software: valor vigente de cada parámetro (igual que GoogleSmtpPolicy en la API).
valor(){
  psqlq pmgm "select \"Value\" from core.institutional_rule_settings where \"Code\" = '$1' and \"Status\" = 'active' and \"EffectiveFrom\" <= (now() at time zone 'America/Santiago')::date and (\"EffectiveTo\" is null or \"EffectiveTo\" >= (now() at time zone 'America/Santiago')::date) order by \"EffectiveFrom\" desc, \"CreatedAtUtc\" desc limit 1" || true
}
host="$(valor system.mail.smtp_host)"; port="$(valor system.mail.smtp_port)"; seguridad="$(valor system.mail.security)"
remitente="$(valor system.mail.sender_address)"; nombre="$(valor system.mail.sender_name)"; secreto="$(valor system.mail.smtp_secret.protected)"
[ -n "$host" ] && [ -n "$remitente" ] && [ -n "$secreto" ] \
  || { echo "ALERTA_OMITIDA: el correo del software no está configurado (Parámetros del sistema › Correo electrónico)"; exit 0; }
port="${port:-587}"; seguridad="${seguridad:-STARTTLS}"; nombre="${nombre:-Gran Logia Mixta de Chile}"
[ -n "${PMGM_SMTP_ENCRYPTION_KEY:-}" ] || { echo "ALERTA_BLOQUEADA: falta PMGM_SMTP_ENCRYPTION_KEY en $ENV_FILE" >&2; exit 1; }
python3 -c 'import cryptography' 2>/dev/null || { echo "ALERTA_BLOQUEADA: falta python3-cryptography (sudo apt-get install -y python3-cryptography)" >&2; exit 1; }

asunto="${1:-Alerta}"; unidad="${2:-}"
mapfile -t destinos < <(destinatarios)
nota=""
if [ "${#destinos[@]}" -eq 0 ]; then
  destinos=("$remitente")
  nota="Aviso: ninguna cuenta Máster o Superusuario tiene un correo real; esta alerta va a la cuenta del sistema."
fi
para="$(IFS=,; echo "${destinos[*]}")"
servidor="$(hostname)"; ahora="$(TZ=America/Santiago date '+%Y-%m-%d %H:%M %Z')"
tmpd="$(mktemp -d)"; chmod 700 "$tmpd"; trap 'rm -rf "$tmpd"' EXIT
{
  printf 'From: %s <%s>\r\nTo: %s\r\n' "$nombre" "$remitente" "$para"
  printf 'Subject: [Centenario real] %s\r\nContent-Type: text/plain; charset=UTF-8\r\n\r\n' "$asunto"
  printf 'Servidor: %s\r\nFecha: %s\r\n\r\n' "$servidor" "$ahora"
  [ -z "$nota" ] || printf '%s\r\n\r\n' "$nota"
  if [ -n "$unidad" ]; then
    printf 'Últimas líneas de %s (no contienen claves):\r\n\r\n' "$unidad"
    journalctl -u "$unidad" -n 30 --no-pager -o cat 2>/dev/null | sed 's/$/\r/' || true
  fi
  printf '\r\nRevise el servidor con: sudo journalctl -u centenario-real-respaldo -n 100\r\n'
} > "$tmpd/mensaje"
# La clave se descifra (AES-256-GCM, formato «g1:» de SystemMailCredentialVault) directo a un archivo
# de configuración de curl 0600: nunca pasa por la línea de comandos ni por la pantalla.
( umask 077; printf %s "$secreto" | PMGM_U="$remitente" python3 -c '
import base64, os, sys
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
v = sys.stdin.read().strip()
assert v.startswith("g1:"), "formato de secreto desconocido"
p = base64.b64decode(v[3:]); key = base64.b64decode(os.environ["PMGM_SMTP_ENCRYPTION_KEY"])
clave = AESGCM(key).decrypt(p[:12], p[28:] + p[12:28], b"PMGM-SMTP-GOOGLE-V1").decode()
q = lambda s: s.replace("\\", "\\\\").replace("\"", "\\\"")
print("user = \"%s:%s\"" % (q(os.environ["PMGM_U"]), q(clave)))
' > "$tmpd/curl.cfg" ) || { echo "ALERTA_BLOQUEADA: no se pudo descifrar la clave del correo del software" >&2; exit 1; }
unset secreto
case "$seguridad" in
  STARTTLS) url="smtp://$host:$port"; tls=(--ssl-reqd) ;;
  SSL|SSL/TLS|TLS) url="smtps://$host:$port"; tls=(--ssl-reqd) ;;
  *) url="smtp://$host:$port"; tls=() ;;   # solo pruebas locales
esac
opts=(--silent --show-error --max-time 60 --url "$url" "${tls[@]}" --mail-from "$remitente" --upload-file "$tmpd/mensaje" -K "$tmpd/curl.cfg")
for d in "${destinos[@]}"; do opts+=(--mail-rcpt "$d"); done
curl "${opts[@]}"
echo "ALERTA_ENVIADA a=${#destinos[@]} destinatario(s)${nota:+ (cuenta del sistema)} via=$host:$port"
