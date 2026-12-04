#!/usr/bin/env python3
"""QA525 Keycloak realm `pmgm` accessTokenLifespan operator (P3-f UP / P5 restore).  CANDIDATE, NOT AUTHORISED, NOT A GO.

Host-side, root, run with the hash-verified exec wrapper.  Talks to Keycloak ONLY through `kcadm.sh` INSIDE the fixed container
(local endpoint of the container, no public REST, no tunnel).  Modes (exactly one per process):
  inventory                      READ-ONLY, no login: container state and the non-secret endpoint settings.
  get                            interactive login, READ-ONLY: prints realm/id/accessTokenLifespan; writes the minimal backup.
  set NEW EXPECT_PREV            interactive login; reads the realm; STOPs unless the current value == EXPECT_PREV; writes the backup;
                                 updates ONLY accessTokenLifespan=NEW; independent re-read must equal NEW.
Authentication: the Sponsor types the admin USER NAME and, inside kcadm's own prompt on the terminal, the PASSWORD.  The password never
touches this process, argv, env, files or stdout.  The kcadm session file is a fixed container path and is always deleted afterwards
(`rm -f` inside the container), then proven absent and logged out.
Output: fixed `KCL_*` lines only (no JSON, no kcadm stdout, no token, no password).  Any problem => `KCL_STOP <CODE>`.
Backup: /root/qa525-kc-lifespan-<mode>-<epoch>.json root 0600 O_EXCL with ONLY {realm, id, accessTokenLifespan, at}.
Never deletes anything on the host; never touches any other realm field, client, user or credential.
"""
import json
import os
import re
import subprocess
import stat
import sys
import time

DOCKER = "/usr/bin/docker"
CONTAINER = "centenario-qa-lab2-keycloak-1"
KCADM = "/opt/keycloak/bin/kcadm.sh"
CFG = "/tmp/qa525-kcadm.config"
REALM = "pmgm"
BACKUP_DIR = "/root"
ALLOWED_ENV = ("KC_HTTP_RELATIVE_PATH", "KC_HTTP_PORT")
USER_RE = re.compile(r"[A-Za-z0-9._@-]{1,64}\Z")
REL_RE = re.compile(r"(/[a-z0-9-]{1,32})?\Z")
PORT_RE = re.compile(r"[0-9]{2,5}\Z")
MIN_TTL, MAX_TTL = 60, 86400
MAX_OUT = 8192


class Stop(Exception):
    """Fixed code only."""


def _run(argv, capture, deps):
    """Closed runner: only argv whose head is the docker binary and whose container is the fixed one."""
    argv = list(argv)
    if argv[0] != DOCKER or argv[1] not in ("inspect", "exec") or CONTAINER not in argv:
        raise Stop("KCL_ARGV_NOT_ALLOWED")
    run = deps.get("run") if deps else None
    if run is not None:
        return run(argv, capture)
    proc = subprocess.run(argv, stdout=subprocess.PIPE if capture else None, stderr=subprocess.DEVNULL if capture else None,
                          timeout=120, check=False)
    return proc.returncode, (proc.stdout[:MAX_OUT + 1] if capture else b"")


def endpoint(deps):
    """Non-secret endpoint settings of the container: relative path and port only (allow-listed env names)."""
    rc, out = _run([DOCKER, "inspect", "--format", "{{.State.Running}} {{json .Config.Env}}", CONTAINER], True, deps)
    if rc != 0 or len(out) > MAX_OUT:
        raise Stop("KCL_CONTAINER_UNAVAILABLE")
    try:
        running, env_json = out.decode("ascii").strip().split(" ", 1)
        env = json.loads(env_json)
    except (UnicodeError, ValueError):
        raise Stop("KCL_INSPECT_UNPARSEABLE") from None
    if running != "true":
        raise Stop("KCL_CONTAINER_NOT_RUNNING")
    vals = {}
    for item in env:
        if type(item) is str and "=" in item:
            k, v = item.split("=", 1)
            if k in ALLOWED_ENV:
                vals[k] = v
    rel, port = vals.get("KC_HTTP_RELATIVE_PATH", ""), vals.get("KC_HTTP_PORT", "8080")
    if not REL_RE.fullmatch(rel) or not PORT_RE.fullmatch(port):
        raise Stop("KCL_ENDPOINT_INVALID")
    return "http://localhost:%s%s" % (port, rel), rel, port


def inventory(deps):
    url, rel, port = endpoint(deps)
    rc, _ = _run([DOCKER, "exec", CONTAINER, "test", "-x", KCADM], True, deps)
    if rc != 0:
        raise Stop("KCL_KCADM_MISSING")
    return "KCL_INVENTORY_OK container=%s running=true kcadm=present relative_path=%s port=%s" % (CONTAINER, rel or "/", port)


def _kcadm(args, capture, deps, tty=False):
    head = [DOCKER, "exec"] + (["-it"] if tty else []) + [CONTAINER, KCADM]
    return _run(head + list(args), capture, deps)


def login(url, deps):
    ask = (deps or {}).get("ask_user") or (lambda: input("Keycloak admin user: "))
    user = ask().strip()
    if not USER_RE.fullmatch(user):
        raise Stop("KCL_USER_INVALID")
    rc, _ = _kcadm(["config", "credentials", "--config", CFG, "--server", url, "--realm", "master", "--user", user], False, deps, tty=True)
    if rc != 0:
        raise Stop("KCL_LOGIN_FAILED")


def read_realm(deps):
    rc, out = _kcadm(["get", "realms/" + REALM, "--config", CFG, "--fields", "realm,id,accessTokenLifespan"], True, deps)
    if rc != 0 or len(out) > MAX_OUT:
        raise Stop("KCL_READ_FAILED")
    try:
        obj = json.loads(out.decode("ascii"))
    except (UnicodeError, ValueError):
        raise Stop("KCL_READ_UNPARSEABLE") from None
    ttl = obj.get("accessTokenLifespan") if type(obj) is dict else None
    if (type(obj) is not dict or obj.get("realm") != REALM or type(obj.get("id")) is not str
            or not re.fullmatch(r"[A-Za-z0-9-]{1,64}", obj["id"]) or type(ttl) is not int or isinstance(ttl, bool)):
        raise Stop("KCL_READ_SHAPE_INVALID")
    return obj["id"], ttl


def _write_all(fd, body):
    view = memoryview(body)
    while view:
        written = os.write(fd, view)
        if type(written) is not int or written <= 0 or written > len(view):
            raise Stop("KCL_BACKUP_WRITE_INCOMPLETE")
        view = view[written:]


def write_backup(mode, rid, ttl, deps):
    now = int((deps or {}).get("now", time.time()))
    directory = (deps or {}).get("backup_dir", BACKUP_DIR)
    name = "qa525-kc-lifespan-%s-%d.json" % (mode, now)
    path = os.path.join(directory, name)
    body = json.dumps({"realm": REALM, "id": rid, "accessTokenLifespan": ttl}, sort_keys=True).encode("ascii") + b"\n"
    dirfd = fd = None
    try:
        dirfd = os.open(directory, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC)
        fd = os.open(name, os.O_RDWR | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600, dir_fd=dirfd)
        os.fchmod(fd, 0o600)
        _write_all(fd, body)
        os.fsync(fd)
        info = os.fstat(fd)
        if not stat.S_ISREG(info.st_mode) or stat.S_IMODE(info.st_mode) != 0o600 or info.st_nlink != 1:
            raise Stop("KCL_BACKUP_METADATA_INVALID")
        if os.pread(fd, len(body) + 1, 0) != body:
            raise Stop("KCL_BACKUP_READBACK_MISMATCH")
        os.fsync(dirfd)
    except Stop:
        raise
    except FileExistsError:
        raise Stop("KCL_BACKUP_EXISTS_OR_UNWRITABLE") from None
    except OSError:
        raise Stop("KCL_BACKUP_DURABILITY_FAILED") from None
    finally:
        if fd is not None:
            os.close(fd)
        if dirfd is not None:
            os.close(dirfd)
    return path


def logout(deps):
    """Always: delete the kcadm session file inside the container (this Keycloak's kcadm has no `config truncate`),
    then prove it is gone and that a read now fails (logged out)."""
    rc, _ = _run([DOCKER, "exec", CONTAINER, "rm", "-f", "--", CFG], True, deps)
    rc_gone, _ = _run([DOCKER, "exec", CONTAINER, "test", "!", "-e", CFG], True, deps)
    rc_read, _ = _kcadm(["get", "realms/" + REALM, "--config", CFG, "--fields", "realm"], True, deps)
    return rc == 0 and rc_gone == 0 and rc_read != 0


def session(mode, new, expect, deps):
    url, _, _ = endpoint(deps)
    login(url, deps)
    cleaned = False
    try:
        rid, prev = read_realm(deps)
        if mode == "set" and prev != expect:
            raise Stop("KCL_PREV_VALUE_MISMATCH")
        path = write_backup(mode, rid, prev, deps)
        if mode == "get":
            line = "KCL_GET_PASS realm=%s id=%s accessTokenLifespan=%d backup=%s" % (REALM, rid, prev, path)
        else:
            rc, _ = _kcadm(["update", "realms/" + REALM, "--config", CFG, "-s", "accessTokenLifespan=%d" % new], True, deps)
            if rc != 0:
                raise Stop("KCL_UPDATE_FAILED")
            rid2, now = read_realm(deps)
            if rid2 != rid or now != new:
                raise Stop("KCL_READBACK_MISMATCH")
            line = "KCL_SET_PASS realm=%s id=%s prev=%d now=%d backup=%s" % (REALM, rid, prev, now, path)
        cleaned = logout(deps)
        if not cleaned:
            raise Stop("KCL_LOGOUT_NOT_PROVEN")
        return line + " logout=proven"
    finally:
        if not cleaned:
            try:
                logout(deps)
            except Stop:
                pass


def main(argv=None, deps=None):
    a = sys.argv[1:] if argv is None else argv
    try:
        uid = (deps or {}).get("uid", os.geteuid())
        if uid != 0:
            raise Stop("KCL_ROOT_REQUIRED")
        if a == ["inventory"]:
            out = inventory(deps)
        elif a == ["get"]:
            out = session("get", None, None, deps)
        elif len(a) == 3 and a[0] == "set" and all(re.fullmatch(r"[0-9]{2,5}", x) for x in a[1:]):
            new, expect = int(a[1]), int(a[2])
            if not MIN_TTL <= new <= MAX_TTL or not MIN_TTL <= expect <= MAX_TTL or new == expect:
                raise Stop("KCL_VALUE_OUT_OF_RANGE")
            out = session("set", new, expect, deps)
        else:
            raise Stop("KCL_ARGS_INVALID")
        sys.stdout.write(out + "\n")
        return 0
    except Stop as exc:
        sys.stdout.write("KCL_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("KCL_STOP KCL_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
