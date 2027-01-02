#!/usr/bin/env bash
# Proyecto Centenario — instalador del servidor real (#1155).
#
#   sudo bash scripts/real/instalar.sh --generar-env https://HOST   # 1 vez: crea /etc/pmgm/real.env
#   sudo bash scripts/real/instalar.sh                              # instala o re-aplica (idempotente)
#   sudo bash scripts/real/instalar.sh --verificar                  # solo comprobaciones, no cambia nada
#
# Requiere Ubuntu con Docker y Compose v2 y salida a internet (pull/build).
# Nunca imprime secretos. No usar en glmdch: allí rige el perfil centenario-qa-lab2.
set -euo pipefail

ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)"
ENV_FILE="${PMGM_REAL_ENV_FILE:-/etc/pmgm/real.env}"
COMPOSE_FILE="$ROOT/infrastructure/real/docker-compose.real.yml"
MODE=install
NEW_URL=""

die(){ echo "INSTALAR_BLOQUEADO: $*" >&2; exit 1; }
step(){ echo; echo "== $*"; }

while [ "$#" -gt 0 ]; do
  case "$1" in
    --generar-env) MODE=generate; NEW_URL="${2:-}"; shift 2 || die "falta la URL https://HOST" ;;
    --verificar) MODE=verify; shift ;;
    --env) ENV_FILE="${2:?falta ruta}"; shift 2 ;;
    -h|--help) sed -n 2,9p "$0"; exit 0 ;;
    *) die "argumento no reconocido: $1" ;;
  esac
done

[ "$(id -u)" = 0 ] || die "ejecutar con sudo"

secret(){ openssl rand -base64 48 | tr -dc 'A-Za-z0-9' | cut -c1-32; }
# Cumple la política del realm (14+, dígito, minúscula, mayúscula, especial) sin caracteres
# que el archivo .env o Compose interpreten ($, comillas, espacios).
kc_password(){ printf '%s-Kc7%s' "$(secret | cut -c1-12)" "$(secret | cut -c1-12)"; }
kc_policy(){ printf %s "$1" | python3 -c 'import re,sys;p=sys.stdin.read();sys.exit(0 if len(p)>=14 and all(re.search(r,p) for r in (r"\d",r"[a-z]",r"[A-Z]",r"[^A-Za-z0-9]")) and not re.search(r"[$\x27\"`\s\\]",p) else 1)'; }

generate_env(){
  [ -n "$NEW_URL" ] || die "uso: --generar-env https://HOST"
  [ ! -e "$ENV_FILE" ] || die "$ENV_FILE ya existe; no se sobrescribe"
  case "$NEW_URL" in https://*) ;; *) die "la URL debe empezar con https://" ;; esac
  install -d -m 750 -o root -g root "$(dirname "$ENV_FILE")"
  local tmp; tmp="$(mktemp)"; chmod 600 "$tmp"
  sed -e "s|^PMGM_REAL_PUBLIC_URL=.*|PMGM_REAL_PUBLIC_URL=${NEW_URL%/}|" \
      -e "s|^PMGM_REAL_MASTER_SUBJECT=.*|PMGM_REAL_MASTER_SUBJECT=$(python3 -c 'import uuid;print(uuid.uuid4())')|" \
      -e "s|^PMGM_REAL_INITIAL_LOAD_RECEIPT_SECRET=.*|PMGM_REAL_INITIAL_LOAD_RECEIPT_SECRET=$(openssl rand -base64 32)|" \
      "$ROOT/infrastructure/real/real.env.example" > "$tmp"
  local key
  sed -i "s|^PMGM_REAL_MASTER_PASSWORD=.*|PMGM_REAL_MASTER_PASSWORD=$(kc_password)|" "$tmp"
  for key in DB_ADMIN_PASSWORD KC_DB_PASSWORD RUNTIME_DB_PASSWORD MIGRATOR_DB_PASSWORD \
             REPORT_DB_PASSWORD KEYCLOAK_ADMIN_PASSWORD STORAGE_ADMIN_PASSWORD DOCUMENT_SECRET_KEY BACKUP_SECRET_KEY; do
    sed -i "s|^PMGM_REAL_${key}=.*|PMGM_REAL_${key}=$(secret)|" "$tmp"
  done
  sed -i -e "s|^PMGM_REAL_STORAGE_ADMIN_USER=.*|PMGM_REAL_STORAGE_ADMIN_USER=silo-raiz-$(secret | cut -c1-8)|" \
         -e "s|^PMGM_REAL_DOCUMENT_ACCESS_KEY=.*|PMGM_REAL_DOCUMENT_ACCESS_KEY=pmgm-docs-$(secret | cut -c1-8)|" \
         -e "s|^PMGM_REAL_BACKUP_ACCESS_KEY=.*|PMGM_REAL_BACKUP_ACCESS_KEY=pmgm-backup-$(secret | cut -c1-8)|" "$tmp"
  # Clave AES-256 con que la API cifra en la base la contraseña SMTP que se carga desde la interfaz.
  sed -i "s|^PMGM_SMTP_ENCRYPTION_KEY=.*|PMGM_SMTP_ENCRYPTION_KEY=$(openssl rand -base64 32)|" "$tmp"
  # Cliente de servicio con que la API administra las cuentas en Keycloak (crear, correo, estado).
  sed -i -e "s|^PMGM_ACCOUNT_CLIENT_SECRET=.*|PMGM_ACCOUNT_CLIENT_SECRET=$(secret)|" \
         -e "s|^PMGM_ACCOUNT_IDENTITY_URL=.*|PMGM_ACCOUNT_IDENTITY_URL=http://keycloak:8080/identity|" \
         -e "s|^PMGM_ACCOUNT_ISSUER=.*|PMGM_ACCOUNT_ISSUER=${NEW_URL%/}/identity/realms/pmgm|" "$tmp"
  install -m 600 -o root -g root "$tmp" "$ENV_FILE"; rm -f "$tmp"
  echo "ENV_CREADO $ENV_FILE (root 0600, secretos aleatorios, no se muestran)"
  echo "RESPALDAR: copie $ENV_FILE a Bitwarden como nota segura antes de instalar."
}

# real.env creados antes de que existiera la clave del correo: se agrega una sola vez, al instalar
# (nunca con --verificar). Se guarda dentro de real.env, que va en cada respaldo.
ensure_smtp_key(){
  [ -f "$ENV_FILE" ] || return 0
  grep -q '^PMGM_SMTP_ENCRYPTION_KEY=.\+' "$ENV_FILE" && return 0
  sed -i '/^PMGM_SMTP_ENCRYPTION_KEY=/d' "$ENV_FILE"
  printf 'PMGM_SMTP_ENCRYPTION_KEY=%s\n' "$(openssl rand -base64 32)" >> "$ENV_FILE"
  echo "SMTP_KEY_CREADA (no se muestra; RESPALDAR: actualizar la copia de $ENV_FILE en Bitwarden)"
}

# real.env creados antes de que el instalador configurara la administración de cuentas: se completan una
# sola vez al instalar (nunca con --verificar). Sin esto la API no puede crear cuentas ni cambiar correos.
ensure_account_admin(){
  [ -f "$ENV_FILE" ] || return 0
  local url changed=false
  url="$(sed -n 's/^PMGM_REAL_PUBLIC_URL=//p' "$ENV_FILE" | tail -1)"; url="${url%/}"
  set_if_empty(){
    grep -q "^$1=.\+" "$ENV_FILE" && return 0
    sed -i "/^$1=/d" "$ENV_FILE"; printf '%s=%s\n' "$1" "$2" >> "$ENV_FILE"; changed=true
  }
  set_if_empty PMGM_ACCOUNT_CLIENT_ID pmgm-account-admin
  set_if_empty PMGM_ACCOUNT_CLIENT_SECRET "$(secret)"
  set_if_empty PMGM_ACCOUNT_IDENTITY_URL http://keycloak:8080/identity
  set_if_empty PMGM_ACCOUNT_ISSUER "$url/identity/realms/pmgm"
  [ "$changed" = false ] || echo "CUENTAS_CONFIG_CREADA (no se muestra; RESPALDAR: actualizar la copia de $ENV_FILE en Bitwarden)"
}

check_env(){
  [ -f "$ENV_FILE" ] || die "no existe $ENV_FILE (use --generar-env)"
  [ "$(stat -c '%U:%a' "$ENV_FILE")" = "root:600" ] || die "$ENV_FILE debe ser root y 0600"
  ! grep -q 'REEMPLAZAR' "$ENV_FILE" || die "quedan valores REEMPLAZAR_* en $ENV_FILE"
  set -a; # shellcheck disable=SC1090
  . "$ENV_FILE"; set +a
  local var val
  for var in PMGM_REAL_MASTER_PASSWORD PMGM_REAL_DB_ADMIN_PASSWORD PMGM_REAL_KC_DB_PASSWORD PMGM_REAL_RUNTIME_DB_PASSWORD \
             PMGM_REAL_MIGRATOR_DB_PASSWORD PMGM_REAL_REPORT_DB_PASSWORD PMGM_REAL_KEYCLOAK_ADMIN_PASSWORD \
             PMGM_REAL_STORAGE_ADMIN_PASSWORD PMGM_REAL_DOCUMENT_SECRET_KEY PMGM_REAL_BACKUP_SECRET_KEY; do
    val="${!var:-}"; [ "${#val}" -ge 20 ] || die "$var debe tener al menos 20 caracteres"
  done
  if [ -n "${PMGM_SMTP_ENCRYPTION_KEY:-}" ]; then
    [ "$(printf %s "$PMGM_SMTP_ENCRYPTION_KEY" | base64 -d 2>/dev/null | wc -c)" = 32 ] || die "PMGM_SMTP_ENCRYPTION_KEY debe ser base64 de 32 bytes"
  fi
  kc_policy "$PMGM_REAL_MASTER_PASSWORD" || die "PMGM_REAL_MASTER_PASSWORD no cumple la política del realm (14+, dígito, minúscula, mayúscula, especial; sin $ ni comillas)"
  local dups
  dups="$(for var in PMGM_REAL_MASTER_PASSWORD PMGM_REAL_DB_ADMIN_PASSWORD PMGM_REAL_KC_DB_PASSWORD PMGM_REAL_RUNTIME_DB_PASSWORD \
             PMGM_REAL_MIGRATOR_DB_PASSWORD PMGM_REAL_REPORT_DB_PASSWORD PMGM_REAL_KEYCLOAK_ADMIN_PASSWORD \
             PMGM_REAL_STORAGE_ADMIN_PASSWORD PMGM_REAL_DOCUMENT_SECRET_KEY PMGM_REAL_BACKUP_SECRET_KEY; do printf '%s\n' "${!var}"; done | sort | uniq -d | wc -l)"
  [ "$dups" = 0 ] || die "hay secretos repetidos entre servicios"
  if [ "${PMGM_REAL_SYNTHETIC_USERS:-false}" = true ]; then
    kc_policy "${PMGM_REAL_SYNTHETIC_USER_PASSWORD:-}" || die "PMGM_REAL_SYNTHETIC_USER_PASSWORD no cumple la política del realm (14+, dígito, minúscula, mayúscula, especial)"
  fi
  if [ "${PMGM_REAL_TLS:-internal}" = archivo ]; then
    [ -f "${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}/cert.pem" ] && [ -f "${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}/key.pem" ] \
      || die "PMGM_REAL_TLS=archivo exige cert.pem y key.pem en ${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
  fi
  export PMGM_REAL_STATE_DIR="${PMGM_REAL_STATE_DIR:-/var/lib/centenario-real}"
  export PMGM_REAL_TLS_DIR="${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
  echo "ENV_OK $ENV_FILE"
}

check_host(){
  command -v docker >/dev/null || die "Docker no está instalado"
  docker compose version >/dev/null 2>&1 || die "falta Docker Compose v2"
  command -v python3 >/dev/null || die "falta python3"
  command -v curl >/dev/null || die "falta curl"
  local free_gb; free_gb="$(df -BG --output=avail /var/lib/docker 2>/dev/null | tail -1 | tr -dc 0-9)"
  [ "${free_gb:-0}" -ge 15 ] || die "se necesitan al menos 15 GB libres para Docker (hay ${free_gb:-0} GB)"
  local mem_mb; mem_mb="$(awk '/MemTotal/ {print int($2/1024)}' /proc/meminfo)"
  [ "$mem_mb" -ge 6000 ] || die "se necesitan al menos 6 GB de RAM (hay $mem_mb MB)"
  echo "HOST_OK docker=$(docker version --format '{{.Server.Version}}') compose=$(docker compose version --short) libre=${free_gb}G ram=${mem_mb}M"
}

source_sha(){
  if [ -f "$ROOT/BUILD-INFO.txt" ]; then awk -F= '$1=="SOURCE_SHA" {print substr($2,1,12)}' "$ROOT/BUILD-INFO.txt"
  else git -C "$ROOT" rev-parse --short=12 HEAD 2>/dev/null || echo local; fi
}

if [ "$MODE" = generate ]; then generate_env; exit 0; fi

step "1/6 Comprobaciones"
check_host
[ "$MODE" = verify ] || { ensure_smtp_key; ensure_account_admin; }
check_env
echo "SMTP_KEY=$([ -n "${PMGM_SMTP_ENCRYPTION_KEY:-}" ] && echo true || echo false)"
export PMGM_REAL_SOURCE_SHA; PMGM_REAL_SOURCE_SHA="$(source_sha)"
# Versión visible en la aplicación (menú del usuario): X.Y.Z de la etiqueta vX.Y.Z si el commit instalado la
# tiene; si no (QA, dev, pruebas), «dev-<sha8>». Solo caracteres seguros.
release_version(){
  local v=""
  if [ -f "$ROOT/BUILD-INFO.txt" ]; then v="$(awk -F= '$1=="RELEASE_VERSION" {print $2}' "$ROOT/BUILD-INFO.txt")"
  else v="$(git -C "$ROOT" describe --tags --exact-match --match 'v[0-9]*' HEAD 2>/dev/null || true)"; fi
  v="${v#v}"
  [ -n "$v" ] || v="dev-${PMGM_REAL_SOURCE_SHA:0:8}"
  printf '%s' "$v" | tr -cd 'A-Za-z0-9.+-'
}
export PMGM_RELEASE_VERSION; PMGM_RELEASE_VERSION="$(release_version)"
echo "VERSION_VISIBLE=$PMGM_RELEASE_VERSION"
install -d -m 750 "$PMGM_REAL_STATE_DIR"
python3 "$ROOT/scripts/real/render-real.py" "$PMGM_REAL_STATE_DIR"
chmod 640 "$PMGM_REAL_STATE_DIR"/pmgm-realm.json "$PMGM_REAL_STATE_DIR"/Caddyfile
install -d -m 750 "$PMGM_REAL_TLS_DIR"
compose=(docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file "$ENV_FILE" -f "$COMPOSE_FILE")
"${compose[@]}" config --quiet || die "la configuración compose no es válida"
echo "COMPOSE_OK sha=$PMGM_REAL_SOURCE_SHA"
[ "$MODE" = verify ] && { echo "VERIFICAR_OK (no se cambió nada en Docker)"; exit 0; }

step "2/6 Descargando imágenes base"
"${compose[@]}" pull --quiet postgres clamav keycloak gateway db-grants

step "3/6 Construyendo Keycloak propio, API, web y Silo (glibc corregido) del commit $PMGM_REAL_SOURCE_SHA"
"${compose[@]}" build keycloak migrator web minio

step "4/6 Levantando servicios (migraciones como pmgm_migrator, API como pmgm_runtime)"
"${compose[@]}" up -d --remove-orphans
# El Caddyfile se regenera en cada instalación; recrear el gateway para que lo lea.
"${compose[@]}" up -d --no-deps --force-recreate gateway

step "5/6 Esperando que el sistema responda"
host="$(python3 -c 'import os,urllib.parse as u;print(u.urlparse(os.environ["PMGM_REAL_PUBLIC_URL"]).hostname)')"
port="$(python3 -c 'import os,urllib.parse as u;print(u.urlparse(os.environ["PMGM_REAL_PUBLIC_URL"]).port or 443)')"
curl_local=(curl -fsS --max-time 10 --resolve "$host:$port:127.0.0.1")
[ "${PMGM_REAL_TLS:-internal}" = acme ] || curl_local+=(-k)
ready=false
for _ in $(seq 1 90); do
  if "${curl_local[@]}" -o /dev/null "$PMGM_REAL_PUBLIC_URL/health/ready" 2>/dev/null; then ready=true; break; fi
  sleep 10
done
if [ "$ready" != true ]; then
  "${compose[@]}" ps --format 'table {{.Service}}\t{{.State}}\t{{.Status}}'
  die "/health/ready no respondió en 15 minutos (revise: docker compose logs api)"
fi
echo "HEALTH_READY_OK"
discovery="$PMGM_REAL_PUBLIC_URL/identity/realms/pmgm/.well-known/openid-configuration"
issuer=""
for _ in $(seq 1 60); do
  # Keycloak responde 503 mientras importa el realm en el primer arranque.
  issuer="$("${curl_local[@]}" "$discovery" 2>/dev/null | python3 -c 'import json,sys;print(json.load(sys.stdin)["issuer"])' 2>/dev/null)" && break
  sleep 5
done
[ "$issuer" = "$PMGM_REAL_PUBLIC_URL/identity/realms/pmgm" ] || die "issuer OIDC distinto del esperado ($issuer)"
echo "OIDC_ISSUER_OK"

# Cliente de servicio «pmgm-account-admin» en el realm pmgm (idempotente, también en realms ya importados):
# confidencial, solo service account, con view-users/manage-users/view-realm de realm-management.
"${compose[@]}" exec -T -e PMGM_SECRETO="$PMGM_ACCOUNT_CLIENT_SECRET" -e PMGM_CLIENTE="${PMGM_ACCOUNT_CLIENT_ID:-pmgm-account-admin}" keycloak bash -c '
set -euo pipefail
K=/opt/keycloak/bin/kcadm.sh; C=/tmp/kcadm-cuentas.config
trap "rm -f $C" EXIT
$K config credentials --config $C --server http://localhost:8080/identity --realm master \
  --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null
id="$($K get clients --config $C -r pmgm -q clientId="$PMGM_CLIENTE" --fields id --format csv --noquotes)"
comun=(-s enabled=true -s publicClient=false -s serviceAccountsEnabled=true -s standardFlowEnabled=false
       -s directAccessGrantsEnabled=false -s implicitFlowEnabled=false -s clientAuthenticatorType=client-secret -s "secret=$PMGM_SECRETO")
if [ -z "$id" ]; then $K create clients --config $C -r pmgm -s clientId="$PMGM_CLIENTE" "${comun[@]}" >/dev/null
else $K update "clients/$id" --config $C -r pmgm "${comun[@]}"; fi
$K add-roles --config $C -r pmgm --uusername "service-account-$PMGM_CLIENTE" --cclientid realm-management \
  --rolename view-users --rolename manage-users --rolename view-realm
# Keycloak 26.8 ya no agrega «aud» de un cliente que no existe en el realm: la audiencia pmgm-api del cliente
# pmgm-web pasa a audiencia fija (custom). Corrige también realms importados antes de 26.8 (idempotente).
web="$($K get clients --config $C -r pmgm -q clientId=pmgm-web --fields id --format csv --noquotes)"
if [ -n "$web" ]; then
  mid=""  # sin awk/grep en la imagen de Keycloak: solo bash
  while IFS=, read -r i n; do if [ "$n" = pmgm-api-audience ]; then mid="$i"; fi; done \
    < <($K get "clients/$web/protocol-mappers/models" --config $C -r pmgm --fields id,name --format csv --noquotes)
  if [ -n "$mid" ]; then
    $K update "clients/$web/protocol-mappers/models/$mid" --config $C -r pmgm -s id="$mid" -s name=pmgm-api-audience \
      -s protocol=openid-connect -s protocolMapper=oidc-audience-mapper \
      -s "config={\"included.custom.audience\":\"pmgm-api\",\"access.token.claim\":\"true\",\"id.token.claim\":\"false\"}"
    echo "AUDIENCIA_API_OK"
  fi
fi
# Keycloak 26.8.2+ exige el alcance integrado «kc-admin-api» en los tokens que llaman a la Admin REST API
# (sin él responde 401 y la validación de cuentas, el alta y el cambio de correo fallan). Se asigna como alcance
# por defecto del cliente de cuentas (idempotente). Versiones anteriores no traen el alcance: se omite.
cid="$($K get clients --config $C -r pmgm -q clientId="$PMGM_CLIENTE" --fields id --format csv --noquotes)"
sid=""
while IFS=, read -r i n; do if [ "$n" = kc-admin-api ]; then sid="$i"; fi; done \
  < <($K get client-scopes --config $C -r pmgm --fields id,name --format csv --noquotes)
if [ -n "$sid" ] && [ -n "$cid" ]; then
  $K update "clients/$cid/default-client-scopes/$sid" --config $C -r pmgm -n
  echo "KC_ADMIN_API_SCOPE_OK"
else
  echo "KC_ADMIN_API_SCOPE_OMITIDO (este Keycloak no trae el alcance kc-admin-api)"
fi
# La Admin REST API debe aceptar el token del cliente de cuentas. Se prueba por la ruta interna (la misma que usa
# la API; el gateway público no expone /admin). Sin curl en la imagen de Keycloak: solo bash (/dev/tcp).
http(){  # método ruta [cabecera-extra] [cuerpo]  → imprime la respuesta completa
  local cuerpo="${4:-}"
  exec 3<>/dev/tcp/localhost/8080
  printf "%s %s HTTP/1.1\r\nHost: localhost:8080\r\nConnection: close\r\n%sContent-Length: %s\r\n\r\n%s" "$1" "$2" "${3:-}" "${#cuerpo}" "$cuerpo" >&3
  cat <&3; exec 3<&-
}
resp="$(http POST /identity/realms/pmgm/protocol/openid-connect/token "Content-Type: application/x-www-form-urlencoded"$'"'"'\r\n'"'"' \
  "grant_type=client_credentials&client_id=$PMGM_CLIENTE&client_secret=$PMGM_SECRETO")"
tok=""; if [[ "$resp" =~ \"access_token\":\"([^\"]+)\" ]]; then tok="${BASH_REMATCH[1]}"; fi
[ -n "$tok" ] || { echo "ADMIN_API_SIN_TOKEN"; exit 1; }
resp="$(http GET "/identity/admin/realms/pmgm/users?max=1" "Authorization: Bearer $tok"$'"'"'\r\n'"'"')"
code="${resp%%$'"'"'\r'"'"'*}"; code="${code#* }"; code="${code%% *}"
[ "$code" = 200 ] || { echo "ADMIN_API_RECHAZADA http=$code"; exit 1; }
echo "ADMIN_API_OK"
' </dev/null || die "no se pudo preparar el cliente de cuentas en Keycloak"
token_ok="$("${curl_local[@]}" -X POST "$PMGM_REAL_PUBLIC_URL/identity/realms/pmgm/protocol/openid-connect/token" \
  --data-urlencode grant_type=client_credentials --data-urlencode "client_id=${PMGM_ACCOUNT_CLIENT_ID:-pmgm-account-admin}" \
  --data-urlencode "client_secret=$PMGM_ACCOUNT_CLIENT_SECRET" 2>/dev/null | python3 -c 'import json,sys;print(bool(json.load(sys.stdin).get("access_token")))' 2>/dev/null || true)"
[ "$token_ok" = True ] || die "el cliente de cuentas no obtiene token (revise PMGM_ACCOUNT_CLIENT_SECRET)"
echo "CUENTAS_OK (la API puede crear cuentas y cambiar correos)"

step "6/6 Resumen"
"${compose[@]}" ps --format 'table {{.Service}}\t{{.State}}\t{{.Status}}'
for job in minio-init migrator db-grants; do
  code="$(docker inspect -f '{{.State.ExitCode}}' "$("${compose[@]}" ps -a -q "$job")")"
  [ "$code" = 0 ] || die "el paso $job terminó con código $code"
done
echo
echo "INSTALACION_OK sha=$PMGM_REAL_SOURCE_SHA url=$PMGM_REAL_PUBLIC_URL"
echo "Máster: usuario ${PMGM_REAL_MASTER_USERNAME:-admin}; su contraseña inicial está en $ENV_FILE (PMGM_REAL_MASTER_PASSWORD)."
if [ "${PMGM_REAL_TLS:-internal}" = internal ]; then
  "${compose[@]}" exec -T gateway cat /data/caddy/pki/authorities/local/root.crt </dev/null > "$PMGM_REAL_STATE_DIR/ca-local.crt" 2>/dev/null \
    && echo "CA local para el navegador: $PMGM_REAL_STATE_DIR/ca-local.crt (certificado público, NO GUARDAR en Bitwarden)"
fi
