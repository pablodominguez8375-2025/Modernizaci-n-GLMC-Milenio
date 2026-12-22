#!/usr/bin/env python3
"""Genera el realm de Keycloak y el Caddyfile del perfil «servidor real» (#1155).

No lee ni escribe secretos: el realm conserva marcadores ${...} que Keycloak
reemplaza al importar con las variables del contenedor. Entrada: variables de
entorno ya validadas por instalar.sh. Salida: <estado>/pmgm-realm.json y
<estado>/Caddyfile.
"""
import copy
import ipaddress
import json
import os
import re
import sys
from pathlib import Path
from urllib.parse import urlparse

ROOT = Path(__file__).resolve().parents[2]
SOURCE_REALM = ROOT / "infrastructure/keycloak/pmgm-realm.json"
SOURCE_CADDY = ROOT / "infrastructure/caddy/Caddyfile.qa"
SYNTHETIC_ADMIN = "qa.admin"
UUID = re.compile(r"^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$")


class RenderError(Exception):
    pass


def public_origin(url):
    parsed = urlparse(url)
    if parsed.scheme != "https" or not parsed.hostname or parsed.path not in ("", "/") or parsed.query:
        raise RenderError("PMGM_REAL_PUBLIC_URL debe ser https://host[:puerto] sin ruta")
    return url.rstrip("/")


def render_realm(source, origin, master_subject, master_username, synthetic, temporary=True):
    if not UUID.match(master_subject):
        raise RenderError("PMGM_REAL_MASTER_SUBJECT debe ser un UUID v4 en minúsculas")
    realm = copy.deepcopy(source)
    realm["sslRequired"] = "external"
    admin = next((u for u in realm["users"] if u["username"] == SYNTHETIC_ADMIN), None)
    if admin is None:
        raise RenderError("el realm base no trae el usuario sintético de referencia")
    master_roles = list(admin["realmRoles"])
    if "platform_superadmin" not in master_roles:
        raise RenderError("el usuario de referencia no tiene platform_superadmin")
    users = []
    for user in realm["users"]:
        if not synthetic:
            continue
        user = copy.deepcopy(user)
        # Un solo Máster: los usuarios sintéticos nunca heredan platform_superadmin.
        user["realmRoles"] = [r for r in user.get("realmRoles", []) if r != "platform_superadmin"]
        users.append(user)
    if any(u["username"] == master_username for u in users):
        raise RenderError("el usuario Máster choca con un usuario sintético")
    users.insert(0, {
        "id": master_subject,
        "username": master_username,
        "enabled": True,
        "firstName": "Máster",
        "lastName": "Proyecto Centenario",
        "email": master_username + "@pmgm.invalid",
        "emailVerified": True,
        "attributes": {"pmgm_scope": ["order"]},
        "realmRoles": master_roles,
        # Keycloak no deriva la acción pendiente desde "temporary" al importar: se declara explícita.
        "requiredActions": ["UPDATE_PASSWORD"] if temporary else [],
        # Contraseña inicial temporal: Keycloak obliga a cambiarla en el primer ingreso.
        "credentials": [{"type": "password", "value": "${PMGM_REAL_MASTER_PASSWORD}", "temporary": temporary}],
    })
    realm["users"] = users
    client = next(c for c in realm["clients"] if c["clientId"] == "pmgm-web")
    client["redirectUris"] = [origin + "/auth/callback"]
    client["webOrigins"] = [origin]
    client.setdefault("attributes", {})["post.logout.redirect.uris"] = origin + "/auth/logout"
    # El navegador nunca obtiene tokens con contraseña directa en el servidor real.
    client["directAccessGrantsEnabled"] = bool(synthetic)
    return realm


def render_caddy(source, origin, tls_mode):
    host = urlparse(origin).netloc
    first, sep, rest = source.partition("{")
    if first.strip() != "sistema.granlogiamixta.cl" or not sep:
        raise RenderError("Caddyfile.qa cambió de forma; revisar el renderizador")
    if tls_mode == "acme":
        tls = ""
    elif tls_mode == "internal":
        tls = "    tls internal\n"
    elif tls_mode == "archivo":
        tls = "    tls /etc/caddy/tls/cert.pem /etc/caddy/tls/key.pem\n"
    else:
        raise RenderError("PMGM_REAL_TLS debe ser acme, internal o archivo")
    # Navegadores y curl no envían SNI cuando la dirección es una IP: sin default_sni
    # Caddy no sabe qué certificado entregar y corta el TLS (alerta «internal error»).
    hostname = urlparse(origin).hostname
    try:
        ipaddress.ip_address(hostname)
        prefix = "{\n    default_sni %s\n}\n\n" % hostname
    except ValueError:
        prefix = ""
    return prefix + host + " {\n" + tls + rest.lstrip("\n")


def main(env, state_dir):
    origin = public_origin(env.get("PMGM_REAL_PUBLIC_URL", ""))
    synthetic = env.get("PMGM_REAL_SYNTHETIC_USERS", "false")
    if synthetic not in ("true", "false"):
        raise RenderError("PMGM_REAL_SYNTHETIC_USERS debe ser true o false")
    realm = render_realm(json.loads(SOURCE_REALM.read_text(encoding="utf-8")), origin,
                         env.get("PMGM_REAL_MASTER_SUBJECT", ""),
                         env.get("PMGM_REAL_MASTER_USERNAME", "admin"), synthetic == "true",
                         env.get("PMGM_REAL_MASTER_PASSWORD_TEMPORARY", "true") != "false")
    caddy = render_caddy(SOURCE_CADDY.read_text(encoding="utf-8"), origin, env.get("PMGM_REAL_TLS", "internal"))
    state_dir.mkdir(parents=True, exist_ok=True)
    (state_dir / "pmgm-realm.json").write_text(json.dumps(realm, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    (state_dir / "Caddyfile").write_text(caddy, encoding="utf-8")
    print("RENDER_OK usuarios=%d sinteticos=%s tls=%s" % (len(realm["users"]), synthetic, env.get("PMGM_REAL_TLS", "internal")))


if __name__ == "__main__":
    try:
        main(os.environ, Path(sys.argv[1]))
    except (RenderError, KeyError, StopIteration) as error:
        print("RENDER_BLOQUEADO: %s" % error, file=sys.stderr)
        sys.exit(1)
