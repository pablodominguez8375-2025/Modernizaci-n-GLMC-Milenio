#!/usr/bin/python3 -I
"""QA525: Keycloak image update of glmdch (Fase 2/3 del plan «Keycloak 26.8.4 en QA», Issue #1010).

glmdch has no egress: the Sponsor's phone carries the release `qa-keycloak-<sha>` (workflow
qa-keycloak-update-image.yml: image built from infrastructure/keycloak/Dockerfile, the same one the real server uses).
Inventory 2027-01-01: the Keycloak container runs the vendor image 26.7.3 with `start --import-realm` (not optimized,
so build options come from the env at start), DB `pmgm_keycloak` in the shared postgres container.

Modes (root; output = closed UPPER_SNAKE lines, never names, emails, tokens or secrets):
  --check    <sha> /home/soporte/qa525-keycloak-<sha> <manifest_sha256>   read-only preconditions
  --run      <sha> /home/soporte/qa525-keycloak-<sha> <manifest_sha256>   one attempt, automatic rollback
  --rollback <sha>                                                       manual rollback of a PASS run
--run: hashes -> image load (id checked, version label checked) -> pg_dump of the Keycloak DB (verified readable) ->
state file -> image-only compose override, `up -d --no-deps` of keycloak only -> ready (OIDC 200) -> DB migrated to
the target version -> example access token carries `pmgm-api` in `aud` -> API /health/ready 200 -> PASS.
Any failure after the switch: Keycloak stopped, DB dropped and restored from the dump, previous image back, ready.
Keycloak 26.x cannot downgrade a migrated DB in place; that is why the rollback always restores the dump.
Children never inherit the terminal (stdin=/dev/null); do not pipe --run through `tee`.
"""
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tarfile
import time
import urllib.request

OUT = "QA525_KEYCLOAK_UPDATE"
PROJECT = "centenario-qa-lab2"
SERVICES = {"api": "api", "db": "postgres", "kc": "keycloak"}
PORTS = {"api": 8080, "kc": 8080}
DOCKER = "/usr/bin/docker"
SYSTEMCTL = "/usr/bin/systemctl"
STATE = "/var/lib/pmgm-qa525/keycloak-update"
BACKUPS = "/var/backups/pmgm"
AUTOWEB_TIMER = "pmgm-qa525-autoweb.timer"
SCHEMA = "pmgm-qa525-keycloak-update-v1"
REALM, WEB, API_AUD, MAPPER = "pmgm", "pmgm-web", "pmgm-api", "pmgm-api-audience"
HEX40 = re.compile(r"[0-9a-f]{40}\Z")
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
DIGEST = re.compile(r"sha256:[0-9a-f]{64}\Z")
CID = re.compile(r"[0-9a-f]{64}\Z")
VERSION = re.compile(r"\d+\.\d+\.\d+\Z")
IDENT = re.compile(r"[a-z_][a-z0-9_]{0,62}\Z")
SRC = re.compile(r"/home/soporte/qa525-keycloak-[0-9a-f]{40}\Z")
WAIT_S, POLL_S = 900, 5  # first start of a new major/minor: re-augmentation + Liquibase migration
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
KCADM = "/opt/keycloak/bin/kcadm.sh"
CFG = "/tmp/qa525-kcadm-kcupd-%d.config" % os.getpid()
LOGIN = ('P="${KC_HTTP_RELATIVE_PATH:-}"; ' + KCADM + ' config credentials --config "$1" '
         '--server "http://localhost:8080${P%/}" --realm master '
         '--user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null 2>&1')


class Stop(Exception):
    """Fixed UPPER_SNAKE code only; never host text or secrets."""


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def parse_args(argv):
    if len(argv) == 2 and argv[0] == "--rollback" and HEX40.fullmatch(argv[1]):
        return argv[0], argv[1], None, None
    if len(argv) != 4 or argv[0] not in ("--check", "--run"):
        raise Stop("ARGS_INVALID")
    cmd, sha, src, msha = argv
    if not HEX40.fullmatch(sha) or not SRC.fullmatch(src) or not src.endswith(sha) or not HEX64.fullmatch(msha):
        raise Stop("ARGS_INVALID")
    return cmd, sha, src, msha


def load_manifest(raw, sha):
    try:
        m = json.loads(raw.decode("utf-8"))
    except (UnicodeError, ValueError):
        raise Stop("MANIFEST_INVALID") from None
    if type(m) is not dict or set(m) != {"schema", "sha", "keycloak_version", "image"} or m["schema"] != SCHEMA:
        raise Stop("MANIFEST_INVALID")
    i = m["image"]
    if (m["sha"] != sha or type(m["keycloak_version"]) is not str or not VERSION.fullmatch(m["keycloak_version"])
            or type(i) is not dict or set(i) != {"file", "sha256", "image_id"} or i["file"] != "keycloak-image.tar.gz"
            or type(i["sha256"]) is not str or not HEX64.fullmatch(i["sha256"])
            or type(i["image_id"]) is not str or not DIGEST.fullmatch(i["image_id"])):
        raise Stop("MANIFEST_INVALID")
    return m


class Host:
    """Closed docker/systemctl/HTTP primitives (injectable for tests)."""

    def __init__(self, run=None, http=None, clock=time.monotonic, sleep=time.sleep, free=None):
        self._run, self._http = run or self._subprocess, http or self._urllib
        self.clock, self.sleep = clock, sleep
        self.free = free or (lambda path: (lambda s: s.f_bavail * s.f_frsize)(os.statvfs(path)))

    @staticmethod
    def _subprocess(argv, timeout, stdin=None, stdout=None):
        feed = {"input": stdin} if stdin is not None else {"stdin": subprocess.DEVNULL}
        proc = subprocess.run(list(argv), stdout=subprocess.PIPE if stdout is None else stdout,
                              stderr=subprocess.DEVNULL, timeout=timeout, env=ENV, check=False, **feed)
        return proc.returncode, proc.stdout if stdout is None else b""

    @staticmethod
    def _urllib(ip, port, path):
        opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        try:
            with opener.open("http://%s:%d%s" % (ip, port, path), timeout=5) as r:
                return r.status, r.read(1 << 16)
        except Exception:  # noqa: BLE001 - any failure is "not ready"
            return 0, b""

    def run(self, *argv, timeout=60, stdin=None, stdout=None):
        if any(type(a) is not str or "\x00" in a for a in argv):
            raise Stop("ARGV_INVALID")
        return self._run(argv, timeout, stdin=stdin, stdout=stdout)

    def docker(self, *argv, **kw):
        return self.run(DOCKER, *argv, **kw)

    def container(self, svc):
        rc, out = self.docker("ps", "-aq", "--no-trunc", "--filter", "label=com.docker.compose.project=" + PROJECT,
                              "--filter", "label=com.docker.compose.service=" + SERVICES[svc],
                              "--filter", "label=com.docker.compose.oneoff=False")
        ids = out.decode("ascii", "replace").split()
        if rc != 0 or len(ids) != 1 or not CID.fullmatch(ids[0]):
            raise Stop("CONTAINER_AMBIGUOUS_" + svc.upper())
        return ids[0]

    def inspect(self, svc):
        cid = self.container(svc)
        rc, out = self.docker("inspect", "--format", "{{json .}}", cid)
        try:
            doc = json.loads(out.decode("utf-8"))
        except (UnicodeError, ValueError):
            raise Stop("INSPECT_INVALID_" + svc.upper()) from None
        if rc != 0 or type(doc) is not dict or doc.get("Id") != cid:
            raise Stop("INSPECT_INVALID_" + svc.upper())
        labels = doc["Config"].get("Labels") or {}
        nets = doc["NetworkSettings"].get("Networks") or {}
        return {"cid": cid, "image": doc["Image"], "state": doc["State"]["Status"],
                "env": list(doc["Config"].get("Env") or []),
                "files": [f for f in (labels.get("com.docker.compose.project.config_files") or "").split(",") if f],
                "workdir": labels.get("com.docker.compose.project.working_dir") or "",
                "envfiles": [f for f in (labels.get("com.docker.compose.project.environment_file") or "").split(",")
                             if f],
                "ips": {n: (v or {}).get("IPAddress") or "" for n, v in nets.items()}}

    def image_version(self, ref):
        rc, out = self.docker("image", "inspect", "--format",
                              '{{index .Config.Labels "org.opencontainers.image.version"}}', ref)
        v = out.decode("ascii", "replace").strip()
        return v if rc == 0 and VERSION.fullmatch(v) else ""

    def sql(self, db, database, query, timeout=120):
        """Read-only by default; returns the -At rows.  `database` is a checked identifier."""
        if not IDENT.fullmatch(database):
            raise Stop("DB_NAME_INVALID")
        rc, out = self.docker("exec", "-i", db["cid"], "sh", "-c",
                              'psql -U "$POSTGRES_USER" -d "$1" -v ON_ERROR_STOP=1 -At', "sh", database,
                              stdin=query.encode("utf-8"), timeout=timeout)
        if rc != 0:
            raise Stop("SQL_FAILED")
        # psql -At also prints the command tag of `SET default_transaction_read_only=on` ("SET"): not a row.
        # (r1 2027-01-01 20:48 CLT = STOP KC_DB_OWNER_UNKNOWN for that reason, after the image load, Keycloak untouched.)
        return [r for r in out.decode("utf-8", "replace").splitlines() if r and r != "SET"]


def env_value(info, key):
    vals = [e.split("=", 1)[1] for e in info["env"] if e.startswith(key + "=")]
    return vals[0] if len(vals) == 1 else ""


def kc_database(kc):
    name = env_value(kc, "KC_DB_URL_DATABASE")
    if not name:
        m = re.fullmatch(r"jdbc:postgresql://[^/]+/([a-z_][a-z0-9_]*)(?:[?;].*)?", env_value(kc, "KC_DB_URL"))
        name = m.group(1) if m else ""
    if not IDENT.fullmatch(name or ""):
        raise Stop("KC_DB_NAME_UNKNOWN")
    return name


def kc_base(kc):
    rel = env_value(kc, "KC_HTTP_RELATIVE_PATH").strip("/")
    return "/" + (rel + "/" if rel else "")


def compose_args(info, override):
    if not info["files"] or not info["workdir"].startswith("/"):
        raise Stop("COMPOSE_LABELS_INVALID")
    args = ["compose", "-p", PROJECT, "--project-directory", info["workdir"]]
    for f in info["envfiles"]:
        args += ["--env-file", f]
    for f in info["files"]:
        if not f.startswith("/") or not os.path.isfile(f):
            raise Stop("COMPOSE_FILE_MISSING")
        if os.path.dirname(f) != STATE:  # previous overrides of this tool are replaced, not stacked
            args += ["-f", f]
    return args + ["-f", override]


def write_override(image, tag):
    if not DIGEST.fullmatch(image):
        raise Stop("IMAGE_INVALID")
    path = os.path.join(STATE, "override-keycloak-%s.yml" % tag)
    data = ("services:\n  keycloak:\n    image: %s\n" % image).encode("ascii")
    if os.path.exists(path):
        with open(path, "rb") as fh:
            if fh.read() != data:
                raise Stop("OVERRIDE_EXISTS_DIFFERENT")
        return path
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "wb") as fh:
        fh.write(data)
        fh.flush()
        os.fsync(fh.fileno())
    return path


def image_refs(path, config_digest, tag):
    """The image may be known by its config digest (classic store) or its OCI manifest digest (containerd, glmdch)."""
    try:
        with tarfile.open(path, "r:gz") as tf:
            manifest = json.loads(tf.extractfile("manifest.json").read(1 << 20))
            index = json.loads(tf.extractfile("index.json").read(1 << 20))
    except Exception:  # noqa: BLE001 - any archive defect is the same closed stop
        raise Stop("IMAGE_ARCHIVE_INVALID") from None
    if (type(manifest) is not list or len(manifest) != 1 or type(manifest[0]) is not dict
            or manifest[0].get("Config") != "blobs/sha256/" + config_digest[7:]
            or manifest[0].get("RepoTags") != [tag]):
        raise Stop("IMAGE_ARCHIVE_INVALID")
    mans = index.get("manifests") if type(index) is dict else None
    if type(mans) is not list or len(mans) != 1 or type(mans[0]) is not dict or not DIGEST.fullmatch(
            mans[0].get("digest") or ""):
        raise Stop("IMAGE_ARCHIVE_INVALID")
    return {"tag": tag, "ids": {config_digest, mans[0]["digest"]}}


def kc_ready(h, image):
    end = h.clock() + WAIT_S
    while True:
        try:
            kc = h.inspect("kc")
            if kc["image"] == image and kc["state"] == "running":
                ips = sorted(v for v in kc["ips"].values() if v)
                path = kc_base(kc) + "realms/%s/.well-known/openid-configuration" % REALM
                if ips and h._http(ips[0], PORTS["kc"], path)[0] == 200:
                    return kc
        except Stop:
            pass
        if h.clock() >= end:
            return None
        h.sleep(POLL_S)


def api_ready(h):
    end = h.clock() + 240
    while True:
        try:
            api = h.inspect("api")
            ips = sorted(v for v in api["ips"].values() if v)
            if api["state"] == "running" and ips and h._http(ips[0], PORTS["api"], "/health/ready")[0] == 200:
                return True
        except Stop:
            pass
        if h.clock() >= end:
            return False
        h.sleep(POLL_S)


MAPPER_SQL = ("SET default_transaction_read_only=on;\n"
              "SELECT pmc.name || '=' || pmc.value FROM protocol_mapper pm "
              "JOIN protocol_mapper_config pmc ON pmc.protocol_mapper_id = pm.id "
              "JOIN client c ON c.id = pm.client_id JOIN realm r ON r.id = c.realm_id "
              "WHERE r.name = '%s' AND c.client_id = '%s' AND pm.name = '%s' ORDER BY 1;\n" % (REALM, WEB, MAPPER))
VERSION_SQL = ("SET default_transaction_read_only=on;\n"
               "SELECT version FROM migration_model ORDER BY update_time DESC, version DESC LIMIT 1;\n")


def mapper_is_custom(h, db, kdb):
    rows = set(h.sql(db, kdb, MAPPER_SQL))
    return "included.custom.audience=" + API_AUD in rows and not any(r.startswith("included.client.audience=")
                                                                       for r in rows)


def token_aud_api(h, kc):
    """Example access token of one enabled user; 'yes' when `pmgm-api` is in `aud` (only the user id is read)."""
    rc, _ = h.docker("exec", kc["cid"], "sh", "-c", LOGIN, "sh", CFG)
    if rc != 0:
        return "login_failed"
    try:
        def get(*args):
            r, out = h.docker("exec", kc["cid"], KCADM, "get", *args, "-r", REALM, "--config", CFG)
            if r != 0:
                raise Stop("KC_READ_FAILED")
            return json.loads(out.decode("utf-8"))
        web = [c for c in get("clients", "-q", "clientId=" + WEB, "--fields", "id,clientId")
               if isinstance(c, dict) and c.get("clientId") == WEB]
        users = get("users", "-q", "max=1", "-q", "enabled=true", "--fields", "id")
        if len(web) != 1 or not isinstance(users, list) or len(users) != 1 or not users[0].get("id"):
            return "no_user"
        tok = get("clients/%s/evaluate-scopes/generate-example-access-token" % web[0]["id"],
                  "-q", "userId=" + users[0]["id"], "-q", "scope=openid")
        aud = tok.get("aud") if isinstance(tok, dict) else None
        aud = [aud] if isinstance(aud, str) else (aud if isinstance(aud, list) else [])
        return "yes" if API_AUD in aud else "no"
    except (Stop, ValueError, UnicodeError):
        return "read_failed"
    finally:
        h.docker("exec", kc["cid"], "rm", "-f", CFG)


def check(h, sha, src, msha):
    _, out = h.run(SYSTEMCTL, "is-active", AUTOWEB_TIMER)
    if out.decode("ascii", "replace").strip() == "active":
        raise Stop("AUTOWEB_TIMER_ACTIVE")
    mpath = os.path.join(src, "manifest.json")
    if not os.path.isfile(mpath) or sha256_file(mpath) != msha:
        raise Stop("MANIFEST_HASH_MISMATCH")
    with open(mpath, "rb") as fh:
        m = load_manifest(fh.read(), sha)
    tar = os.path.join(src, m["image"]["file"])
    if not os.path.isfile(tar) or sha256_file(tar) != m["image"]["sha256"]:
        raise Stop("IMAGE_HASH_MISMATCH")
    kc, db, api = h.inspect("kc"), h.inspect("db"), h.inspect("api")
    for info, name in ((kc, "KEYCLOAK"), (db, "POSTGRES"), (api, "API")):
        if info["state"] != "running":
            raise Stop(name + "_NOT_RUNNING")
    current = h.image_version(kc["image"])
    if not current:
        raise Stop("CURRENT_VERSION_UNKNOWN")
    if current == m["keycloak_version"]:
        raise Stop("ALREADY_AT_TARGET_VERSION")
    kdb = kc_database(kc)
    if not mapper_is_custom(h, db, kdb):
        raise Stop("MAPPER_NOT_CUSTOM")
    if h.free("/var/lib/docker") < 3 * os.path.getsize(tar) + (1 << 30):
        raise Stop("DISK_LOW")
    compose_args(kc, "/dev/null")
    return {"manifest": m, "kc": kc, "db": db, "api": api, "current": current, "kdb": kdb, "tar": tar}


def restore(h, st):
    """Keycloak stopped -> DB dropped and recreated with its owner -> dump restored -> previous image -> ready."""
    kc = h.inspect("kc")
    h.docker("stop", "--time", "60", kc["cid"], timeout=180)
    db = h.inspect("db")
    kdb, owner = st["kdb"], st["owner"]
    if not (IDENT.fullmatch(kdb) and IDENT.fullmatch(owner)):
        return "ROLLBACK_STATE_INVALID"
    if sha256_file(st["dump"]) != st["dump_sha256"]:
        return "ROLLBACK_DUMP_CHANGED"
    try:
        h.sql(db, "postgres", 'DROP DATABASE IF EXISTS "%s" WITH (FORCE);\nCREATE DATABASE "%s" OWNER "%s";\n'
              % (kdb, kdb, owner), timeout=300)
    except Stop:
        return "ROLLBACK_DB_RECREATE_FAILED"
    with open(st["dump"], "rb") as fh:
        rc, _ = h.docker("exec", "-i", db["cid"], "sh", "-c", 'pg_restore -U "$POSTGRES_USER" -d "$1" --exit-on-error',
                         "sh", kdb, stdin=fh.read(), timeout=1200)
    if rc != 0:
        return "ROLLBACK_RESTORE_FAILED"
    back = write_override(st["prev_image"], st["tag"] + "-rollback")
    rc, _ = h.docker(*compose_args(kc, back), "up", "-d", "--no-deps", "--no-build", "--pull", "never", "keycloak",
                     timeout=600)
    if rc != 0 or kc_ready(h, st["prev_image"]) is None:
        return "ROLLBACK_KEYCLOAK_NOT_READY"
    return "ROLLED_BACK"


def safe_restore(h, st):
    try:
        return restore(h, st)
    except Stop as e:
        return "ROLLBACK_" + (e.args[0] if e.args else "UNKNOWN")
    except Exception as e:  # noqa: BLE001 - closed output
        return "ROLLBACK_UNEXPECTED_" + type(e).__name__.upper()


def run(h, sha, src, msha):
    f = check(h, sha, src, msha)
    m, kc, db, kdb = f["manifest"], f["kc"], f["db"], f["kdb"]
    tag = sha[:12]
    os.makedirs(STATE, mode=0o700, exist_ok=True)
    state_path = os.path.join(STATE, "%s.json" % sha)
    if os.path.exists(state_path):
        raise Stop("RUN_ALREADY_ATTEMPTED")
    work = os.path.join(STATE, sha)
    os.makedirs(work, mode=0o700, exist_ok=True)  # a STOP before the state file (no effect) may be retried
    # 1. payload copied to a root directory, re-hashed, loaded, id and version checked
    dst = os.path.join(work, m["image"]["file"])
    shutil.copyfile(f["tar"], dst)
    os.chmod(dst, 0o600)
    if sha256_file(dst) != m["image"]["sha256"]:
        raise Stop("PAYLOAD_CHANGED_DURING_COPY")
    expected = image_refs(dst, m["image"]["image_id"], "pmgm-keycloak:qa-%s" % sha)
    rc, _ = h.docker("load", "--quiet", "--input", dst, timeout=900)
    rc2, out = h.docker("image", "inspect", "--format", "{{.Id}}", expected["tag"])
    target = out.decode("ascii", "replace").strip()
    if rc != 0 or rc2 != 0 or target not in expected["ids"]:
        raise Stop("IMAGE_LOAD_MISMATCH")
    if h.image_version(target) != m["keycloak_version"]:
        raise Stop("IMAGE_VERSION_MISMATCH")
    # 2. backup of the Keycloak database (custom format), verified readable, and its owner for the rollback
    owner = h.sql(db, "postgres", "SET default_transaction_read_only=on;\n"
                  "SELECT pg_get_userbyid(datdba) FROM pg_database WHERE datname = '%s';\n" % kdb)
    if len(owner) != 1 or not IDENT.fullmatch(owner[0]):
        raise Stop("KC_DB_OWNER_UNKNOWN")
    os.makedirs(BACKUPS, mode=0o700, exist_ok=True)
    dump = os.path.join(BACKUPS, "qa525-keycloak-update-%s-%s.dump" % (
        tag, time.strftime("%Y%m%dT%H%M%SZ", time.gmtime())))
    fd = os.open(dump, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "wb") as fh:
        rc, _ = h.docker("exec", db["cid"], "sh", "-c", 'pg_dump -U "$POSTGRES_USER" -d "$1" -Fc', "sh", kdb,
                         stdout=fh, timeout=1200)
    if rc != 0 or os.path.getsize(dump) < 1024:
        raise Stop("BACKUP_FAILED")
    with open(dump, "rb") as fh:
        rc, out = h.docker("exec", "-i", db["cid"], "pg_restore", "-l", stdin=fh.read(), timeout=600)
    if rc != 0 or b"TABLE DATA" not in out:
        raise Stop("BACKUP_UNREADABLE")
    st = {"sha": sha, "tag": tag, "kdb": kdb, "owner": owner[0], "prev_image": kc["image"],
          "prev_version": f["current"], "target_image": target, "dump": dump, "dump_sha256": sha256_file(dump)}
    fd = os.open(state_path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as fh:
        json.dump(st, fh, sort_keys=True)
    # 3. switch: only keycloak, image-only override on top of its own compose files
    override = write_override(target, tag)
    rc, _ = h.docker(*compose_args(kc, override), "up", "-d", "--no-deps", "--no-build", "--pull", "never",
                     "keycloak", timeout=600)
    reason = None
    if rc != 0:
        reason = "KEYCLOAK_UP_FAILED"
    else:
        new = kc_ready(h, target)
        if new is None:
            reason = "KEYCLOAK_NOT_READY"
        else:
            got = h.sql(h.inspect("db"), kdb, VERSION_SQL)
            if got != [m["keycloak_version"]]:
                reason = "KC_DB_NOT_MIGRATED"
            else:
                aud = token_aud_api(h, new)
                if aud != "yes":
                    reason = "TOKEN_AUD_API_" + aud.upper()
                elif not api_ready(h):
                    reason = "API_NOT_READY"
    if reason:
        raise Stop("%s_%s" % (reason, safe_restore(h, st)))
    return {"version": m["keycloak_version"], "image": target, "backup_sha256": st["dump_sha256"]}


def rollback(h, sha):
    state_path = os.path.join(STATE, "%s.json" % sha)
    if not os.path.isfile(state_path):
        raise Stop("NO_STATE_FOR_SHA")
    with open(state_path, "r", encoding="utf-8") as fh:
        st = json.load(fh)
    _, out = h.run(SYSTEMCTL, "is-active", AUTOWEB_TIMER)
    if out.decode("ascii", "replace").strip() == "active":
        raise Stop("AUTOWEB_TIMER_ACTIVE")
    result = restore(h, st)
    if result != "ROLLED_BACK":
        raise Stop(result)
    return st


def main(argv, host=None):
    try:
        cmd, sha, src, msha = parse_args(argv)
        if os.geteuid() != 0:
            raise Stop("NOT_ROOT")
        h = host or Host()
        if cmd == "--check":
            f = check(h, sha, src, msha)
            print("%s=CHECK_OK current=%s target=%s kc_now=%s mapper=custom" % (
                OUT, f["current"], f["manifest"]["keycloak_version"], f["kc"]["image"][7:19]))
        elif cmd == "--run":
            r = run(h, sha, src, msha)
            print("%s=PASS sha=%s version=%s image=%s token_aud_api=yes backup_sha256=%s" % (
                OUT, sha[:12], r["version"], r["image"][7:19], r["backup_sha256"][:16]))
        else:
            st = rollback(h, sha)
            print("%s=ROLLED_BACK sha=%s version=%s image=%s" % (OUT, sha[:12], st["prev_version"],
                                                                  st["prev_image"][7:19]))
        return 0
    except Stop as e:
        print("%s=STOP %s" % (OUT, e.args[0] if e.args else "UNKNOWN"))
        return 1
    except Exception as e:  # noqa: BLE001 - closed output, class name only
        print("%s=STOP UNEXPECTED_%s" % (OUT, type(e).__name__.upper()))
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
