#!/usr/bin/python3 -I
"""QA525: enable account management (#768) on glmdch through an API compose override.

Modes (root only; output is closed UPPER_SNAKE lines, never host text or secrets):
  --apply    backup pmgm -> write /etc/pmgm/qa525-api-accounts-lifecycle.json (root 0600) -> recreate the API with
             the current compose files + the override -> health + env check -> arm an AUTOMATIC REVERT in 15 min
             (transient systemd timer) unless --confirm is run.
  --confirm  cancel the automatic revert (keep the change).
  --revert   recreate the API without the override (the file is renamed *.disabled, kept as evidence).
The image is not changed.  Uses the helpers of qa525-manual-update-r3.py (pinned by sha256).
"""
import hashlib
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import time

OUT = "QA525_ACCOUNTS_LIFECYCLE"
UPDATER_SHA = "cb7e4750afd8a472afecf706b8694544dd330f18c8c9b92f81f4ea7524e349d8"
HOME_UPDATER = "/home/soporte/qa525-manual-update-r3.py"
ROOT_DIR = "/var/lib/pmgm-qa525/accounts-lifecycle"
OVERRIDE = "/etc/pmgm/qa525-api-accounts-lifecycle.json"
FLAGS = ("UserAccounts__Identity__EnableLifecycleMutations", "UserAccounts__Identity__RequireLiveTokenIntrospection")
UNIT = "pmgm-qa525-accounts-revert"
REVERT_AFTER = "15min"
SYSTEMCTL, SYSTEMD_RUN = "/usr/bin/systemctl", "/usr/bin/systemd-run"


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for block in iter(lambda: fh.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def load_updater(path):
    if sha256_file(path) != UPDATER_SHA:
        print("%s=STOP UPDATER_HASH_MISMATCH" % OUT)
        sys.exit(1)
    spec = importlib.util.spec_from_file_location("qa525mu", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


HERE = os.path.dirname(os.path.realpath(__file__))
MU = load_updater(os.path.join(ROOT_DIR, "updater.py") if HERE == ROOT_DIR else HOME_UPDATER)
Stop = MU.Stop


def env_flags(info):
    vals = {}
    for item in info["env"]:
        k, _, v = item.partition("=")
        if k in FLAGS:
            vals[k] = v.strip().lower()
    return tuple(vals.get(k, "absent") for k in FLAGS)


def recreate(h, info, files):
    view = dict(info, files=files[:-1])
    args = MU.compose_args(view, files[-1])
    rc, _ = h.docker(*args, "up", "-d", "--no-deps", "--no-build", "--pull", "never", "--force-recreate",
                     MU.SERVICES["api"], timeout=600)
    if rc != 0:
        raise Stop("COMPOSE_UP_FAILED")


def wait_api(h, image):
    db = h.inspect("db")
    api = h.inspect("api")
    shared = MU.shared_network(api, db)
    if not MU.healthy(h, "api", shared, image):
        raise Stop("API_NOT_HEALTHY")
    return h.inspect("api")


def timer_state():
    r = subprocess.run([SYSTEMCTL, "is-active", UNIT + ".timer"], stdin=subprocess.DEVNULL,
                       stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=30, env=MU.ENV)
    return r.stdout.decode("ascii", "replace").strip() or "unknown"


def backup(h, db):
    os.makedirs(MU.BACKUPS, mode=0o700, exist_ok=True)
    dump = os.path.join(MU.BACKUPS, "qa525-accounts-lifecycle-%s.dump" % time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()))
    fd = os.open(dump, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "wb") as fh:
        rc, _ = h.docker("exec", db["cid"], "sh", "-c", 'pg_dump -U "$POSTGRES_USER" -d pmgm -Fc', stdout=fh,
                         timeout=1200)
    if rc != 0 or os.path.getsize(dump) < 1024:
        raise Stop("BACKUP_FAILED")
    with open(dump, "rb") as fh:
        rc, out = h.docker("exec", "-i", db["cid"], "pg_restore", "-l", stdin=fh.read(), timeout=600)
    if rc != 0 or b"TABLE DATA" not in out:
        raise Stop("BACKUP_UNREADABLE")
    return dump, sha256_file(dump)


def install_root_copy():
    os.makedirs(ROOT_DIR, mode=0o700, exist_ok=True)
    os.chmod(ROOT_DIR, 0o700)
    for src, name in ((os.path.realpath(__file__), "accounts-lifecycle.py"), (HOME_UPDATER, "updater.py")):
        dst = os.path.join(ROOT_DIR, name)
        tmp = dst + ".tmp"
        shutil.copyfile(src, tmp)
        os.chmod(tmp, 0o600)
        if sha256_file(tmp) != sha256_file(src):
            raise Stop("ROOT_COPY_CHANGED")
        os.replace(tmp, dst)
    if sha256_file(os.path.join(ROOT_DIR, "updater.py")) != UPDATER_SHA:
        raise Stop("ROOT_COPY_UPDATER_HASH")
    return os.path.join(ROOT_DIR, "accounts-lifecycle.py")


def apply(h):
    _, out = h.run(SYSTEMCTL, "is-active", MU.AUTOWEB_TIMER)
    if out.decode("ascii", "replace").strip() == "active":
        raise Stop("AUTOWEB_TIMER_ACTIVE")
    api, db = h.inspect("api"), h.inspect("db")
    if api["state"] != "running" or db["state"] != "running":
        raise Stop("SERVICES_NOT_RUNNING")
    if OVERRIDE in api["files"]:
        raise Stop("ALREADY_APPLIED")
    dump, dsha = backup(h, db)
    data = (json.dumps({"services": {MU.SERVICES["api"]: {"environment": {k: "true" for k in FLAGS}}}},
                       sort_keys=True, indent=2) + "\n").encode("ascii")
    if os.path.exists(OVERRIDE):
        with open(OVERRIDE, "rb") as fh:
            if fh.read() != data:
                raise Stop("OVERRIDE_EXISTS_DIFFERENT")
    else:
        fd = os.open(OVERRIDE, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        with os.fdopen(fd, "wb") as fh:
            fh.write(data)
            fh.flush()
            os.fsync(fh.fileno())
    root_script = install_root_copy()
    try:
        recreate(h, api, api["files"] + [OVERRIDE])
        new = wait_api(h, api["image"])
        if OVERRIDE not in new["files"]:
            raise Stop("OVERRIDE_NOT_IN_LABELS")
        if env_flags(new) != ("true", "true"):
            raise Stop("FLAGS_NOT_EFFECTIVE")
    except Stop as e:
        # Fail closed: put the API back exactly as it was (same compose files, same image).
        try:
            recreate(h, api, api["files"])
            wait_api(h, api["image"])
            back = "ROLLED_BACK"
        except Stop:
            back = "ROLLBACK_FAILED"
        raise Stop("%s_%s" % (e.args[0], back)) from None
    r = subprocess.run([SYSTEMD_RUN, "--unit=" + UNIT, "--on-active=" + REVERT_AFTER, "--timer-property=AccuracySec=10s",
                        "/usr/bin/python3", "-I", root_script, "--revert"], stdin=subprocess.DEVNULL,
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=60, env=MU.ENV)
    armed = "armed" if r.returncode == 0 else "NOT_ARMED"
    print("%s=APPLIED api=%s flags=true,true backup=%s backup_sha256=%s auto_revert=%s_%s" % (
        OUT, api["image"][7:19], os.path.basename(dump), dsha[:16], armed, REVERT_AFTER))


def confirm(h):
    api = h.inspect("api")
    if OVERRIDE not in api["files"] or env_flags(api) != ("true", "true"):
        raise Stop("NOT_APPLIED")
    subprocess.run([SYSTEMCTL, "stop", UNIT + ".timer"], stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                   stderr=subprocess.DEVNULL, timeout=60, env=MU.ENV)
    print("%s=CONFIRMED flags=true,true auto_revert=%s" % (OUT, timer_state()))


def revert(h):
    api = h.inspect("api")
    if OVERRIDE not in api["files"]:
        print("%s=ALREADY_REVERTED flags=%s" % (OUT, ",".join(env_flags(api))))
        return
    files = [f for f in api["files"] if f != OVERRIDE]
    recreate(h, api, files)
    new = wait_api(h, api["image"])
    if OVERRIDE in new["files"] or "true" in env_flags(new):
        raise Stop("REVERT_NOT_EFFECTIVE")
    if os.path.exists(OVERRIDE):
        os.replace(OVERRIDE, OVERRIDE + ".disabled-" + time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()))
    print("%s=REVERTED api=%s flags=%s" % (OUT, new["image"][7:19], ",".join(env_flags(new))))


def main(argv):
    try:
        if len(argv) != 1 or argv[0] not in ("--apply", "--confirm", "--revert"):
            raise Stop("USAGE")
        if os.geteuid() != 0:
            raise Stop("NOT_ROOT")
        h = MU.Host()
        {"--apply": apply, "--confirm": confirm, "--revert": revert}[argv[0]](h)
        return 0
    except Stop as e:
        print("%s=STOP %s" % (OUT, e.args[0] if e.args else "UNKNOWN"))
        return 1
    except Exception as e:  # noqa: BLE001 - class name only
        print("%s=STOP UNEXPECTED_%s" % (OUT, type(e).__name__.upper()))
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
