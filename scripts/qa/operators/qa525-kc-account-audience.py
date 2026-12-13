#!/usr/bin/python3 -I
"""QA525: let the API's account client introspect user tokens (#768) on glmdch.

Keycloak 26 rejects token introspection when the calling client is not in the token's audience
(evidence 2026-12-12: 66x INTROSPECT_TOKEN_ERROR "Client 'pmgm-account-admin' is not in the token audience").
This adds ONE audience mapper to the public client `pmgm-web`, in realm `pmgm`:
  name=pmgm-account-admin-audience, oidc-audience-mapper, included.custom.audience=pmgm-account-admin,
  access token only (+ introspection), not id token.
Modes (root; output = closed UPPER_SNAKE lines, never names, emails, tokens or secrets):
  --check   read-only: login works, clients exist, mapper present/absent.
  --apply   backup of pmgm-web's mappers (root 0600) -> create the mapper -> verify.  Idempotent.
  --revert  delete exactly that mapper.
The admin login uses the bootstrap admin credentials that already live in the Keycloak container env;
they never leave the container.  The kcadm config file is created in the container and removed.
"""
import json
import os
import subprocess
import sys
import time

OUT = "QA525_KC_ACCOUNT_AUDIENCE"
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
DOCKER = "/usr/bin/docker"
PROJECT, SERVICE = "centenario-qa-lab2", "keycloak"
REALM, WEB, ACCOUNT = "pmgm", "pmgm-web", "pmgm-account-admin"
MAPPER = "pmgm-account-admin-audience"
BACKUPS = "/var/backups/pmgm"
CFG = "/tmp/qa525-kcadm-%d.config" % os.getpid()
LOGIN = ('KC=/opt/keycloak/bin/kcadm.sh; P="${KC_HTTP_RELATIVE_PATH:-}"; '
         '$KC config credentials --config "$1" --server "http://localhost:8080${P%/}" --realm master '
         '--user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null 2>&1')


class Stop(Exception):
    pass


def run(argv, timeout=60, stdin=None):
    feed = {"input": stdin} if stdin is not None else {"stdin": subprocess.DEVNULL}
    p = subprocess.run(argv, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=timeout, env=ENV,
                       check=False, **feed)
    return p.returncode, p.stdout


def container():
    rc, out = run([DOCKER, "ps", "-q", "--no-trunc", "--filter", "label=com.docker.compose.project=" + PROJECT,
                   "--filter", "label=com.docker.compose.service=" + SERVICE, "--filter", "status=running"])
    ids = out.decode("ascii", "replace").split()
    if rc != 0 or len(ids) != 1:
        raise Stop("KEYCLOAK_NOT_SINGLE_RUNNING")
    return ids[0]


class Kc:
    def __init__(self, cid):
        self.cid = cid
        rc, _ = run([DOCKER, "exec", cid, "sh", "-c", LOGIN, "sh", CFG])
        if rc != 0:
            raise Stop("KC_ADMIN_LOGIN_FAILED")

    def __call__(self, *args, stdin=None):
        argv = [DOCKER, "exec"] + (["-i"] if stdin is not None else []) + [
            self.cid, "/opt/keycloak/bin/kcadm.sh", *args, "--config", CFG]
        return run(argv, stdin=stdin)

    def json(self, *args):
        rc, out = self(*args)
        if rc != 0:
            raise Stop("KC_READ_FAILED")
        try:
            return json.loads(out.decode("utf-8"))
        except ValueError:
            raise Stop("KC_READ_NOT_JSON") from None

    def close(self):
        run([DOCKER, "exec", self.cid, "rm", "-f", CFG])


def client_id(kc, client):
    found = kc.json("get", "clients", "-r", REALM, "-q", "clientId=" + client, "--fields", "id,clientId")
    match = [c for c in found if isinstance(c, dict) and c.get("clientId") == client]
    if len(match) != 1:
        raise Stop("CLIENT_NOT_FOUND_" + client.upper().replace("-", "_"))
    return match[0]["id"]


def mappers(kc, cid):
    got = kc.json("get", "clients/%s/protocol-mappers/models" % cid, "-r", REALM)
    if not isinstance(got, list):
        raise Stop("MAPPERS_NOT_LIST")
    return got


def ours(ms):
    return [m for m in ms if isinstance(m, dict) and m.get("name") == MAPPER]


def well_formed(m):
    c = m.get("config") or {}
    return (m.get("protocolMapper") == "oidc-audience-mapper" and c.get("included.custom.audience") == ACCOUNT
            and c.get("access.token.claim") == "true" and c.get("id.token.claim") == "false")


def check(kc):
    web = client_id(kc, WEB)
    client_id(kc, ACCOUNT)
    m = ours(mappers(kc, web))
    state = "absent" if not m else ("present_ok" if len(m) == 1 and well_formed(m[0]) else "present_unexpected")
    print("%s=CHECK_OK clients=ok mapper=%s" % (OUT, state))


def apply(kc):
    web = client_id(kc, WEB)
    client_id(kc, ACCOUNT)
    ms = mappers(kc, web)
    m = ours(ms)
    if m:
        if len(m) == 1 and well_formed(m[0]):
            print("%s=ALREADY_PRESENT mapper=present_ok" % OUT)
            return
        raise Stop("MAPPER_PRESENT_UNEXPECTED")
    os.makedirs(BACKUPS, mode=0o700, exist_ok=True)
    bk = os.path.join(BACKUPS, "qa525-kc-pmgm-web-mappers-%s.json" % time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()))
    fd = os.open(bk, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as fh:
        json.dump(ms, fh, sort_keys=True, indent=1)
    rep = {"name": MAPPER, "protocol": "openid-connect", "protocolMapper": "oidc-audience-mapper",
           "consentRequired": False,
           "config": {"included.custom.audience": ACCOUNT, "access.token.claim": "true", "id.token.claim": "false",
                      "introspection.token.claim": "true", "lightweight.claim": "false"}}
    rc, _ = kc("create", "clients/%s/protocol-mappers/models" % web, "-r", REALM, "-f", "-",
               stdin=json.dumps(rep).encode("utf-8"))
    if rc != 0:
        raise Stop("MAPPER_CREATE_FAILED")
    m = ours(mappers(kc, web))
    if len(m) != 1 or not well_formed(m[0]):
        raise Stop("MAPPER_NOT_VERIFIED")
    print("%s=APPLIED mapper=present_ok backup=%s" % (OUT, os.path.basename(bk)))


def revert(kc):
    web = client_id(kc, WEB)
    m = ours(mappers(kc, web))
    if not m:
        print("%s=ALREADY_ABSENT" % OUT)
        return
    for item in m:
        rc, _ = kc("delete", "clients/%s/protocol-mappers/models/%s" % (web, item["id"]), "-r", REALM)
        if rc != 0:
            raise Stop("MAPPER_DELETE_FAILED")
    if ours(mappers(kc, web)):
        raise Stop("MAPPER_STILL_PRESENT")
    print("%s=REVERTED mapper=absent" % OUT)


def main(argv):
    kc = None
    try:
        if len(argv) != 1 or argv[0] not in ("--check", "--apply", "--revert"):
            raise Stop("USAGE")
        if os.geteuid() != 0:
            raise Stop("NOT_ROOT")
        kc = Kc(container())
        {"--check": check, "--apply": apply, "--revert": revert}[argv[0]](kc)
        return 0
    except Stop as e:
        print("%s=STOP %s" % (OUT, e.args[0]))
        return 1
    except Exception as e:  # noqa: BLE001 - class name only
        print("%s=STOP UNEXPECTED_%s" % (OUT, type(e).__name__.upper()))
        return 1
    finally:
        if kc is not None:
            kc.close()


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
