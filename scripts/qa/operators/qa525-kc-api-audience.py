#!/usr/bin/python3 -I
"""QA525: switch the API audience mapper of glmdch to `included.custom.audience` (Fase 1, plan Keycloak 26.8.4).

In QA (Keycloak 26.7.3) the mapper `pmgm-api-audience` of the public client `pmgm-web`, realm `pmgm`, still uses
`included.client.audience=pmgm-api`.  From Keycloak 26.8 the audience of a client that is disabled or bearer-only is
no longer added that way, so the API would answer 401 to every token after the upgrade.  The repo realms and the real
server installer already use `included.custom.audience=pmgm-api`, which works on both versions.
`pmgm-api` is NOT a client of the realm (by design the realm only has `pmgm-web`): it is only the audience the API
validates.  Keycloak 26.8 no longer adds the `aud` of a client that does not exist, hence this change.

This changes ONLY that key of that mapper (the other config keys are kept as they are):
  included.client.audience=pmgm-api   ->   included.custom.audience=pmgm-api
Modes (root; output = closed UPPER_SNAKE lines, never names, emails, tokens or secrets):
  --check   read-only: mapper state and whether an example access token of one user carries `pmgm-api` in `aud`.
  --apply   backup of the mapper (root 0600) -> update -> verify mapper and example token.  Idempotent.
  --revert  back to `included.client.audience=pmgm-api` (same verification).
The admin login uses the bootstrap admin credentials that already live in the Keycloak container env; they never
leave the container.  The kcadm config file is created in the container and removed at the end.
Keycloak is not restarted.
"""
import json
import os
import subprocess
import sys
import time

OUT = "QA525_KC_API_AUDIENCE"
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
DOCKER = "/usr/bin/docker"
PROJECT, SERVICE = "centenario-qa-lab2", "keycloak"
REALM, WEB, API = "pmgm", "pmgm-web", "pmgm-api"
MAPPER = "pmgm-api-audience"
OLD_KEY, NEW_KEY = "included.client.audience", "included.custom.audience"
BACKUPS = "/var/backups/pmgm"
CFG = "/tmp/qa525-kcadm-api-%d.config" % os.getpid()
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


def the_mapper(kc, web):
    got = kc.json("get", "clients/%s/protocol-mappers/models" % web, "-r", REALM)
    if not isinstance(got, list):
        raise Stop("MAPPERS_NOT_LIST")
    m = [x for x in got if isinstance(x, dict) and x.get("name") == MAPPER]
    if len(m) != 1:
        raise Stop("MAPPER_NOT_SINGLE")
    if m[0].get("protocolMapper") != "oidc-audience-mapper":
        raise Stop("MAPPER_UNEXPECTED_TYPE")
    return m[0]


def state(m):
    c = m.get("config") or {}
    old, new = c.get(OLD_KEY), c.get(NEW_KEY)
    if c.get("access.token.claim") != "true":
        return "unexpected"
    if old == API and not new:
        return "client"
    if new == API and not old:
        return "custom"
    return "unexpected"


def token_aud(kc, web):
    """Example access token of one user of the realm (only its id is read); returns 'yes'/'no' for pmgm-api in aud."""
    users = kc.json("get", "users", "-r", REALM, "-q", "max=1", "-q", "enabled=true", "--fields", "id")
    if not isinstance(users, list) or len(users) != 1 or not users[0].get("id"):
        return "no_user"
    tok = kc.json("get", "clients/%s/evaluate-scopes/generate-example-access-token" % web, "-r", REALM,
                  "-q", "userId=" + users[0]["id"], "-q", "scope=openid")
    aud = tok.get("aud") if isinstance(tok, dict) else None
    aud = [aud] if isinstance(aud, str) else (aud if isinstance(aud, list) else [])
    return "yes" if API in aud else "no"


def update(kc, web, m, to_key):
    rep = json.loads(json.dumps(m))
    c = rep.setdefault("config", {})
    c.pop(OLD_KEY, None)
    c.pop(NEW_KEY, None)
    c[to_key] = API
    rc, _ = kc("update", "clients/%s/protocol-mappers/models/%s" % (web, m["id"]), "-r", REALM, "-f", "-",
               stdin=json.dumps(rep).encode("utf-8"))
    if rc != 0:
        raise Stop("MAPPER_UPDATE_FAILED")


def backup(m, tag):
    os.makedirs(BACKUPS, mode=0o700, exist_ok=True)
    bk = os.path.join(BACKUPS, "qa525-kc-pmgm-api-audience-%s-%s.json" % (tag, time.strftime("%Y%m%dT%H%M%SZ", time.gmtime())))
    fd = os.open(bk, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as fh:
        json.dump(m, fh, sort_keys=True, indent=1)
    return os.path.basename(bk)


def check(kc):
    web = client_id(kc, WEB)
    m = the_mapper(kc, web)
    print("%s=CHECK_OK mapper=%s token_aud_api=%s" % (OUT, state(m), token_aud(kc, web)))


def switch(kc, want, tag, done):
    web = client_id(kc, WEB)
    m = the_mapper(kc, web)
    s = state(m)
    if s == want:
        print("%s=ALREADY mapper=%s token_aud_api=%s" % (OUT, s, token_aud(kc, web)))
        return
    if s == "unexpected":
        raise Stop("MAPPER_STATE_UNEXPECTED")
    bk = backup(m, tag)
    update(kc, web, m, NEW_KEY if want == "custom" else OLD_KEY)
    s = state(the_mapper(kc, web))
    if s != want:
        raise Stop("MAPPER_NOT_VERIFIED")
    aud = token_aud(kc, web)
    if aud != "yes":
        raise Stop("TOKEN_AUD_API_" + aud.upper())
    print("%s=%s mapper=%s token_aud_api=%s backup=%s" % (OUT, done, s, aud, bk))


def main(argv):
    kc = None
    try:
        if len(argv) != 1 or argv[0] not in ("--check", "--apply", "--revert"):
            raise Stop("USAGE")
        if os.geteuid() != 0:
            raise Stop("NOT_ROOT")
        kc = Kc(container())
        if argv[0] == "--check":
            check(kc)
        elif argv[0] == "--apply":
            switch(kc, "custom", "apply", "APPLIED")
        else:
            switch(kc, "client", "revert", "REVERTED")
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
