#!/usr/bin/env python3
"""Real Keycloak 26.7.3 behavior test for the differentiated password policy.

The test builds the versioned provider image, starts an isolated disposable
realm, and changes passwords through the Keycloak Admin REST API. It never
contacts QA, production, or an institutional realm.
"""

import json
import os
from pathlib import Path
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid


ROOT = Path(__file__).resolve().parents[1]
IMAGE = os.environ.get("PMGM_KEYCLOAK_TEST_IMAGE", "pmgm-keycloak-policy-runtime:test")
ADMIN_PASSWORD = "CiOnly-Keycloak-Admin-2026!"
REALM = "pmgm-policy-runtime"


def run(args, *, check=True, timeout=300):
    result = subprocess.run(args, cwd=ROOT, text=True, capture_output=True, timeout=timeout)
    if check and result.returncode:
        raise RuntimeError(f"command failed: {args[0]} {args[1] if len(args) > 1 else ''}")
    return result


def request_json(url, *, method="GET", token=None, payload=None, expected=None):
    body = None
    headers = {"Accept": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    if payload is not None:
        body = json.dumps(payload).encode()
        headers["Content-Type"] = "application/json"
    request = urllib.request.Request(url, data=body, headers=headers, method=method)
    try:
        with urllib.request.urlopen(request, timeout=10) as response:
            status = response.status
            data = response.read()
    except urllib.error.HTTPError as error:
        if expected and error.code in expected:
            return error.code, error.read()
        raise
    if expected and status not in expected:
        raise AssertionError(f"unexpected HTTP status {status}")
    return status, data


def token(base):
    body = urllib.parse.urlencode({
        "grant_type": "password",
        "client_id": "admin-cli",
        "username": "admin",
        "password": ADMIN_PASSWORD,
    }).encode()
    request = urllib.request.Request(
        f"{base}/realms/master/protocol/openid-connect/token",
        data=body,
        headers={"Content-Type": "application/x-www-form-urlencoded"},
        method="POST",
    )
    with urllib.request.urlopen(request, timeout=10) as response:
        return json.loads(response.read())["access_token"]


def realm_fixture(path):
    path.write_text(json.dumps({
        "realm": REALM,
        "enabled": True,
        "sslRequired": "none",
        "registrationAllowed": False,
        "passwordPolicy": "length(8) and notUsername and notEmail and passwordHistory(5) and pmgm-privileged(14)",
        "roles": {"realm": [{"name": "platform_superadmin"}, {"name": "grand_lodge_admin"}]},
        "users": [
            {"username": "member", "enabled": True, "attributes": {"pmgm_account_kind": ["member"]},
             "credentials": [{"type": "password", "value": "Initial-Member-2026!", "temporary": False}]},
            {"username": "master", "enabled": True, "realmRoles": ["platform_superadmin"],
             "credentials": [{"type": "password", "value": "Initial-Master-2026!", "temporary": False}]},
            {"username": "support", "enabled": True, "attributes": {"pmgm_account_kind": ["superuser"]},
             "credentials": [{"type": "password", "value": "Initial-Support-2026!", "temporary": False}]},
        ],
    }), encoding="utf-8")


def user_id(base, admin_token, username):
    status, data = request_json(
        f"{base}/admin/realms/{REALM}/users?username={username}&exact=true",
        token=admin_token,
        expected={200},
    )
    users = json.loads(data)
    if len(users) != 1:
        raise AssertionError(f"expected one synthetic user: {username}")
    return users[0]["id"]


def reset_password(base, admin_token, username, password, *, expected):
    uid = user_id(base, admin_token, username)
    return request_json(
        f"{base}/admin/realms/{REALM}/users/{uid}/reset-password",
        method="PUT",
        token=admin_token,
        payload={"type": "password", "temporary": False, "value": password},
        expected=expected,
    )[0]


def main():
    if os.environ.get("PMGM_KEYCLOAK_REAL_TEST") != "1":
        raise SystemExit("PMGM_KEYCLOAK_REAL_TEST=1 is required for the real runtime test")

    container = "pmgm-kc-policy-" + uuid.uuid4().hex[:10]
    with tempfile.TemporaryDirectory(prefix="pmgm-kc-policy-") as temp:
        realm = Path(temp) / f"{REALM}-realm.json"
        realm_fixture(realm)
        run(["docker", "build", "--pull=false", "-t", IMAGE, "-f", "infrastructure/keycloak/Dockerfile", "infrastructure"])
        try:
            run([
                "docker", "run", "-d", "--name", container,
                "-e", "KC_BOOTSTRAP_ADMIN_USERNAME=admin",
                "-e", f"KC_BOOTSTRAP_ADMIN_PASSWORD={ADMIN_PASSWORD}",
                "-e", "KC_HTTP_ENABLED=true",
                "-e", "KC_HOSTNAME_STRICT=false",
                "-p", "127.0.0.1::8080",
                "-v", f"{realm}:/opt/keycloak/data/import/{REALM}-realm.json:ro",
                IMAGE, "start-dev", "--http-port=8080", "--http-enabled=true",
                "--hostname-strict=false", "--import-realm",
            ])
            port = run(["docker", "port", container, "8080/tcp"]).stdout.strip().split(":")[-1]
            base = f"http://127.0.0.1:{port}"
            admin_token = None
            for _ in range(60):
                try:
                    admin_token = token(base)
                    break
                except Exception:
                    time.sleep(2)
            if not admin_token:
                raise RuntimeError("Keycloak did not become ready")

            assert reset_password(base, admin_token, "member", "abcdefgh", expected={204}) == 204
            for privileged in ("master", "support"):
                assert reset_password(base, admin_token, privileged, "abcdefgh", expected={400}) == 400
                assert reset_password(base, admin_token, privileged, "Abcdefghijklm1!", expected={204}) == 204
        finally:
            run(["docker", "rm", "-f", container], check=False, timeout=60)
            run(["docker", "image", "rm", "-f", IMAGE], check=False, timeout=60)

    print("REAL KEYCLOAK 26.7.3 PASSWORD POLICY OK")


if __name__ == "__main__":
    main()
