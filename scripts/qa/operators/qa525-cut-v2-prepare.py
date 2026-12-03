#!/usr/bin/env python3
"""QA525 cut v2 - host-side PREPARE of the nine pinned data files (everything except the UAT credential).  NOT A GO.

One root run replaces many round trips: it re-derives every value from the live host (images by ID, API container, EF history,
G6 params) and from pinned bytes, then (mode write) stages the files in a NEW root 0700 directory for the pinned installer.

  --mode inventory   read-only: prints booleans, hashes and the NAMES/sizes/hashes of the G6 state-v2 files; writes nothing.
  --mode dry         read-only: every check of `write`, builds all bytes in memory, prints their hashes; writes nothing.
  --mode write       dry + creates STAGE (mkdir 0700, must not exist) with plan, plan.pins, plan.extra, grants.sh, postgate.sql,
                     migrator.env, grants.env, layout.json, uat-spec.json (O_EXCL, 0600).  The migrator password is read from the
                     root env source, written ONLY into the two env files and NEVER printed.

Output is `PREP_<MODE>_PASS ...` or `PREP_STOP <CODE>`; no secret, no file content other than hashes/names.  Closed argv, no shell.
"""
import hashlib
import json
import os
import re
import stat
import subprocess
import sys

DOCKER = "/usr/bin/docker"
SHA = re.compile(r"sha256:[0-9a-f]{64}\Z")
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
HEX40 = re.compile(r"[0-9a-f]{40}\Z")
ABS = re.compile(r"/[A-Za-z0-9._/-]{1,200}\Z")
NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,100}\Z")
MIGRATION = re.compile(r"20[0-9]{12}_[A-Za-z0-9_]+\Z")
REQUIRED = ("20261118150000_AddWorkshopRegistryState", "20261118170000_AddWorkshopRetiredGuard",
            "20261119010000_AddWorkshopStatusTransitions", "20261119010100_AddWorkshopStatusTransitionsAppendOnly")
HISTORY_SQL = 'SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId" COLLATE "C"'
EVIDENCE = ("admission", "approval", "review", "receipt", "restore")
FLAGS = ("--mode", "--stage-dir", "--project", "--pg-container", "--source-sha", "--app-archive-sha256", "--api-image-id",
         "--web-image-id", "--migrator-image-id", "--layout-src", "--layout-sha256", "--params-src", "--params-sha256",
         "--grants-src", "--grants-sha256", "--gate-src", "--gate-sha256", "--env-source", "--state-dir", "--archive-epoch", "--archive-sha256", "--evidence")
MAX = 1 << 20
UID = 0  # root; tests override
EXTRA_SCHEMA = "qa525-cut-extra-v1"
UAT_SCHEMA = "qa525-cut-uat-spec-v1"
UAT_CHECKS = (("api", "/health/live", 200, ["service", "status"], False), ("api", "/health/ready", 200, [], False),
              ("web", "/", 200, [], False), ("api", "/api/system/workshops", 200, [], True))


class Stop(Exception):
    pass


def canon(obj):
    return (json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=True) + "\n").encode("ascii")


def dg(b):
    return "sha256:" + hashlib.sha256(b).hexdigest()


def read_root(path, max_bytes=MAX, mode=0o600):
    try:
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
    except OSError:
        raise Stop("PREP_FILE_UNREADABLE") from None
    try:
        st = os.fstat(fd)
        if (not stat.S_ISREG(st.st_mode) or st.st_uid != UID or st.st_nlink != 1 or st.st_mode & 0o7777 != mode
                or st.st_size > max_bytes):
            raise Stop("PREP_FILE_UNSAFE")
        data = b""
        while len(data) < st.st_size:
            chunk = os.read(fd, st.st_size - len(data))
            if not chunk:
                break
            data += chunk
        if len(data) != st.st_size or os.read(fd, 1):
            raise Stop("PREP_FILE_UNSAFE")
        return data
    except OSError:
        raise Stop("PREP_FILE_UNREADABLE") from None
    finally:
        os.close(fd)


def read_pinned(path, want_sha):
    """Repo bytes copied by `soporte`: ownership is not trusted, the pinned sha256 is (read once through one fd)."""
    try:
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
    except OSError:
        raise Stop("PREP_FILE_UNREADABLE") from None
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_size > MAX or st.st_mode & 0o022:
            raise Stop("PREP_FILE_UNSAFE")
        data = os.read(fd, st.st_size + 1)
        if len(data) != st.st_size or hashlib.sha256(data).hexdigest() != want_sha:
            raise Stop("PREP_SOURCE_HASH_MISMATCH")
        return data
    except OSError:
        raise Stop("PREP_FILE_UNREADABLE") from None
    finally:
        os.close(fd)


def parse(argv):
    if len(argv) % 2 or not argv:
        raise Stop("PREP_ARGS_INVALID")
    out, ev = {}, {}
    for i in range(0, len(argv), 2):
        k, v = argv[i], argv[i + 1]
        if k not in FLAGS or "\n" in v or "\x00" in v:
            raise Stop("PREP_ARGS_INVALID")
        if k == "--evidence":
            name, _, path = v.partition("=")
            if name not in EVIDENCE or name in ev or not ABS.fullmatch(path) or ".." in path.split("/"):
                raise Stop("PREP_ARGS_INVALID")
            ev[name] = path
        elif k in out:
            raise Stop("PREP_ARGS_INVALID")
        else:
            out[k] = v
    need = {"--mode", "--project", "--pg-container", "--source-sha", "--app-archive-sha256", "--api-image-id", "--web-image-id",
            "--migrator-image-id", "--layout-src", "--layout-sha256", "--params-src", "--params-sha256", "--grants-src",
            "--grants-sha256", "--gate-src", "--gate-sha256", "--env-source", "--state-dir"}
    if not need <= set(out) or out["--mode"] not in ("inventory", "dry", "write"):
        raise Stop("PREP_ARGS_INVALID")
    if (not NAME.fullmatch(out["--project"]) or not NAME.fullmatch(out["--pg-container"])
            or not HEX40.fullmatch(out["--source-sha"]) or not HEX64.fullmatch(out["--layout-sha256"])
            or not HEX64.fullmatch(out["--params-sha256"]) or not HEX64.fullmatch(out["--grants-sha256"])
            or not HEX64.fullmatch(out["--gate-sha256"])
            or not all(SHA.fullmatch(out[k]) for k in ("--app-archive-sha256", "--api-image-id", "--web-image-id",
                                                       "--migrator-image-id"))
            or not all(ABS.fullmatch(out[k]) for k in ("--layout-src", "--params-src", "--grants-src", "--gate-src",
                                                       "--env-source", "--state-dir"))):
        raise Stop("PREP_ARGS_INVALID")
    if out["--mode"] == "write":
        if (set(ev) != set(EVIDENCE) or "--stage-dir" not in out or not ABS.fullmatch(out["--stage-dir"])
                or not out.get("--archive-epoch", "").isdigit() or not SHA.fullmatch(out.get("--archive-sha256", ""))):
            raise Stop("PREP_ARGS_INVALID")
    return out, ev


def run(argv, timeout=60):
    try:
        p = subprocess.run(argv, stdin=subprocess.DEVNULL, capture_output=True, timeout=timeout, check=False, env={})
    except (OSError, subprocess.SubprocessError):
        raise Stop("PREP_COMMAND_FAILED") from None
    if p.returncode != 0 or len(p.stdout) > MAX:
        raise Stop("PREP_COMMAND_FAILED")
    return p.stdout.decode("utf-8", "replace")


def image_id(want):
    got = run([DOCKER, "image", "inspect", "--format", "{{.Id}}", want]).strip()
    if got != want:
        raise Stop("PREP_IMAGE_ID_MISMATCH")


def api_container(project):
    ids = run([DOCKER, "ps", "--no-trunc", "--filter", "label=com.docker.compose.project=" + project,
               "--filter", "label=com.docker.compose.service=api", "--format", "{{.ID}}"]).split()
    if len(ids) != 1 or not HEX64.fullmatch(ids[0]):
        raise Stop("PREP_API_CONTAINER_NOT_UNIQUE")
    return ids[0]


def history(pg):
    rows = run([DOCKER, "exec", pg, "psql", "-U", "pmgm_migrator", "-d", "pmgm", "-X", "-A", "-t", "-c", HISTORY_SQL]).split()
    if (len(rows) != 100 or len(set(rows)) != 100 or rows != sorted(rows) or not all(MIGRATION.fullmatch(r) for r in rows)
            or any(r in rows for r in REQUIRED)):
        raise Stop("PREP_HISTORY_INVALID")
    return rows


def password(env_source):
    data = read_root(env_source, 1 << 16)
    found = [ln.split("=", 1)[1] for ln in data.decode("utf-8", "replace").splitlines()
             if ln.startswith("PMGM_QA_MIGRATOR_DB_PASSWORD=")]
    if len(found) != 1:
        raise Stop("PREP_PASSWORD_SOURCE_INVALID")
    pw = found[0]
    if not 8 <= len(pw) <= 200 or not re.fullmatch(r"[A-Za-z0-9_.@%+-]+", pw):  # no quoting needed in a connection string
        raise Stop("PREP_PASSWORD_FORM_UNSUPPORTED")
    return pw


def inventory_state(state_dir):
    rows = []
    try:
        names = sorted(os.listdir(state_dir))
    except OSError:
        raise Stop("PREP_STATE_DIR_UNREADABLE") from None
    for n in names[:64]:
        p = os.path.join(state_dir, n)
        try:
            st = os.lstat(p)
            if stat.S_ISREG(st.st_mode) and st.st_size <= MAX:
                rows.append("%s %d %o %s" % (n, st.st_size, st.st_mode & 0o7777, hashlib.sha256(read_root(p)).hexdigest()
                                             if st.st_uid == UID and st.st_mode & 0o7777 == 0o600 and st.st_nlink == 1
                                             else "NOT_ROOT_0600"))
            else:
                rows.append("%s - - NOT_REGULAR_OR_LARGE" % n)
        except (OSError, Stop):
            rows.append("%s - - UNREADABLE" % n)
    return rows


def build(a, ev):
    layout = read_root(a["--layout-src"], 16384)
    params = read_root(a["--params-src"], 4096)
    grants = read_pinned(a["--grants-src"], a["--grants-sha256"])
    gate = read_pinned(a["--gate-src"], a["--gate-sha256"])
    if hashlib.sha256(layout).hexdigest() != a["--layout-sha256"] or hashlib.sha256(params).hexdigest() != a["--params-sha256"]:
        raise Stop("PREP_SOURCE_HASH_MISMATCH")
    for want in ("--api-image-id", "--web-image-id", "--migrator-image-id"):
        image_id(a[want])
    cid = api_container(a["--project"])
    hist = history(a["--pg-container"])
    plan = {"schema": "qa525-schema-cut-plan-v1", "host": "glmdch", "environment": "QA_SYNTHETIC",
            "app_source_sha": a["--source-sha"], "app_archive_sha256": a["--app-archive-sha256"],
            "migrator_image_digest": a["--migrator-image-id"], "api_image_id": a["--api-image-id"],
            "web_image_id": a["--web-image-id"], "api_container_id": cid, "history_ids": hist,
            "pending_ids": list(REQUIRED), "grant_script_sha256": dg(grants), "postgate_sha256": dg(gate)}
    plan_raw = canon(plan)
    pins = {"app_source_sha": plan["app_source_sha"], "app_archive_sha256": plan["app_archive_sha256"],
            "migrator_image_digest": plan["migrator_image_digest"], "api_image_id": plan["api_image_id"],
            "web_image_id": plan["web_image_id"], "grant_script_sha256": plan["grant_script_sha256"],
            "postgate_sha256": plan["postgate_sha256"], "baseline_history_sha256": dg("\n".join(hist).encode("ascii")),
            "plan_sha256": dg(plan_raw)}
    uat = canon({"schema": UAT_SCHEMA, "checks": [{"target": t, "path": p, "status": s, "json_keys": k, "auth": au}
                                                  for t, p, s, k, au in UAT_CHECKS]})
    files = {"plan": plan_raw, "plan.pins": canon(pins), "grants.sh": grants, "postgate.sql": gate, "layout.json": layout,
             "uat-spec.json": uat}
    if a["--mode"] == "write":
        rec = json.loads(params.decode("ascii"))
        evidence_pins = {}
        for n in EVIDENCE:
            evidence_pins[n] = dg(read_root(ev[n]))
        for n in ("review", "receipt", "restore"):
            if evidence_pins[n] != rec["pins"][n]:
                raise Stop("PREP_EVIDENCE_PIN_DISAGREES_WITH_PARAMS")
        extra = {"schema": EXTRA_SCHEMA, "layout_sha256": hashlib.sha256(layout).hexdigest(),
                 "uat_spec_sha256": hashlib.sha256(uat).hexdigest(), "evidence_pins": evidence_pins,
                 "evidence_paths": ev,
                 "g6_expected": {"archive_sha256": a["--archive-sha256"],
                                 "offhost_sha256": rec["offhost_sha256"], "restic_repo_id": rec["restic_repo_id"],
                                 "key_epoch": rec["key_epoch"]},
                 "archive_epoch": int(a["--archive-epoch"])}
        files["plan.extra"] = canon(extra)
        pw = password(a["--env-source"])
        hist_json = json.dumps(hist, separators=(",", ":"))
        files["migrator.env"] = ("QA525_DDL_CONNECTION=Host=postgres;Port=5432;Database=pmgm;Username=pmgm_migrator;Password=%s\n"
                                 "QA525_EXPECTED_EF_HISTORY=%s\n" % (pw, hist_json)).encode("ascii")
        files["grants.env"] = ("PGPASSWORD=%s\n" % pw).encode("ascii")
    return files, plan, pins


def write_stage(stage, files):
    try:
        os.mkdir(stage, 0o700)
    except OSError:
        raise Stop("PREP_STAGE_EXISTS_OR_UNWRITABLE") from None
    for name, raw in files.items():
        try:
            fd = os.open(os.path.join(stage, name), os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        except OSError:
            raise Stop("PREP_STAGE_WRITE_FAILED") from None
        try:
            view = memoryview(raw)
            while view:
                view = view[os.write(fd, view):]
            os.fsync(fd)
        finally:
            os.close(fd)


def main(argv=None):
    a = sys.argv[1:] if argv is None else argv
    try:
        if os.geteuid() != UID:
            raise Stop("PREP_NOT_ROOT")
        args, ev = parse(a)
        mode = args["--mode"]
        if mode == "inventory":
            for n in ("--api-image-id", "--web-image-id", "--migrator-image-id"):
                image_id(args[n])
            cid = api_container(args["--project"])
            hist = history(args["--pg-container"])
            sys.stdout.write("PREP_INVENTORY_PASS images_by_id=true api_container=%s history_count=%d history_sha=%s\n"
                             % (cid[:12], len(hist), dg("\n".join(hist).encode("ascii"))))
            for row in inventory_state(args["--state-dir"]):
                sys.stdout.write("STATE_FILE %s\n" % row)
            return 0
        files, plan, pins = build(args, ev)
        if mode == "write":
            write_stage(args["--stage-dir"], files)
        sys.stdout.write("PREP_%s_PASS plan_sha=%s baseline_history_sha=%s api_container=%s\n"
                         % (mode.upper(), pins["plan_sha256"], pins["baseline_history_sha256"], plan["api_container_id"][:12]))
        for name in sorted(files):
            sys.stdout.write("FILE %s %d sha256:%s\n" % (name, len(files[name]), hashlib.sha256(files[name]).hexdigest()))
        return 0
    except Stop as exc:
        sys.stdout.write("PREP_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001 - never a traceback, path or secret
        sys.stdout.write("PREP_STOP PREP_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
