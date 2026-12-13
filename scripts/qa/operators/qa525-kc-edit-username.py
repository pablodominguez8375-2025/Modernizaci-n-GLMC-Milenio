#!/usr/bin/python3 -I
"""QA525: allow the ADMIN to edit usernames in realm `pmgm` on glmdch (Sponsor, 13-12-2026).

Changing a Superusuario's email must also change the login name; Keycloak 26 answers
`error-user-attribute-read-only` while the realm has editUsernameAllowed=false.  This sets
editUsernameAllowed=true ONLY if the realm user profile keeps `username` editable by admin alone
(permissions.edit == ["admin"]), so users still cannot change their own login name.
Modes (root; output = closed UPPER_SNAKE lines, never names, emails, tokens or secrets):
  --check   read-only: login works, current flag, username edit permission.
  --apply   backup of the two values (root 0600) -> editUsernameAllowed=true -> verify.  Idempotent.
  --revert  editUsernameAllowed=false.
The admin login uses the bootstrap admin credentials already in the Keycloak container env;
they never leave the container.  The kcadm config file is created in the container and removed.
"""

import json
import os
import subprocess
import sys
import time

OUT = "QA525_KC_EDIT_USERNAME"
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
DOCKER = "/usr/bin/docker"
PROJECT, SERVICE = "centenario-qa-lab2", "keycloak"
REALM = "pmgm"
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


def state(kc):
    realm = kc.json("get", "realms/" + REALM, "--fields", "editUsernameAllowed")
    if not isinstance(realm, dict):
        raise Stop("REALM_NOT_OBJECT")
    up = kc.json("get", "realms/%s/users/profile" % REALM)
    attrs = [a for a in (up.get("attributes") or []) if isinstance(a, dict) and a.get("name") == "username"]
    if len(attrs) != 1:
        raise Stop("USERNAME_ATTRIBUTE_NOT_UNIQUE")
    edit = (attrs[0].get("permissions") or {}).get("edit")
    return bool(realm.get("editUsernameAllowed", False)), edit == ["admin"]


def check(kc):
    allowed, admin_only = state(kc)
    print("%s=CHECK_OK edit_username=%s username_edit_admin_only=%s" % (
        OUT, str(allowed).lower(), str(admin_only).lower()))


def set_flag(kc, value):
    rc, _ = kc("update", "realms/" + REALM, "-s", "editUsernameAllowed=" + ("true" if value else "false"))
    if rc != 0:
        raise Stop("REALM_UPDATE_FAILED")


def apply(kc):
    allowed, admin_only = state(kc)
    if not admin_only:
        raise Stop("USERNAME_EDITABLE_BEYOND_ADMIN")
    if allowed:
        print("%s=ALREADY_ENABLED edit_username=true username_edit_admin_only=true" % OUT)
        return
    os.makedirs(BACKUPS, mode=0o700, exist_ok=True)
    bk = os.path.join(BACKUPS, "qa525-kc-edit-username-%s.json" % time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()))
    fd = os.open(bk, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as fh:
        json.dump({"realm": REALM, "editUsernameAllowed": allowed, "usernameEditAdminOnly": admin_only}, fh)
    set_flag(kc, True)
    allowed, admin_only = state(kc)
    if not (allowed and admin_only):
        raise Stop("NOT_VERIFIED")
    print("%s=APPLIED edit_username=true username_edit_admin_only=true backup=%s" % (OUT, os.path.basename(bk)))


def revert(kc):
    set_flag(kc, False)
    allowed, _ = state(kc)
    if allowed:
        raise Stop("REVERT_NOT_VERIFIED")
    print("%s=REVERTED edit_username=false" % OUT)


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
