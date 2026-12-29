#!/usr/bin/env bash
# Solo e2e: deja el correo del software configurado como lo hace Parámetros del sistema › Correo,
# apuntando a un SMTP local de prueba. Uso: cargar-correo-prueba.sh HOST PUERTO REMITENTE
set -euo pipefail
ROOT="$(CDPATH= cd -- "$(dirname -- "$0")/../../.." && pwd)"
set -a; . /etc/pmgm/real.env; set +a
export PMGM_REAL_STATE_DIR="${PMGM_REAL_STATE_DIR:-/var/lib/centenario-real}" PMGM_REAL_TLS_DIR="${PMGM_REAL_TLS_DIR:-/etc/pmgm/tls}"
secreto="$(printf 'clave-de-prueba' | python3 -c '
import base64, os, sys
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
key = base64.b64decode(os.environ["PMGM_SMTP_ENCRYPTION_KEY"]); iv = os.urandom(12)
ct = AESGCM(key).encrypt(iv, sys.stdin.read().encode(), b"PMGM-SMTP-GOOGLE-V1")
print("g1:" + base64.b64encode(iv + ct[-16:] + ct[:-16]).decode())')"
sql=""
for kv in "system.mail.smtp_host=$1" "system.mail.smtp_port=$2" "system.mail.security=NONE" "system.mail.sender_address=$3" "system.mail.sender_name=Intranet de prueba" "system.mail.smtp_secret.protected=$secreto"; do
  sql+="insert into core.institutional_rule_settings (\"Id\",\"Code\",\"Value\",\"EffectiveFrom\",\"Status\",\"SourceReference\",\"CreatedAtUtc\") values (gen_random_uuid(),'${kv%%=*}','${kv#*=}','2026-01-01','active','e2e',now());"
done
docker compose -p "${PMGM_REAL_COMPOSE_PROJECT:-centenario-real}" --env-file /etc/pmgm/real.env -f "$ROOT/infrastructure/real/docker-compose.real.yml" \
  exec -T postgres psql -U pmgm_app -d pmgm -v ON_ERROR_STOP=1 -1 -qc "$sql" </dev/null
echo "CORREO_PRUEBA_CARGADO"
