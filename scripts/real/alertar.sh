#!/usr/bin/env bash
# Proyecto Centenario — alerta por correo cuando falla el respaldo del servidor real (#1155).
#   bash scripts/real/alertar.sh "Asunto" [unidad-systemd]
# La lanza systemd (OnFailure=centenario-real-alerta@%n). Lee /etc/pmgm/alerta.conf (root 0600),
# que crea «respaldar.sh --configurar-alerta». Sin ese archivo no hace nada. Nunca imprime la clave.
set -euo pipefail
CONF="${PMGM_REAL_ALERT_CONF:-/etc/pmgm/alerta.conf}"
[ -f "$CONF" ] || { echo "ALERTA_OMITIDA: no existe $CONF"; exit 0; }
[ "$(stat -c '%U:%a' "$CONF")" = "root:600" ] || { echo "ALERTA_BLOQUEADA: $CONF debe ser root y 0600" >&2; exit 1; }
# shellcheck disable=SC1090
. "$CONF"
asunto="${1:-Alerta}"; unidad="${2:-}"
host="$(hostname)"; ahora="$(TZ=America/Santiago date '+%Y-%m-%d %H:%M %Z')"
mensaje="$(mktemp)"; trap 'rm -f "$mensaje"' EXIT
{
  printf 'From: Servidor real Centenario <%s>\r\nTo: %s\r\n' "$ALERTA_DE" "$ALERTA_PARA"
  printf 'Subject: [Centenario real] %s\r\nContent-Type: text/plain; charset=UTF-8\r\n\r\n' "$asunto"
  printf 'Servidor: %s\r\nFecha: %s\r\n\r\n' "$host" "$ahora"
  if [ -n "$unidad" ]; then
    printf 'Últimas líneas de %s (no contienen claves):\r\n\r\n' "$unidad"
    journalctl -u "$unidad" -n 30 --no-pager -o cat 2>/dev/null | sed 's/$/\r/' || true
  fi
  printf '\r\nRevise el servidor con: sudo journalctl -u centenario-real-respaldo -n 100\r\n'
} > "$mensaje"
opts=(--silent --show-error --max-time 60 --url "$ALERTA_URL" --mail-from "$ALERTA_DE" --upload-file "$mensaje")
case "$ALERTA_URL" in smtps://*) opts+=(--ssl-reqd) ;; smtp://*:587) opts+=(--ssl-reqd) ;; esac
IFS=',' read -r -a destinos <<< "$ALERTA_PARA"
for d in "${destinos[@]}"; do opts+=(--mail-rcpt "$(echo "$d" | tr -d ' ')"); done
if [ -n "${ALERTA_USUARIO:-}" ]; then
  # La clave va por un archivo temporal de curl (-K), nunca en la línea de comandos.
  cfg="$(mktemp)"; chmod 600 "$cfg"; trap 'rm -f "$mensaje" "$cfg"' EXIT
  printf 'user = "%s:%s"\n' "$ALERTA_USUARIO" "$ALERTA_CLAVE" > "$cfg"
  opts+=(-K "$cfg")
fi
curl "${opts[@]}"
echo "ALERTA_ENVIADA a=$(echo "$ALERTA_PARA" | tr -cd ',' | wc -c | awk '{print $1+1}') destinatario(s)"
