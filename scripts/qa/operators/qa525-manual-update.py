#!/usr/bin/env python3
"""QA525 manual update of QA glmdch to a `dev` SHA (API + WEB + EF migrations), ONE run, ONE Sponsor "Autorizo".

Phase B v0 of #1010 (Sponsor 2026-12-05: migrations prepared automatically, one authorization).  QA only, never main.
Images are built by .github/workflows/qa-manual-update-images.yml (release `qa-manual-<sha>`) and carried by the
Sponsor's phone (glmdch has no egress) to a directory of the `soporte` user.  Lessons of the 2026-12-04 cut kept:
containers found with `ps -aq` by compose labels, HTTP to the container IP (glmdch does not resolve its own domain),
no signed GO / nonce journal (Sponsor decision: simplified QA mode), one closed output line.

  --check <sha> <src_dir> <manifest_sha256>   read only: payload, containers, DB access, timer, migrator secret
  --run   <sha> <src_dir> <manifest_sha256>   the update, exactly once per sha (O_EXCL marker)

--run: copy payload to a root dir and re-hash -> docker load + image id check -> pg_dump backup (verified with
pg_restore -l) -> migrations with the NEW API image in RunMigrationsAndExit mode as pmgm_migrator through
`docker compose run` (same compose files/volumes/network as the running API) -> BD2 grants (scripts/grant-pilot-db2.sh
SQL, as pmgm_migrator via SET ROLE) -> recreate API (image-only override, health) -> recreate WEB (health + served
source_sha).  A failed API/WEB health rolls that service back to its previous image once (the schema stays migrated:
the two migrations of 2026-12-05 are additive).  A STOP is never retried: read the state with --check.
"""
import hashlib
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import tarfile
import time
import urllib.request

OUT = "QA525_MANUAL_UPDATE"
PROJECT = "centenario-qa-lab2"
SERVICES = {"api": "api", "web": "web", "db": "postgres", "kc": "keycloak"}
PORTS = {"api": 8080, "web": 80, "kc": 8080}
THEME_DEST = "/opt/keycloak/themes/glmch"  # bind mount of the GLMCh login theme inside the Keycloak container
THEME_HOST_PREFIX = "/opt/centenario/"  # glmdch: /opt/centenario/qa-keycloak-theme-560/glmch (RO inventory 2026-12-06)
DOCKER = "/usr/bin/docker"
SYSTEMCTL = "/usr/bin/systemctl"
SECRETS_ENV = "/etc/pmgm/srv01.env"
MIGRATOR_KEY = "PMGM_QA_MIGRATOR_DB_PASSWORD"
STATE = "/var/lib/pmgm-qa525/manual-update"
BACKUPS = "/var/backups/pmgm"
AUTOWEB_TIMER = "pmgm-qa525-autoweb.timer"
SCHEMA = "pmgm-qa525-manual-update-v1"
SCHEMA_V2 = "pmgm-qa525-manual-update-v2"  # + "theme": Keycloak login theme tar (infrastructure/keycloak/themes/glmch)
HEX40 = re.compile(r"[0-9a-f]{40}\Z")
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
DIGEST = re.compile(r"sha256:[0-9a-f]{64}\Z")
CID = re.compile(r"[0-9a-f]{64}\Z")
SRC = re.compile(r"/home/soporte/qa525-manual-[0-9a-f]{40}\Z")
WAIT_S, POLL_S = 240, 5
# Run id: bumped when a run of the SAME sha stopped before any effect and the Sponsor authorised a new attempt.
# r1 (2026-12-06 00:07 CLT) = STOP IMAGE_LOAD_MISMATCH_API: glmdch uses the containerd image store (docker 29), whose
# image Id is the OCI manifest digest, not the config digest published by CI.  The r1 marker stays as evidence.
# r2 (2026-12-11 20:26 CLT, sha 6474df13) = STOP UNEXPECTED_TIMEOUTEXPIRED in step 3 (migrator `compose run` did not
# return within 900 s; DB intact, app unchanged).  r3: children get stdin=/dev/null, the migrator's output goes to a
# root-only log and a timeout becomes MIGRATIONS_TIMEOUT_APP_UNCHANGED with the one-off container removed.
RUN_ID = "r3"
MIGRATE_TIMEOUT_S = 900
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LANG": "C.UTF-8"}

# SQL of scripts/grant-pilot-db2.sh (test-enforced byte equality with the heredoc), run as pmgm_migrator.
GRANTS_SQL = r"""BEGIN;
-- El rol limitado solo puede conceder permisos sobre objetos que posee.
-- Evita warnings de GRANT ignorados en objetos heredados de otro dueño.
DO $owner$
BEGIN
  -- pg_database_owner is only safe when this database is actually owned
  -- by the restricted migrator. Otherwise public can hide a different owner.
  IF NOT EXISTS (
    SELECT 1 FROM pg_database
    WHERE datname = current_database()
      AND datdba = 'pmgm_migrator'::regrole
  ) THEN
    RAISE EXCEPTION 'QA525_DB_GRANTS_OWNER_MISMATCH';
  END IF;
  IF EXISTS (
    SELECT 1 FROM pg_namespace n
    WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg_%'
      AND n.nspowner NOT IN ('pmgm_migrator'::regrole, 'pg_database_owner'::regrole)
  ) OR EXISTS (
    SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
    WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg_%'
      AND c.relkind IN ('r', 'p', 'v', 'm', 'f', 'S')
      AND c.relowner <> 'pmgm_migrator'::regrole
  ) THEN
    RAISE EXCEPTION 'QA525_DB_GRANTS_OWNER_MISMATCH';
  END IF;
END;
$owner$;
DO $grant$
DECLARE schema_name text;
BEGIN
  FOR schema_name IN
    SELECT nspname FROM pg_namespace
    WHERE nspname <> 'information_schema' AND nspname NOT LIKE 'pg_%'
  LOOP
    EXECUTE format('GRANT USAGE ON SCHEMA %I TO pmgm_runtime', schema_name);
    EXECUTE format('REVOKE CREATE ON SCHEMA %I FROM pmgm_runtime, pmgm_reports', schema_name);
    EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO pmgm_runtime', schema_name);
    EXECUTE format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO pmgm_runtime', schema_name);
    EXECUTE format('REVOKE TRUNCATE, REFERENCES, TRIGGER ON ALL TABLES IN SCHEMA %I FROM pmgm_runtime', schema_name);
    -- Nuevas tablas/secuencias EF posteriores heredarán DML, pero nunca TRUNCATE ni TRIGGER.
    EXECUTE format('ALTER DEFAULT PRIVILEGES FOR ROLE pmgm_migrator IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO pmgm_runtime', schema_name);
    EXECUTE format('ALTER DEFAULT PRIVILEGES FOR ROLE pmgm_migrator IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO pmgm_runtime', schema_name);
    -- Informes: denegar acceso directo a datos; autorizar vistas una por una tras revisión.
    EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA %I FROM pmgm_reports', schema_name);
    EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA %I FROM pmgm_reports', schema_name);
  END LOOP;
END;
$grant$;
-- El runtime NO posee el objeto y jamás modifica ni deshabilita triggers de auditoría.
REVOKE UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER ON core.audit_events FROM pmgm_runtime;
GRANT SELECT, INSERT ON core.audit_events TO pmgm_runtime;
-- El job también se usa antes de esta migración: la tabla puede no existir aún.
-- Una vez creada, cada reejecución revoca el GRANT global y comprueba
-- privilegios efectivos, incluidos los heredados. La migración del corte
-- verifica por separado que la tabla exista antes de habilitar escritura.
DO $verify_workshop$
BEGIN
  IF to_regclass('core.workshop_status_transitions') IS NOT NULL THEN
    EXECUTE 'REVOKE UPDATE, DELETE, TRUNCATE ON core.workshop_status_transitions FROM pmgm_runtime';
    IF NOT (
      has_table_privilege('pmgm_runtime', 'core.workshop_status_transitions', 'SELECT')
      AND has_table_privilege('pmgm_runtime', 'core.workshop_status_transitions', 'INSERT')
      AND NOT has_table_privilege('pmgm_runtime', 'core.workshop_status_transitions', 'UPDATE')
      AND NOT has_table_privilege('pmgm_runtime', 'core.workshop_status_transitions', 'DELETE')
      AND NOT has_table_privilege('pmgm_runtime', 'core.workshop_status_transitions', 'TRUNCATE')
    ) THEN
      RAISE EXCEPTION 'QA525_WORKSHOP_TRANSITIONS_RUNTIME_PRIVILEGES_INVALID';
    END IF;
  END IF;
END;
$verify_workshop$;
-- El historial de EF Core controla qué migraciones se aplican. El runtime
-- jamás debe consultarlo o alterarlo, incluso si recibe DML por esquema.
-- El migrador mantiene ownership y permisos para nuevas migraciones.
REVOKE ALL PRIVILEGES ON TABLE public."__EFMigrationsHistory"
  FROM pmgm_runtime, pmgm_reports;
COMMIT;
"""


class Stop(Exception):
    """Fixed UPPER_SNAKE code only; never host text or secrets."""


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def parse_args(argv):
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
    keys = {"schema", "sha", "api", "web"}
    if type(m) is not dict or m.get("sha") != sha or not (
            (m.get("schema") == SCHEMA and set(m) == keys) or (m.get("schema") == SCHEMA_V2 and set(m) == keys | {"theme"})):
        raise Stop("MANIFEST_INVALID")
    if "theme" in m:
        t = m["theme"]
        if (type(t) is not dict or set(t) != {"file", "sha256"} or t["file"] != "keycloak-theme.tar.gz"
                or type(t["sha256"]) is not str or not HEX64.fullmatch(t["sha256"])):
            raise Stop("MANIFEST_INVALID")
    for svc in ("api", "web"):
        e = m[svc]
        if (type(e) is not dict or set(e) != {"file", "sha256", "image_id"} or e["file"] != svc + "-image.tar.gz"
                or type(e["sha256"]) is not str or not HEX64.fullmatch(e["sha256"])
                or type(e["image_id"]) is not str or not DIGEST.fullmatch(e["image_id"])):
            raise Stop("MANIFEST_INVALID")
    return m


def read_secret(path, key):
    """KEY=VALUE from a root 0600 env file; the value never leaves memory."""
    st = os.lstat(path)
    if st.st_uid != 0 or st.st_mode & 0o077:
        raise Stop("SECRETS_ENV_NOT_ROOT_0600")
    with open(path, encoding="utf-8") as fh:
        for line in fh:
            k, sep, v = line.rstrip("\n").partition("=")
            if sep and k.strip() == key:
                v = v.strip()
                if len(v) >= 2 and v[0] == v[-1] and v[0] in "'\"":
                    v = v[1:-1]
                if not v or any(c in v for c in ";\n\r\x00"):
                    raise Stop("MIGRATOR_SECRET_INVALID")
                return v
    raise Stop("MIGRATOR_SECRET_MISSING")


def with_credentials(conn, user, password):
    """Same connection string with Username/Password replaced (keys matched case-insensitively)."""
    parts, seen = [], set()
    for item in conn.split(";"):
        if not item.strip():
            continue
        k, sep, v = item.partition("=")
        key = k.strip().lower()
        if not sep:
            raise Stop("CONNECTION_STRING_INVALID")
        if key in ("username", "user id", "userid", "user"):
            v, key = user, "username"
        elif key == "password":
            v = password
        seen.add(key)
        parts.append(k.strip() + "=" + v)
    if not {"username", "password", "host"} <= seen:
        raise Stop("CONNECTION_STRING_INVALID")
    return ";".join(parts)


class Host:
    """Closed docker/systemctl/HTTP primitives (injectable for tests)."""

    def __init__(self, run=None, http=None, clock=time.monotonic, sleep=time.sleep):
        self._run, self._http = run or self._subprocess, http or self._urllib
        self.clock, self.sleep = clock, sleep

    @staticmethod
    def _subprocess(argv, timeout, stdin=None, stdout=None, env=None, merge_stderr=False):
        # Never inherit the operator's terminal: a child waiting on a tty prompt would hang until the timeout.
        feed = {"input": stdin} if stdin is not None else {"stdin": subprocess.DEVNULL}
        proc = subprocess.run(list(argv), stdout=subprocess.PIPE if stdout is None else stdout,
                              stderr=subprocess.STDOUT if merge_stderr else subprocess.DEVNULL, timeout=timeout,
                              env=env or ENV, check=False, **feed)
        return proc.returncode, proc.stdout if stdout is None else b""

    @staticmethod
    def _urllib(ip, port, path):
        opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        try:
            with opener.open("http://%s:%d%s" % (ip, port, path), timeout=5) as r:
                return r.status, r.read(1 << 16)
        except Exception:  # noqa: BLE001 - any failure is "not ready"
            return 0, b""

    def run(self, *argv, timeout=60, stdin=None, stdout=None, env=None, merge_stderr=False):
        if any(type(a) is not str or "\x00" in a for a in argv):
            raise Stop("ARGV_INVALID")
        extra = {"merge_stderr": True} if merge_stderr else {}
        return self._run(argv, timeout, stdin=stdin, stdout=stdout, env=env, **extra)

    def docker(self, *argv, **kw):
        return self.run(DOCKER, *argv, **kw)

    def container(self, svc, running=False):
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
                "restarts": doc.get("RestartCount", 0), "env": list(doc["Config"].get("Env") or []),
                "files": [f for f in (labels.get("com.docker.compose.project.config_files") or "").split(",") if f],
                "workdir": labels.get("com.docker.compose.project.working_dir") or "",
                "envfiles": [f for f in (labels.get("com.docker.compose.project.environment_file") or "").split(",")
                             if f],
                "ips": {n: (v or {}).get("IPAddress") or "" for n, v in nets.items()},
                "mounts": [((mt or {}).get("Source") or "", (mt or {}).get("Destination") or "")
                           for mt in (doc.get("Mounts") or [])]}

    def http(self, ip, svc, path):
        return self._http(ip, PORTS[svc], path)


def compose_args(info, override):
    if not info["files"] or not info["workdir"].startswith("/"):
        raise Stop("COMPOSE_LABELS_INVALID")
    args = ["compose", "-p", PROJECT, "--project-directory", info["workdir"]]
    for f in info["envfiles"]:
        args += ["--env-file", f]
    for f in info["files"]:
        if not f.startswith("/") or not os.path.isfile(f):
            raise Stop("COMPOSE_FILE_MISSING")
        args += ["-f", f]
    return args + ["-f", override]


def remove_oneoff(h, svc):
    """Remove compose one-off containers of a service (left behind when the CLI is killed on timeout)."""
    rc, out = h.docker("ps", "-aq", "--no-trunc", "--filter", "label=com.docker.compose.project=" + PROJECT,
                       "--filter", "label=com.docker.compose.service=" + SERVICES[svc],
                       "--filter", "label=com.docker.compose.oneoff=True")
    for cid in out.decode("ascii", "replace").split() if rc == 0 else ():
        if CID.fullmatch(cid):
            h.docker("rm", "-f", cid, timeout=120)


def write_override(svc, image, tag):
    if not DIGEST.fullmatch(image):
        raise Stop("IMAGE_INVALID")
    path = os.path.join(STATE, "override-%s-%s.yml" % (svc, tag))
    data = ("services:\n  %s:\n    image: %s\n" % (SERVICES[svc], image)).encode("ascii")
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


def served_sha(code, body):
    if code != 200:
        return ""
    try:
        doc = json.loads(body.decode("utf-8"))
    except (UnicodeError, ValueError):
        return ""
    sha = doc.get("source_sha") if type(doc) is dict else None
    return sha if type(sha) is str and HEX40.fullmatch(sha) else ""


def ip_of(info, shared):
    ip = info["ips"].get(shared) or ""
    if not re.fullmatch(r"\d{1,3}(?:\.\d{1,3}){3}", ip):
        raise Stop("CONTAINER_IP_MISSING")
    return ip


def shared_network(api, db):
    nets = sorted(set(api["ips"]) & set(db["ips"]))
    if not nets:
        raise Stop("NO_SHARED_NETWORK")
    return nets[0]


def healthy(h, svc, shared, image, sha=None):
    end = h.clock() + WAIT_S
    while True:
        try:
            info = h.inspect(svc)
            if info["image"] == image and info["state"] == "running":
                ip = ip_of(info, shared)
                if svc == "api" and h.http(ip, "api", "/health/ready")[0] == 200:
                    return True
                if (svc == "web" and h.http(ip, "web", "/health/web")[0] == 200
                        and served_sha(*h.http(ip, "web", "/qa-version.json")) == sha):
                    return True
        except Stop:
            pass
        if h.clock() >= end:
            return False
        h.sleep(POLL_S)


def check(h, sha, src, msha, *, secrets_env=SECRETS_ENV):
    """Read-only.  Returns the facts --run needs."""
    mpath = os.path.join(src, "manifest.json")
    with open(mpath, "rb") as fh:
        raw = fh.read(1 << 16)
    if hashlib.sha256(raw).hexdigest() != msha:
        raise Stop("MANIFEST_HASH_MISMATCH")
    m = load_manifest(raw, sha)
    for svc in ("api", "web", "theme"):
        if svc in m and sha256_file(os.path.join(src, m[svc]["file"])) != m[svc]["sha256"]:
            raise Stop("PAYLOAD_HASH_MISMATCH_" + svc.upper())
    _, out = h.run(SYSTEMCTL, "is-active", AUTOWEB_TIMER)
    if out.decode("ascii", "replace").strip() == "active":
        raise Stop("AUTOWEB_TIMER_ACTIVE")
    api, web, db = h.inspect("api"), h.inspect("web"), h.inspect("db")
    if api["state"] != "running" or web["state"] != "running" or db["state"] != "running":
        raise Stop("SERVICES_NOT_RUNNING")
    shared = shared_network(api, db)
    if not web["ips"].get(shared):
        raise Stop("WEB_NOT_ON_SHARED_NETWORK")
    current = served_sha(*h.http(ip_of(web, shared), "web", "/qa-version.json"))
    if h.http(ip_of(api, shared), "api", "/health/ready")[0] != 200:
        raise Stop("API_NOT_HEALTHY_BEFORE")
    conn = [e.split("=", 1)[1] for e in api["env"] if e.startswith("ConnectionStrings__MainDatabase=")]
    if len(conn) != 1:
        raise Stop("CONNECTION_STRING_MISSING")
    with_credentials(conn[0], "pmgm_migrator", read_secret(secrets_env, MIGRATOR_KEY))
    compose_args(api, "/dev/null"), compose_args(web, "/dev/null")
    if "theme" in m:
        kc = h.inspect("kc")
        srcs = [s for s, d in kc["mounts"] if d == THEME_DEST]
        if kc["state"] != "running" or len(srcs) != 1 or not srcs[0].startswith(THEME_HOST_PREFIX):
            raise Stop("THEME_MOUNT_UNKNOWN")
    rc, out = h.docker("exec", db["cid"], "sh", "-c", 'psql -U "$POSTGRES_USER" -d pmgm -XAtc "select 1"')
    if rc != 0 or out.strip() != b"1":
        raise Stop("DB_LOCAL_ACCESS_FAILED")
    return {"manifest": m, "api": api, "web": web, "db": db, "shared": shared, "current": current, "conn": conn[0]}


def image_refs(path, config_digest, tag):
    """From the hashed docker-save archive: the image may be known to the daemon by its config digest (classic store)
    or by its OCI manifest digest (containerd image store, glmdch).  Both must belong to THIS archive and tag."""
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


def _marker(sha):
    os.makedirs(STATE, mode=0o700, exist_ok=True)
    try:
        fd = os.open(os.path.join(STATE, "%s.%s.started" % (sha, RUN_ID)), os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    except FileExistsError:
        raise Stop("ALREADY_RUN_FOR_THIS_SHA") from None
    os.write(fd, ("%d\n" % int(time.time())).encode("ascii"))
    os.fsync(fd)
    os.close(fd)


def _result(sha, doc):
    path = os.path.join(STATE, "%s.%s.result.json" % (sha, RUN_ID))
    with open(path, "w", encoding="ascii") as fh:
        json.dump(doc, fh, sort_keys=True)
    os.chmod(path, 0o600)


def _tree(root):
    """{relative path: sha256} of regular files; any symlink/special file makes the tree invalid."""
    out = {}
    for dirpath, dirnames, filenames in os.walk(root):
        for name in dirnames + filenames:
            full = os.path.join(dirpath, name)
            st = os.lstat(full)
            if stat.S_ISLNK(st.st_mode) or not (stat.S_ISDIR(st.st_mode) or stat.S_ISREG(st.st_mode)):
                raise Stop("THEME_TREE_INVALID")
            if stat.S_ISREG(st.st_mode):
                out[os.path.relpath(full, root)] = sha256_file(full)
    return out


def _extract_theme(tar_path, dest):
    """Safe extraction of `glmch/...` regular files and dirs only (root-owned, 0755/0644)."""
    os.makedirs(dest, mode=0o755)
    with tarfile.open(tar_path, "r:gz") as tf:
        for member in tf.getmembers():
            name = member.name.rstrip("/")
            parts = name.split("/")
            if (not parts or parts[0] != "glmch" or any(p in ("", ".", "..") for p in parts)
                    or not (member.isdir() or member.isreg()) or len(tf.getmembers()) > 2000):
                raise Stop("THEME_ARCHIVE_INVALID")
            target = os.path.join(dest, *parts)
            if member.isdir():
                os.makedirs(target, mode=0o755, exist_ok=True)
                os.chmod(target, 0o755)
            else:
                os.makedirs(os.path.dirname(target), mode=0o755, exist_ok=True)
                with tf.extractfile(member) as src, open(target, "wb") as dst:
                    shutil.copyfileobj(src, dst)
                os.chmod(target, 0o644)
    root = os.path.join(dest, "glmch")
    if not os.path.isfile(os.path.join(root, "login", "theme.properties")):
        raise Stop("THEME_ARCHIVE_INVALID")
    return root


def _kc_ready(h, shared):
    end = h.clock() + WAIT_S
    while True:
        try:
            info = h.inspect("kc")
            if info["state"] == "running":
                rel = [e.split("=", 1)[1] for e in info["env"] if e.startswith("KC_HTTP_RELATIVE_PATH=")]
                base = "/" + (rel[0].strip("/") + "/" if rel and rel[0].strip("/") else "")
                ips = sorted(v for v in info["ips"].values() if v)
                if ips and h.http(ips[0], "kc", base + "realms/pmgm/.well-known/openid-configuration")[0] == 200:
                    return True
        except Stop:
            pass
        if h.clock() >= end:
            return False
        h.sleep(POLL_S)


def deploy_theme(h, tar_path, tar_sha, work, shared):
    if sha256_file(tar_path) != tar_sha:
        raise Stop("PAYLOAD_HASH_MISMATCH_THEME")
    kc = h.inspect("kc")
    srcs = [s for s, d in kc["mounts"] if d == THEME_DEST]
    if len(srcs) != 1 or not srcs[0].startswith(THEME_HOST_PREFIX) or not os.path.isdir(srcs[0]):
        return "THEME_MOUNT_UNKNOWN"
    live = srcs[0]
    new_root = _extract_theme(tar_path, os.path.join(work, "theme"))
    if _tree(new_root) == _tree(live):
        return "UNCHANGED"
    stamp = time.strftime("%Y%m%dT%H%M%SZ", time.gmtime())
    staged, old = live + ".new-" + stamp, live + ".superseded-" + stamp
    shutil.copytree(new_root, staged)
    os.rename(live, old)
    os.rename(staged, live)
    rc, _ = h.docker("restart", kc["cid"], timeout=300)
    if rc == 0 and _kc_ready(h, shared):
        return "UPDATED"
    os.rename(live, live + ".failed-" + stamp)  # back to the previous theme, keeping the failed one as evidence
    os.rename(old, live)
    rc, _ = h.docker("restart", kc["cid"], timeout=300)
    return "THEME_ROLLED_BACK" if rc == 0 and _kc_ready(h, shared) else "THEME_ROLLBACK_FAILED"


def grants_sql(source_text):
    m = re.search(r"<<'SQL'\n(.*?\n)SQL\n", source_text, re.S)
    if not m:
        raise Stop("GRANTS_SQL_MISSING")
    return m.group(1)


def run(h, sha, src, msha, *, secrets_env=SECRETS_ENV):
    facts = check(h, sha, src, msha, secrets_env=secrets_env)
    m, api, web, db, shared = facts["manifest"], facts["api"], facts["web"], facts["db"], facts["shared"]
    _marker(sha)
    tag = sha[:12]
    work = os.path.join(STATE, "%s.%s" % (sha, RUN_ID))
    os.makedirs(work, mode=0o700)
    targets = {}
    # 1. payload copied to a root directory, re-hashed, loaded, image id checked
    for svc in ("api", "web"):
        dst = os.path.join(work, m[svc]["file"])
        shutil.copyfile(os.path.join(src, m[svc]["file"]), dst)
        os.chmod(dst, 0o600)
        if sha256_file(dst) != m[svc]["sha256"]:
            raise Stop("PAYLOAD_CHANGED_DURING_COPY")
        expected = image_refs(dst, m[svc]["image_id"], "pmgm-%s:manual-%s" % (svc, sha))
        rc, _ = h.docker("load", "--quiet", "--input", dst, timeout=900)
        rc2, out = h.docker("image", "inspect", "--format", "{{.Id}}", expected["tag"])
        loaded = out.decode("ascii", "replace").strip()
        if rc != 0 or rc2 != 0 or loaded not in expected["ids"]:
            raise Stop("IMAGE_LOAD_MISMATCH_" + svc.upper())
        targets[svc] = loaded
    # 2. backup of the pmgm database (custom format), verified readable
    os.makedirs(BACKUPS, mode=0o700, exist_ok=True)
    dump = os.path.join(BACKUPS, "qa525-manual-update-%s-%s.dump" % (tag, time.strftime("%Y%m%dT%H%M%SZ",
                                                                                         time.gmtime())))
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
    backup_sha = sha256_file(dump)
    # 3. EF migrations with the NEW API image, as pmgm_migrator, through the running API's own compose config
    override_api = write_override("api", targets["api"], tag)
    env = dict(ENV, ConnectionStrings__MainDatabase=with_credentials(
        facts["conn"], "pmgm_migrator", read_secret(secrets_env, MIGRATOR_KEY)))
    log = os.path.join(work, "migrator.log")  # root 0600, never printed: read by the operator on the host only
    fd = os.open(log, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    try:
        with os.fdopen(fd, "wb") as fh:
            rc, _ = h.docker(*compose_args(api, override_api), "run", "--rm", "--no-deps", "-T",
                             "-e", "ConnectionStrings__MainDatabase", "-e", "Database__ApplyMigrationsOnStartup=true",
                             "-e", "Database__RunMigrationsAndExit=true", SERVICES["api"], timeout=MIGRATE_TIMEOUT_S,
                             env=env, stdout=fh, merge_stderr=True)
    except subprocess.TimeoutExpired:
        remove_oneoff(h, "api")
        raise Stop("MIGRATIONS_TIMEOUT_APP_UNCHANGED") from None
    finally:
        del env
    if rc != 0:
        raise Stop("MIGRATIONS_FAILED_APP_UNCHANGED")
    # 4. BD2 grants (idempotent), as the owner role, no password
    rc, out = h.docker("exec", "-i", db["cid"], "sh", "-c",
                       'psql -U "$POSTGRES_USER" -d pmgm -X -q -v ON_ERROR_STOP=1',
                       stdin=("SET ROLE pmgm_migrator;\n" + GRANTS_SQL).encode("utf-8"), timeout=300)
    if rc != 0:
        raise Stop("GRANTS_FAILED_APP_UNCHANGED")
    report = {"sha": sha, "backup": dump, "backup_sha256": backup_sha, "previous_sha": facts["current"],
              "previous_api": api["image"], "previous_web": web["image"]}
    # 5. API, then WEB; each rolls back once to its previous image on a failed health
    for svc, info, target in (("api", api, targets["api"]), ("web", web, targets["web"])):
        override = write_override(svc, target, tag)
        rc, _ = h.docker(*compose_args(info, override), "up", "-d", "--no-deps", "--no-build", "--pull", "never",
                         "--force-recreate", SERVICES[svc], timeout=600)
        if rc == 0 and healthy(h, svc, shared, target, sha if svc == "web" else None):
            report[svc] = target
            continue
        back = write_override(svc, info["image"], tag + "-rollback")
        rc, _ = h.docker(*compose_args(info, back), "up", "-d", "--no-deps", "--no-build", "--pull", "never",
                         "--force-recreate", SERVICES[svc], timeout=600)
        ok = rc == 0 and healthy(h, svc, shared, info["image"], facts["current"] if svc == "web" else None)
        report["stop"] = "%s_UNHEALTHY_%s" % (svc.upper(), "ROLLED_BACK" if ok else "ROLLBACK_FAILED")
        _result(sha, report)
        raise Stop(report["stop"])
    # 6. Keycloak login theme (manifest v2): only when its files changed; Keycloak restart = theme cache cleared
    if "theme" in m:
        report["theme"] = deploy_theme(h, os.path.join(src, m["theme"]["file"]), m["theme"]["sha256"], work, shared)
        if report["theme"] not in ("UNCHANGED", "UPDATED"):
            report["stop"] = report["theme"]
            _result(sha, report)
            raise Stop(report["stop"])
    report["result"] = "PASS"
    _result(sha, report)
    return report


def main(argv):
    try:
        cmd, sha, src, msha = parse_args(argv)
        if os.geteuid() != 0:
            raise Stop("NOT_ROOT")
        h = Host()
        if cmd == "--check":
            f = check(h, sha, src, msha)
            print("%s=CHECK_OK current=%s target=%s api_now=%s web_now=%s" % (
                OUT, f["current"][:12] or "?", sha[:12], f["api"]["image"][7:19], f["web"]["image"][7:19]))
            return 0
        r = run(h, sha, src, msha)
        print("%s=PASS sha=%s api=%s web=%s backup_sha256=%s" % (OUT, sha[:12], r["api"][7:19], r["web"][7:19],
                                                                   r["backup_sha256"][:16]))
        return 0
    except Stop as e:
        print("%s=STOP %s" % (OUT, e.args[0] if e.args else "UNKNOWN"))
        return 1
    except Exception as e:  # noqa: BLE001 - closed output, class name only
        print("%s=STOP UNEXPECTED_%s" % (OUT, type(e).__name__.upper()))
        return 1



if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
