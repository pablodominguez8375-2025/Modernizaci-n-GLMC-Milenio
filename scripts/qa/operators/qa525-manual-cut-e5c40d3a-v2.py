#!/usr/bin/env python3
"""QA525 manual schema-cut DRIVER v2 for e5c40d3a (EF 100->104 + API/WEB).  DRAFT: NOT AUTHORISED, NOT A GO.

v2 = NEW versioned driver (the installed G6 driver 0ff26bf6... is never modified).  Commit A adds: spec/params derivation
from the signed plan (reviewed check_plan) and the read-only `--a0` command.  Cut mode stays a fail-closed skeleton.

Thin wiring over the already reviewed libraries (loaded by exact sha256 pin, never imported by name from a search
path): schema-cut-executor, schema-cut-ports, schema-adapter, schema-cut-plan, schema-cut-journal-store/contract and
go-nonce-journal.  It adds ONLY: a pinned library loader, a closed-argv runner (exact tuples, fixed env, no shell),
the five-lock plane, the single-use marker (go-nonce-journal.consume, O_EXCL+fsync, BEFORE any mutation) and the
modes.  It never invokes root-schema-effects (INACTIVE) nor any launcher/GO machinery.  Fixed diagnostic codes only:
no output, argv, path or exception text of a collaborator is ever echoed.

Modes: no argument = A0 (read-only; no marker, no lock held, no write); `EXECUTE_MANUAL_CUT_E5C40D3A` = single run.
Steps whose reviewed implementation is not wired yet (G6 evidence, API/WEB flight, UAT) FAIL CLOSED with a fixed STOP,
so this skeleton cannot mutate anything beyond what is explicitly wired and tested.
"""
import fcntl
import hashlib
import importlib.util
import os
import stat
import subprocess
import sys

SOURCE_SHA = "e5c40d3af861045ea6ae19356d7cd6054924a4d9"
EXECUTE_TOKEN = "EXECUTE_MANUAL_CUT_E5C40D3A"
DOCKER = "/usr/bin/docker"
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
MAX_OUT = 1 << 20
# sha256 of each reviewed library; ALL seven verified against the signed release e5c40d3a inner zip (attested, checked
# off-host).  go-nonce-journal is byte-identical in da274d65 (host dir, S2c) and e5c40d3a.
LIB_PINS = {
    "qa525-vnext-schema-cut-executor.py": "3d4fec097c192fd9d793a3722ebd92e32276507fd5329d245784397137c77b79",
    "qa525-vnext-schema-cut-ports.py": "5efb0245edd4abbdc73c9462ec6a0205862b2fde25bd5badc19210a9b881df52",
    "qa525-vnext-schema-adapter.py": "059c4e520baabbe9bd908023458289832b27a0d053d056aeebdfea50265115a5",
    "qa525-vnext-schema-cut-journal-store.py": "24c24a10a2cecf0af48ff1f1ce46f7e2d2e4460fc91ceb4343f9614735a885cb",
    "qa525-vnext-schema-cut-journal-contract.py": "646dc440114d5af3235a08a86e13737a8a84924f8a2664572d4d1075e60eb177",
    "qa525-vnext-schema-cut-plan.py": "518ed4016c53b0d6d14069d960d46b6ab625e583bafac3061e8757feccacd471",
    "qa525-vnext-go-nonce-journal.py": "65179306bddba301949fce0347bead2080ed8d715dd7b941382ed7e79d1a3562",
}
# Existing G6 v2 evidence checker (blob identical to dev@e5c40d3a; to be re-cotejado against the attested inner zip).
G6_LIB = "qa525-vnext-g6-v2-evidence.py"
G6_PIN = "add8e206d12a5814612db0e77e9438d4a885520c724e1714734b8e5ef4697f32"
LOCKS = (
    "/opt/centenario/qa-api-refresh/operation.lock",
    "/opt/centenario/qa-auto-lite/web-update.lock",
    "/run/lock/pmgm-master-qa-604.lock",
    "/run/lock/pmgm-qa754-web-hotfix.lock",
    "/run/lock/pmgm-qa754-api-activation.lock",
)


class Stop(Exception):
    """Fixed code only."""


def _read_exact(fd, size):
    """Read exactly `size` bytes; callers probe one extra byte for truncation/overflow."""
    chunks = []
    remaining = size
    while remaining:
        chunk = os.read(fd, remaining)
        if not chunk:
            raise Stop("CUT_LIB_READ_INCOMPLETE")
        chunks.append(chunk)
        remaining -= len(chunk)
    return b"".join(chunks)


def load_libs(lib_dir, pins=None):
    """Load every reviewed library by exact pin from `lib_dir` (absolute, root-owned). Unpinned (None) => STOP."""
    pins = LIB_PINS if pins is None else pins
    if not isinstance(lib_dir, str) or not os.path.isabs(lib_dir):
        raise Stop("CUT_LIB_DIR_INVALID")
    mods = {}
    for name, want in sorted(pins.items()):
        if want is None:
            raise Stop("CUT_LIB_PIN_MISSING")
        path = os.path.join(lib_dir, name)
        try:
            fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
        except OSError:
            raise Stop("CUT_LIB_UNREADABLE") from None
        try:
            st = os.fstat(fd)
            if not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_mode & 0o022 or st.st_size > (1 << 21):
                raise Stop("CUT_LIB_UNSAFE")
            data = _read_exact(fd, st.st_size)
            if os.read(fd, 1):
                raise Stop("CUT_LIB_TOO_LARGE")
        finally:
            os.close(fd)
        if len(data) != st.st_size or hashlib.sha256(data).hexdigest() != want:
            raise Stop("CUT_LIB_PIN_MISMATCH")
        spec = importlib.util.spec_from_loader("qa525_" + name[:-3].replace("-", "_"), loader=None)
        mod = importlib.util.module_from_spec(spec)
        exec(compile(data, name, "exec"), mod.__dict__)  # noqa: S102 - exact pinned bytes only, never a search path
        mods[name] = mod
    return mods


def make_runner(allowed):
    """Closed-argv runner: only EXACT tuples in `allowed` (frozenset of tuples starting with /usr/bin/docker)."""
    allowed = frozenset(tuple(a) for a in allowed)
    if not allowed or any(a[0] != DOCKER or any(type(x) is not str for x in a) for a in allowed):
        raise Stop("CUT_ALLOWLIST_INVALID")

    def runner(argv, timeout, stdin=None):
        argv = tuple(argv)
        if argv not in allowed:
            raise Stop("CUT_ARGV_NOT_ALLOWED")
        if stdin is not None and type(stdin) is not bytes:
            raise Stop("CUT_STDIN_INVALID")
        proc = subprocess.run(argv, input=stdin, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=ENV,
                              shell=False, timeout=timeout, check=False)
        return proc.returncode, proc.stdout[:MAX_OUT + 1]
    return runner


class Plane:
    """Five legacy locks held LOCK_EX|LOCK_NB for the whole run; `assert_held` re-validates fd vs path identity."""

    def __init__(self, paths=LOCKS):
        self.paths = tuple(paths)
        self.fds = []

    def __enter__(self):
        try:
            for path in self.paths:
                fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC | os.O_NONBLOCK)
                self.fds.append((fd, path))
                st = os.fstat(fd)
                if not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_mode & 0o077:
                    raise Stop("CUT_LOCK_UNSAFE")
                fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except Stop:
            self.close()
            raise
        except OSError:
            self.close()
            raise Stop("CUT_LOCK_BUSY_OR_MISSING") from None
        return self

    def assert_held(self):
        if len(self.fds) != len(self.paths):
            raise Stop("CUT_PLANE_LOST")
        for fd, path in self.fds:
            try:
                a, b = os.fstat(fd), os.stat(path, follow_symlinks=False)
            except OSError:
                raise Stop("CUT_PLANE_LOST") from None
            if (a.st_dev, a.st_ino) != (b.st_dev, b.st_ino) or a.st_nlink != 1:
                raise Stop("CUT_PLANE_LOST")

    def close(self):
        for fd, _ in self.fds:
            try:
                os.close(fd)
            except OSError:
                pass
        self.fds = []

    def __exit__(self, *exc):
        self.close()
        return False


def build_allowlist(mods, spec, params):
    """EXACT argv tuples the reviewed libraries may issue for this cut (derived from their own builders)."""
    ad = mods["qa525-vnext-schema-adapter.py"]
    pt = mods["qa525-vnext-schema-cut-ports.py"]
    allowed = set(ad.plan_commands(params).values())
    pg = spec["pg_container"]
    allowed.add(pt._psql(pg, pt.HISTORY_SQL))
    allowed.add((DOCKER, "image", "inspect", "--format", "{{.Id}}", spec["migrator_image_id"]))
    for image in spec["images"].values():
        allowed.add((DOCKER, "image", "inspect", "--format", pt.REVISION_FORMAT, image))
    roles = ",".join("'" + r + "'" for r in spec["write_roles"])
    sessions = ("SELECT count(*) FROM pg_stat_activity WHERE datname = 'pmgm' AND usename IN (" + roles
                + ") AND pid <> pg_backend_pid()")
    allowed.add(pt._psql(pg, sessions))
    allowed.add((DOCKER, "stop", "--time", "30", spec["api_container_id"]))
    allowed.add((DOCKER, "inspect", "--format", "{{.State.Running}}", spec["api_container_id"]))
    return frozenset(allowed)


def build_steps(mods, runner, spec, params, collab):
    """Wire the reviewed ports.  `collab` supplies what only the host knows: clock, abort, verify_backup inputs,
    flight and uat checks.  Any missing collaborator => the step FAILS CLOSED (never silently skipped)."""
    pt = mods["qa525-vnext-schema-cut-ports.py"]
    ad = mods["qa525-vnext-schema-adapter.py"]
    need = ("clock", "abort", "read_evidence", "verifier", "evidence_pins", "archive_epoch", "flight",
            "target_web_sha", "checks", "expected_104_sha256")
    if type(collab) is not dict or any(k not in collab for k in need):
        raise Stop("CUT_COLLABORATORS_INCOMPLETE")
    return {
        "preflight": pt.make_preflight(runner, collab["clock"], collab["abort"], spec),
        "verify_backup": pt.make_verify_backup(collab["read_evidence"], collab["verifier"], collab["clock"],
                                               collab["evidence_pins"], collab["archive_epoch"]),
        "quiesce_writes": pt.make_quiesce_writes(runner, spec),
        "schema": pt.make_schema(ad, params, runner),
        "revalidate": pt.make_revalidate(runner, collab["clock"], collab["abort"], spec,
                                         collab["expected_104_sha256"]),
        "apply_api_web": pt.make_apply_api_web(collab["flight"], collab["target_web_sha"]),
        "uat": pt.make_uat(collab["checks"]),
    }


def _require_plane(plane):
    """Require the complete lock plane before spending the nonce or journaling."""
    try:
        plane.assert_held()
    except Exception:
        raise Stop("CUT_PLANE_NOT_HELD") from None


def run_cut(mods, plane, root, uid, now, nonce, authorization, spec, params, collab):
    """Single attempt.  Order: allowlist+steps built (no effect) -> marker consumed (O_EXCL+fsync) -> sequencer.
    The marker is spent BEFORE the first journal write or effect; any later failure never re-opens it."""
    nj = mods["qa525-vnext-go-nonce-journal.py"]
    store = mods["qa525-vnext-schema-cut-journal-store.py"]
    contract = mods["qa525-vnext-schema-cut-journal-contract.py"]
    ex = mods["qa525-vnext-schema-cut-executor.py"]
    runner = make_runner(build_allowlist(mods, spec, params))
    steps = build_steps(mods, runner, spec, params, collab)
    plan_sha = authorization["plan_sha256"]
    bound5 = {"app": "sha256:" + hashlib.sha256(SOURCE_SHA.encode()).hexdigest(), "ops": authorization["driver_sha256"],
              "policy": authorization["policy_sha256"], "plan": plan_sha, "admission": authorization["admission_sha256"]}
    _require_plane(plane)
    nj.consume(root, nonce, bound5, uid=uid, now=now, expires_at=now + 3600)  # spent only after locks are held
    jbinding = {"nonce": nonce, "go_sha256": authorization["admission_sha256"], "plan_sha256": plan_sha}

    diag = []

    def journal(phase):
        try:
            return store.append(root, jbinding, phase, uid=uid, plane=plane, contract=contract, nonce_journal=nj)
        except Exception as error:  # noqa: BLE001 - recorded as a CLOSED code, then re-raised unchanged
            if not diag:
                diag.append("%s@%s" % (journal_diag(error), phase))
            raise
    try:
        return ex.run(journal, plane, steps)
    except Exception as stop:  # noqa: BLE001 - the pinned executor masks the cause; attach ours, re-raise unchanged
        if diag:
            try:
                stop.journal_diag = diag[0]
            except AttributeError:
                pass
        raise


# ---- G6 mode (route C): reviewed G6 modules loaded by EXACT pinned bytes; never the host tree, never the bootstrap -----
G6_RUN = "qa525-vnext-g6-v2-run.py"
G6_PINS = {
    G6_RUN: "3093f577930a87cfdc55d039d31260aa8b3927896540107a004ec4d15550e913",
    "qa525-vnext-g6-v2-producer.py": "08d793a957886c4abdcd9b6f791fde243906224b114906f8beb7c598a66f38e7",
    "qa525-vnext-g6-v2-captor.py": "e24cd5815370e349b2311b0ee64642b13f4d0728e7bda07485e15ccb8b1c9372",
    "qa525-vnext-g6-v2-verifier.py": "cba3cf308d62c6322d400be9df91c82048a1fee92cc119db4593473faa2515c7",
}
G6_COMMANDS = ("preflight", "init", "backup", "restore", "review")
G6_OPERATION_SCHEMA = "qa525-g6-operation-v1"


def g6_operation(run, command, options):
    """Canonical operation bytes + sha256 (same format as the reviewed builder `qa525-g6-operation-build.py`).
    `options` = ordered list of (name, value); validated with the G6 runner's own closed grammar (`run.parse`)."""
    import json
    if command not in G6_COMMANDS or type(options) is not list or any(type(p) is not tuple or len(p) != 2 for p in options):
        raise Stop("CUT_G6_OPERATION_INVALID")
    argv = []
    for name, value in options:
        if type(name) is not str or type(value) is not str:
            raise Stop("CUT_G6_OPERATION_INVALID")
        argv += ["--" + name, value]
    try:
        parsed, _ = run.parse([command, *argv])
    except Exception:  # noqa: BLE001
        raise Stop("CUT_G6_OPERATION_INVALID") from None
    if parsed != command:
        raise Stop("CUT_G6_OPERATION_INVALID")
    raw = json.dumps({"schema": G6_OPERATION_SCHEMA, "g6_command": command, "argv": argv}, sort_keys=True,
                     separators=(",", ":"), ensure_ascii=True).encode("ascii")
    return raw, hashlib.sha256(raw).hexdigest()


def build_g6_env(mods, uid, hostname, euid):
    """Equivalent of the G6 runner's `env_from_verified`, fed by modules loaded from PINNED bytes (this driver's loader)
    instead of the PRE-4 bootstrap.  Host/root checks are the runner's own.  `hostname`/`euid` are injected (tests)."""
    run = mods[G6_RUN]
    if hostname != run.EXPECTED_HOST:
        raise Stop("G6RUN_HOST_REFUSED")
    if euid != 0:
        raise Stop("G6RUN_ROOT_REQUIRED")
    captor, producer = mods["qa525-vnext-g6-v2-captor.py"], mods["qa525-vnext-g6-v2-producer.py"]
    hashes = {label: G6_PINS[name] for label, name in
              (("producer", "qa525-vnext-g6-v2-producer.py"), ("captor", "qa525-vnext-g6-v2-captor.py"),
               ("verifier", "qa525-vnext-g6-v2-verifier.py"), ("entrypoint", G6_RUN))}
    import datetime as _dt
    return run.Env(
        producer=producer, captor=captor, verifier=mods["qa525-vnext-g6-v2-verifier.py"], uid=uid,
        now=lambda: _dt.datetime.now(_dt.timezone.utc), docker_runner=captor.FixedRunner(),
        systemctl_runner=captor.FixedRunner(run.SYSTEMCTL, 15),
        make_restic=lambda sha: producer.ResticCli(run.RESTIC, binary_sha256=sha),
        read_key=run._read_key_from_terminal, emit=print, module_hashes=hashes)


def run_g6(mods, plane, root, uid, now, nonce, authorization, command, options, env, dispatch=None, expires_at=None):
    """ONE G6 command.  Order: operation hash must equal the authorization's pin -> locks held -> nonce marker
    consumed (O_EXCL+fsync) -> dispatch.  Any divergence = Stop before any effect."""
    run = mods[G6_RUN]
    nj = mods["qa525-vnext-go-nonce-journal.py"]
    _, op_sha = g6_operation(run, command, options)
    if authorization.get("g6_operation_sha256") != op_sha or authorization.get("g6_command") != command:
        raise Stop("CUT_G6_OPERATION_MISMATCH")
    bound5 = {"app": "sha256:" + hashlib.sha256(SOURCE_SHA.encode()).hexdigest(), "ops": authorization["driver_sha256"],
              "policy": authorization["policy_sha256"], "plan": "sha256:" + op_sha,
              "admission": authorization["admission_sha256"]}
    _require_plane(plane)
    if expires_at is None:
        expires_at = now + G6_GO_TTL_MAX
    if type(expires_at) is not int or isinstance(expires_at, bool) or not now < expires_at <= now + G6_GO_TTL_MAX:
        raise Stop("CUT_G6_GO_TTL_EXCEEDED")
    try:
        nj.consume(root, nonce, bound5, uid=uid, now=now, expires_at=expires_at)  # spent only after locks are held
    except nj.Stop as exc:  # fixed, secret-free codes; a replay is refused before any dispatch/mutation
        raise Stop("CUT_G6_NONCE_REPLAY" if str(exc) == "NONCE_REPLAY" else "CUT_G6_NONCE_REFUSED") from None
    opts = dict(options)
    return (dispatch or run.dispatch)(command, opts, env)


def make_g6_verifier(g6, facts):
    """verifier(data)->bool for `ports.make_verify_backup`: reuses the EXISTING G6 only if the reviewed evidence checker
    accepts it for THIS cut (pins, receipt, review, restore, 48 h window covering the admission).  Authenticity of the
    archive/off-host hashes, repo id and key epoch is supplied by the caller from physical, independent reads (`facts`);
    this function never reads the host.  Any exception => False (closed STOP in the reviewed library)."""
    need = {"pins", "observed_archive_sha256", "downloaded_offhost_sha256", "expected_restic_repo_id",
            "expected_key_epoch", "admission_expires_at", "clock"}
    if type(facts) is not dict or set(facts) != need or not callable(facts["clock"]):
        raise Stop("CUT_G6_FACTS_INVALID")
    pins = facts["pins"]
    if type(pins) is not dict or set(pins) != {"review", "receipt", "restore"}:
        raise Stop("CUT_G6_FACTS_INVALID")

    def verifier(data):
        try:
            res = g6.inspect(
                review_bytes=data["review"], receipt_bytes=data["receipt"], restore_bytes=data["restore"],
                pins={"review_sha256": pins["review"], "receipt_sha256": pins["receipt"],
                      "restore_sha256": pins["restore"]},
                observed_archive_sha256=facts["observed_archive_sha256"],
                downloaded_offhost_sha256=facts["downloaded_offhost_sha256"],
                expected_restic_repo_id=facts["expected_restic_repo_id"],
                expected_key_epoch=facts["expected_key_epoch"], now=facts["clock"](),
                admission_expires_at=facts["admission_expires_at"])
            return res.get("status") == g6.STATUS and res.get("may_apply") is False
        except Exception:  # noqa: BLE001
            return False
    return verifier


def _read_meta(path, uid, modes, max_bytes):
    """Read one regular file safely and return (bytes, meta-ok).  Never follows symlinks; owner/mode checked on the FD."""
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC | os.O_NONBLOCK)
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_uid != uid or stat.S_IMODE(st.st_mode) not in modes:
            raise Stop("A0_G6_META_INVALID")
        if st.st_size > max_bytes:
            raise Stop("A0_G6_TOO_LARGE")
        return _read_exact(fd, st.st_size)
    finally:
        os.close(fd)


def _hash_file(path, uid, modes):
    """Streaming sha256 of a (large) regular file; same FD safety checks."""
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC | os.O_NONBLOCK)
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_uid != uid or stat.S_IMODE(st.st_mode) not in modes:
            raise Stop("A0_G6_META_INVALID")
        h, left = hashlib.sha256(), st.st_size
        while left:
            chunk = os.read(fd, min(1 << 20, left))
            if not chunk:
                raise Stop("A0_G6_ARCHIVE_TRUNCATED")
            h.update(chunk)
            left -= len(chunk)
        if os.read(fd, 1):
            raise Stop("A0_G6_ARCHIVE_GREW")
        return "sha256:" + h.hexdigest()
    finally:
        os.close(fd)


def a0_g6_check(g6, paths, pins, expected, offhost_sha256, admission_expires_at, clock, uid=0,
                modes=(0o600, 0o640, 0o644)):
    """Closed physical G6 check (A0 only).  Reads review/receipt/restore + the encrypted archive from `paths`
    (dict review/receipt/restore/archive -> absolute path, fixed by the reviewed A0 params, never invented), requiring
    root-owned regular files with safe modes, hashing the ARCHIVE itself (not trusting any report), and feeding the
    reviewed evidence checker.  `offhost_sha256` is the independent off-host hash (Drive download) supplied by the
    caller from a different source; `expected` = {restic_repo_id, key_epoch}.  Returns 'PASS' or 'STOP:<code>'."""
    try:
        if type(paths) is not dict or set(paths) != {"review", "receipt", "restore", "archive"}:
            return "STOP:A0_G6_PATHS_INVALID"
        data = {k: _read_meta(paths[k], uid, modes, g6.MAX_BYTES) for k in ("review", "receipt", "restore")}
        archive = _hash_file(paths["archive"], uid, modes)
        facts = {"pins": pins, "observed_archive_sha256": archive, "downloaded_offhost_sha256": offhost_sha256,
                 "expected_restic_repo_id": expected["restic_repo_id"], "expected_key_epoch": expected["key_epoch"],
                 "admission_expires_at": admission_expires_at, "clock": clock}
        if make_g6_verifier(g6, facts)(data) is not True:
            return "STOP:A0_G6_EVIDENCE_REJECTED"
        return "PASS"
    except Stop as exc:
        return "STOP:" + str(exc)
    except OSError:
        return "STOP:A0_G6_UNREADABLE"
    except Exception:  # noqa: BLE001
        return "STOP:A0_G6_UNEXPECTED"


A0_G6_PARAMS_FIELDS = frozenset({"schema", "paths", "pins", "restic_repo_id", "key_epoch", "offhost_sha256",
                                 "command", "operation_sha256", "nonce_sha256", "go_sha256"})
_SHA256_DIGEST = __import__("re").compile(r"sha256:[0-9a-f]{64}\Z")


def _a0_g6_params_canonical(rec):
    """Validate the closed shape and return canonical bytes (shared by the writer and the loader)."""
    import json
    if (type(rec) is not dict or set(rec) != A0_G6_PARAMS_FIELDS or rec["schema"] != "qa525-a0-g6-params-v1"
            or rec["command"] != "review"
            or type(rec["paths"]) is not dict or set(rec["paths"]) != {"review", "receipt", "restore", "archive"}
            or any(type(v) is not str or not v.startswith("/") for v in rec["paths"].values())
            or type(rec["pins"]) is not dict or set(rec["pins"]) != {"review", "receipt", "restore"}
            or not all(type(v) is str and _SHA256_DIGEST.fullmatch(v) for v in rec["pins"].values())
            or not all(type(rec[k]) is str and _SHA256_DIGEST.fullmatch(rec[k])
                       for k in ("offhost_sha256", "operation_sha256", "nonce_sha256", "go_sha256"))
            or type(rec["restic_repo_id"]) is not str or not __import__("re").fullmatch(r"[0-9a-f]{64}", rec["restic_repo_id"])
            or type(rec["key_epoch"]) is not str or not __import__("re").fullmatch(r"[0-9a-f]{32}", rec["key_epoch"])):
        raise Stop("A0_G6_PARAMS_INVALID")
    return (json.dumps(rec, sort_keys=True, separators=(",", ":"), ensure_ascii=True, allow_nan=False) + "\n").encode("ascii")


def write_a0_g6_params(path, rec):
    """Exclusive create (O_EXCL|O_NOFOLLOW), mode 0600, full write loop, fsync file and directory, never overwrite.
    On failure the partial file is removed only if the path still names the inode this call created."""
    raw = _a0_g6_params_canonical(rec)
    try:
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
    except FileExistsError:
        raise Stop("A0_G6_PARAMS_EXISTS") from None
    except OSError:
        raise Stop("A0_G6_PARAMS_WRITE_FAILED") from None
    ok, st = False, None
    try:
        st = os.fstat(fd)
        view = memoryview(raw)
        while view:
            n = os.write(fd, view)
            if type(n) is not int or n <= 0:
                raise Stop("A0_G6_PARAMS_WRITE_FAILED")
            view = view[n:]
        os.fsync(fd)
        dfd = os.open(os.path.dirname(path), os.O_RDONLY | os.O_DIRECTORY | os.O_CLOEXEC)
        try:
            os.fsync(dfd)
        finally:
            os.close(dfd)
        ok = True
    except OSError:
        raise Stop("A0_G6_PARAMS_WRITE_FAILED") from None
    finally:
        os.close(fd)
        if not ok and st is not None:
            try:
                cur = os.lstat(path)
                if (cur.st_dev, cur.st_ino) == (st.st_dev, st.st_ino):
                    os.unlink(path)
            except OSError:
                pass
    return hashlib.sha256(raw).hexdigest()


def build_a0_g6_params(mods, root, archive_name, repo_id, key_epoch, authorization, nonce, uid):
    """Post-`review` stage: derive the 4 artefact paths from the producer's OWN layout/constants (no invented names),
    pin each document by the sha256 of its bytes, take the archive/off-host hash from the review record, and bind the
    record to the same operation/command/nonce/GO.  Reads only; the caller writes it with `write_a0_g6_params`."""
    import json
    producer = mods["qa525-vnext-g6-v2-producer.py"]
    run = mods[G6_RUN]
    match = producer.ARCHIVE_RE.fullmatch(archive_name if type(archive_name) is str else "")
    if match is None:
        raise Stop("A0_G6_PARAMS_INVALID")
    stamp = match.group(1)
    layout = producer._layout(root, uid)
    paths = {"review": os.path.join(layout[producer.STATE], "review-" + stamp + ".json"),
             "receipt": os.path.join(layout[producer.STATE], "receipt-" + stamp + ".json"),
             "restore": os.path.join(layout[producer.STATE], producer.RESTORE_FMT.format(stamp=stamp)),
             "archive": os.path.join(layout[producer.EXPORTS], archive_name)}
    pins, docs = {}, {}
    for k in ("review", "receipt", "restore"):
        raw = _read_meta(paths[k], uid, (0o600, 0o640, 0o644), 65536)
        pins[k] = "sha256:" + hashlib.sha256(raw).hexdigest()
        docs[k] = json.loads(raw.decode("ascii"))
    review = docs["review"]
    if (review.get("g6_offhost_sha256_verified") is not True or review.get("g6_archive_name") != archive_name
            or review.get("restic_repo_id") != repo_id or review.get("key_epoch") != key_epoch):
        raise Stop("A0_G6_PARAMS_REVIEW_MISMATCH")
    _, op_sha = g6_operation(run, "review", [("archive-name", archive_name), ("drive-file-id", review["g6_drive_file_id"]),
                                             ("repo-id", repo_id), ("key-epoch", key_epoch)])
    if authorization.get("g6_operation_sha256") != op_sha or authorization.get("g6_command") != "review":
        raise Stop("A0_G6_PARAMS_OPERATION_MISMATCH")
    return {"schema": "qa525-a0-g6-params-v1", "paths": paths, "pins": pins, "restic_repo_id": repo_id,
            "key_epoch": key_epoch, "offhost_sha256": "sha256:" + review["g6_archive_sha256"], "command": "review",
            "operation_sha256": "sha256:" + op_sha,
            "nonce_sha256": "sha256:" + hashlib.sha256(nonce.encode("ascii")).hexdigest(),
            "go_sha256": authorization["admission_sha256"]}


def load_a0_g6_params(path, uid=0):
    """Reviewed, root-owned, canonical JSON written AFTER a G6 run; absent/invalid => closed STOP (never invented)."""
    import json
    try:
        raw = _read_meta(path, uid, (0o600, 0o640, 0o644), 65536)
    except FileNotFoundError:
        raise Stop("A0_G6_PARAMS_ABSENT") from None
    except OSError:
        raise Stop("A0_G6_PARAMS_UNREADABLE") from None
    try:
        rec = json.loads(raw.decode("utf-8"))
    except (ValueError, UnicodeError):
        raise Stop("A0_G6_PARAMS_INVALID") from None
    if _a0_g6_params_canonical(rec) != raw:
        raise Stop("A0_G6_PARAMS_INVALID")
    return rec


# ---- A0: read-only pre-check.  Closed output; no env, no secrets, no free text from the host is echoed. ----------
A0_PROJECT = "centenario-qa-lab2"
A0_TIMER = "pmgm-qa-lite.timer"
A0_ABORT = "/root/.qa525-schema-cut-abort"
A0_ENV_DIR = "/run/qa525-schema-env"
A0_UAT = "/root/.qa525-uat-credential"
A0_ARGV = {
    "containers": (DOCKER, "ps", "-a", "--filter", "label=com.docker.compose.project=" + A0_PROJECT,
                   "--format", "{{.ID}} {{.Names}} {{.State}}"),
    "timer": ("/usr/bin/systemctl", "is-active", A0_TIMER),
    "update_procs": ("/usr/bin/pgrep", "-c", "-f", "pmgm-qa-update|qa-lite-install|run-with-backup"),
}
_HEX64 = __import__("re").compile(r"[0-9a-f]{64}\Z")
_NAME = __import__("re").compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,62}\Z")


def _file_mode_ok(path, mode, uid=0):
    """Existence + root-owned + exact mode, regular, single link.  Never reads content."""
    try:
        st = os.lstat(path)
    except OSError:
        return False
    return (stat.S_ISREG(st.st_mode) and st.st_uid == uid and st.st_nlink == 1
            and stat.S_IMODE(st.st_mode) == mode)


def _a0_locks_free_readonly(lock_paths, uid=0, proc_path="/proc/locks"):
    """Read a bounded /proc/locks snapshot; inspect lockfile metadata without acquiring any lock."""
    targets = set()
    for path in lock_paths:
        try:
            fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
        except OSError:
            raise Stop("A0_LOCK_FILE_UNREADABLE") from None
        try:
            st = os.fstat(fd)
            if (not stat.S_ISREG(st.st_mode) or st.st_uid != uid or st.st_nlink != 1
                    or st.st_mode & 0o077):
                raise Stop("A0_LOCK_FILE_UNSAFE")
            targets.add("%02x:%02x:%d" % (os.major(st.st_dev), os.minor(st.st_dev), st.st_ino))
        finally:
            os.close(fd)
    try:
        fd = os.open(proc_path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        raise Stop("A0_PROC_LOCKS_UNREADABLE") from None
    try:
        chunks = []
        total = 0
        while True:
            block = os.read(fd, (1 << 20) + 1)
            if not block:
                break
            total += len(block)
            if total > (1 << 20):
                raise Stop("A0_PROC_LOCKS_TOO_LARGE")
            chunks.append(block)
    finally:
        os.close(fd)
    try:
        lines = b"".join(chunks).decode("ascii").splitlines()
    except UnicodeDecodeError:
        raise Stop("A0_PROC_LOCKS_FORMAT") from None
    key_re = __import__("re").compile(r"[0-9a-fA-F]{2,}:[0-9a-fA-F]{2,}:[0-9]+\Z")
    for line in lines:
        fields = line.split()
        if len(fields) < 6:
            raise Stop("A0_PROC_LOCKS_FORMAT")
        keys = [x.lower() for x in fields if key_re.fullmatch(x)]
        if len(keys) != 1:
            raise Stop("A0_PROC_LOCKS_FORMAT")
        if keys[0] in targets:
            raise Stop("A0_LOCK_BUSY")
    return True


def a0_report(run, mods, spec, params, driver_sha256, lock_paths=LOCKS, uid=0, fs=None):
    """`run(argv)->(rc, bytes)` for the FIXED A0_ARGV table only; docker ones go through the closed runner.
    Returns {check: 'PASS'|'STOP:<code>'} plus an `overall`.  Never raises for a failed check; no host text echoed."""
    fs = fs or {}
    out = {}

    def check(name, fn):
        try:
            res = fn()
            out[name] = "PASS" if res is True else "STOP:" + (res if type(res) is str else "FAILED")
        except Stop as exc:
            out[name] = "STOP:" + str(exc)
        except Exception:  # noqa: BLE001
            out[name] = "STOP:A0_UNEXPECTED"

    check("driver_sha256", lambda: bool(_HEX64.fullmatch(driver_sha256 or "")))
    check("libs_pinned", lambda: all(m is not None for m in mods.values()) and len(mods) == len(LIB_PINS))

    def locks_free():
        return _a0_locks_free_readonly(lock_paths, uid)
    check("locks_free", locks_free)

    def timer_inactive():
        rc, data = run(A0_ARGV["timer"])
        return data.strip() in (b"inactive", b"failed", b"unknown") or "TIMER_ACTIVE"
    check("timer_inactive", timer_inactive)

    def no_updaters():
        rc, data = run(A0_ARGV["update_procs"])
        return data.strip() == b"0" or "UPDATER_PROCESS_PRESENT"
    check("no_update_processes", no_updaters)

    def containers():
        rc, data = run(A0_ARGV["containers"])
        rows = [ln.split(" ") for ln in data.decode("ascii", "replace").splitlines() if ln]
        if rc != 0 or any(len(r) != 3 for r in rows):
            return "CONTAINERS_UNEXPECTED"
        names = {r[1]: r[2] for r in rows}
        if spec["pg_container"] not in names:
            return "PG_CONTAINER_MISSING"
        return names[spec["pg_container"]] == "running" or "PG_NOT_RUNNING"
    check("containers", containers)

    allowed = build_allowlist(mods, spec, params)
    docker = make_runner(allowed)
    pt = mods["qa525-vnext-schema-cut-ports.py"]

    def images():
        for image in (spec["migrator_image_id"],):
            rc, data = docker((DOCKER, "image", "inspect", "--format", "{{.Id}}", image), 60)
            if rc != 0 or data != (image + "\n").encode():
                return "MIGRATOR_IMAGE_MISSING"
        for service, image in spec["images"].items():
            rc, data = docker((DOCKER, "image", "inspect", "--format", pt.REVISION_FORMAT, image), 60)
            if rc != 0 or data != (spec["revisions"][service] + "\n").encode():
                return "IMAGE_REVISION_MISMATCH"
        return True
    check("images", images)

    def ef100():
        rc, data = docker(pt._psql(spec["pg_container"], pt.HISTORY_SQL), 60)
        lines = data.decode("ascii", "replace").split("\n")[:-1]
        digest = "sha256:" + hashlib.sha256("\n".join(lines).encode("ascii", "replace")).hexdigest()
        return rc == 0 and len(lines) == 100 and digest == spec["baseline_sha256"] or "EF_NOT_PINNED_100"
    check("ef_history_100", ef100)

    check("migrator_env_mode", lambda: fs.get("file_ok", _file_mode_ok)(params["migrator_env_file"], 0o600, uid)
          or "MIGRATOR_ENV_NOT_ROOT_0600")
    check("grants_env_mode", lambda: fs.get("file_ok", _file_mode_ok)(params["grants_env_file"], 0o600, uid)
          or "GRANTS_ENV_NOT_ROOT_0600")
    check("uat_credential_mode", lambda: fs.get("file_ok", _file_mode_ok)(A0_UAT, 0o600, uid)
          or "UAT_CREDENTIAL_NOT_ROOT_0600")
    check("schema_env_dir_absent", lambda: not os.path.lexists(fs.get("env_dir", A0_ENV_DIR)) or "SCHEMA_ENV_DIR_PRESENT")
    check("abort_file_absent", lambda: not os.path.lexists(fs.get("abort", A0_ABORT)) or "ABORT_FILE_PRESENT")
    out["overall"] = "A0_PASS_READ_ONLY_EVIDENCE" if all(v == "PASS" for v in out.values()) else "A0_STOP"
    return out


# ---- API/WEB flight: per-instance verification, forward only (no automatic rollback, no retry of the swap). ------
FLIGHT_DEADLINE_S = 480
FLIGHT_POLL_S = 2


def make_flight(io, spec, target_sha, clock, sleep):
    """`io` supplies the effectful primitives (all injected, all read/ordered by the caller's allowlist):
      io.inspect(service)   -> {"cid","image","state","restarting","restarts","ip"}
      io.compose_up(service)-> bool   (force-recreate with the image-only override of the TARGET image; no pull/build)
      io.http(ip, port, path)-> (status:int, body:bytes)    direct to the container IP, never the public endpoint
      io.public_version()   -> str    (public qa-version source_sha)
    Returns the {"journal","health","served_sha"} dict the reviewed port expects.  Any doubt => journal "FAILED"."""
    if not HEX40_RE.fullmatch(target_sha or ""):
        raise Stop("CUT_FLIGHT_TARGET_INVALID")
    fail = {"journal": "FAILED", "health": False, "served_sha": ""}

    def wait_for(fn):
        end = clock() + FLIGHT_DEADLINE_S
        while True:
            try:
                if fn() is True:
                    return True
            except Stop:
                raise
            except Exception:  # noqa: BLE001
                pass
            if clock() >= end:
                return False
            sleep(FLIGHT_POLL_S)

    def verified_instance(service, old_cid, image):
        st = io.inspect(service)
        if (type(st) is dict and st["cid"] != old_cid and st["image"] == image
                and st["state"] == "running" and st["restarting"] is False and st["restarts"] == 0):
            return st
        return None

    def probe_api(old_cid):
        st = verified_instance("api", old_cid, spec["images"]["api"])
        if st is None:
            return False
        code, _ = io.http(st["ip"], 8080, "/health/ready")
        return code == 200

    def probe_web(old_cid):
        st = verified_instance("web", old_cid, spec["images"]["web"])
        if st is None:
            return False
        code, _ = io.http(st["ip"], 80, "/health/web")
        code2, body = io.http(st["ip"], 80, "/qa-version.json")
        return code == 200 and served_source_sha(code2, body) == target_sha

    def flight():
        old_api, old_web = io.inspect("api")["cid"], io.inspect("web")["cid"]
        if not io.compose_up("api") or not wait_for(lambda: probe_api(old_api)):
            return dict(fail)
        if not io.compose_up("web") or not wait_for(lambda: probe_web(old_web)):
            return dict(fail)
        if not wait_for(lambda: probe_api(old_api)) or io.public_version() != target_sha:
            return dict(fail)
        return {"journal": "APPLIED", "health": True, "served_sha": io.public_version()}
    return flight


HEX40_RE = __import__("re").compile(r"[0-9a-f]{40}\Z")


def served_source_sha(code, body):
    """Exact `source_sha` of a qa-version.json response, or None (no substring matching)."""
    import json
    if code != 200 or type(body) is not bytes or len(body) > (1 << 16):
        return None
    try:
        doc = json.loads(body.decode("utf-8"))
    except (UnicodeError, ValueError):
        return None
    sha = doc.get("source_sha") if type(doc) is dict else None
    return sha if type(sha) is str and HEX40_RE.fullmatch(sha) else None


def unwired(name):
    def step(*_a):
        raise Stop("CUT_STEP_NOT_WIRED_" + name)
    return step


# ---- G6 mode in main (OFF by default) -----------------------------------------------------------------------------
G6_MODE_ENABLED = True  # enabled by a reviewed, separate commit (dictamen 7225915717 order); never a runtime option, argv or env. The mode still STOPS closed without the pinned lib bytes, host/root checks, a valid signed GO, locks and journal
G6_FLAG = "--g6"
G6_AUTH_FLAG = "--authorization-sha256"
G6_LIB_DIR = "/opt/centenario/qa525-manual-cut-e5c40d3a/lib"        # location is NOT trust-bearing: every file is pinned by hash
G6_JOURNAL_ROOT = "/var/lib/pmgm-qa525-manual-cut-e5c40d3a/journal"  # must pre-exist (root, 0700); created by an authorised gate
G6_POLICY = "qa525-manual-cut-g6-policy-v1"
G6_PARAMS_NAME = "qa525-a0-g6-params-v1.json"
_HEX64 = __import__("re").compile(r"[a-f0-9]{64}\Z")


def _g6_parse(argv):
    """Closed grammar: --g6 <command> --authorization-sha256 <hex64> --go <abs path> --go-sig <abs path> [--name value]...
    (no abbreviations, no positionals).  Returns (command, auth_sha, go_path, sig_path, options)."""
    if (len(argv) < 8 or argv[0] != G6_FLAG or argv[1] not in G6_COMMANDS or argv[2] != G6_AUTH_FLAG
            or _HEX64.fullmatch(argv[3]) is None or argv[4] != G6_GO_FLAG or argv[6] != G6_GOSIG_FLAG):
        raise Stop("CUT_G6_ARGS_INVALID")
    go_path, sig_path = argv[5], argv[7]
    for pth in (go_path, sig_path):
        if (not pth.startswith("/") or pth.startswith("//") or os.path.normpath(pth) != pth or "\x00" in pth
                or len(pth) > 255):
            raise Stop("CUT_G6_ARGS_INVALID")
    rest = argv[8:]
    if len(rest) % 2:
        raise Stop("CUT_G6_ARGS_INVALID")
    options = []
    for i in range(0, len(rest), 2):
        name, value = rest[i], rest[i + 1]
        if not name.startswith("--") or len(name) < 3 or value.startswith("--"):
            raise Stop("CUT_G6_ARGS_INVALID")
        options.append((name[2:], value))
    return argv[1], argv[3], go_path, sig_path, options


# ---- signed G6 GO (route C) -----------------------------------------------------------------------------------------
# The Sponsor signs a 5-field canonical GO with his OPS key (OpenSSH Ed25519, namespace below, signed OFF-host in Termux).
# Verification = the pinned `ssh-keygen -Y verify` executed THROUGH the hash-verified FD; Ed25519 is never re-implemented.
# Until the two host-dependent pins below are filled by a reviewed change, the signed path is STOP (never invented).
G6_GO_FLAG = "--go"
G6_GOSIG_FLAG = "--go-sig"
G6_GO_NAMESPACE = "qa525-go-g6-v1@pmgm"  # distinct from the cut GO namespace (qa525-go-cut-v1@pmgm)
G6_GO_PRINCIPAL = "qa525-ops"
G6_GO_FIELDS = frozenset({"command", "op_sha256", "nonce", "expires_at", "driver_sha256"})
G6_GO_TTL_MAX = 900
G6_GO_MAX_BYTES = 2048
G6_GOSIG_MAX_BYTES = 4096
G6_OPS_FINGERPRINT = "SHA256:DN64Bjj/7SMjP7LX9Nwrcp3lPRBpT2cKPs1NmaL1Y5k"  # fixed by the Sponsor (Bitwarden); docs PREROOT-BOUNDARY L15
# PUBLIC key line delivered by the Sponsor from Termux (~/.ssh/qa525-ops.pub, 27-Nov); its fingerprint must equal the pin above.
G6_OPS_ALLOWED_SIGNERS = (b'qa525-ops namespaces="qa525-go-g6-v1@pmgm" '
                          b'ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAINmhs+MJy3gtpDc5mZNlPetUbii9II528HjcGemiBGa/\n')
G6_KEYGEN_PATH = "/usr/bin/ssh-keygen"
# sha256 of glmdch's real /usr/bin/ssh-keygen (regular file, root, 755, nlink 1, not a symlink), read-only gate PASS 27-Nov (#525 7226448792).
G6_KEYGEN_SHA256 = "sha256:2dd834413c9d3f4c0e3535b9fcf2e96e14c11f3d36fd23b6c5fc24e50411d051"
G6_GO_TEMP_ROOT = "/var/lib/pmgm-qa525-manual-cut-e5c40d3a"  # root 0700 (HOST-PREP); transient 0700 subdir, removed after use
_GO_NONCE = __import__("re").compile(r"[a-f0-9]{32,64}\Z")
_GO_PUB = __import__("re").compile(rb'qa525-ops namespaces="(qa525-go-(?:g6|cut)-v1@pmgm)" ssh-ed25519 ([A-Za-z0-9+/]{68})\n\Z')
_GO_PUB_PREFIX = b"\x00\x00\x00\x0bssh-ed25519\x00\x00\x00\x20"


def _g6_go_cfg(d):
    """Verifier configuration.  Production = the module constants (STOP while unpinned); tests inject `go_cfg`."""
    cfg = d.get("go_cfg")
    if cfg is None:
        cfg = {"keygen_path": G6_KEYGEN_PATH, "keygen_sha256": G6_KEYGEN_SHA256, "signers": G6_OPS_ALLOWED_SIGNERS,
               "fingerprint": G6_OPS_FINGERPRINT, "temp_root": G6_GO_TEMP_ROOT, "required_euid": 0, "binary_uid": 0,
               "temp_uid": 0}
    if (type(cfg) is not dict or type(cfg.get("signers")) is not bytes or type(cfg.get("keygen_sha256")) is not str):
        raise Stop("CUT_G6_GO_VERIFIER_NOT_PINNED")
    return cfg


def _g6_signers_fingerprint(signers):
    import base64
    found = _GO_PUB.fullmatch(signers) if type(signers) is bytes else None
    if found is None:
        raise Stop("CUT_G6_GO_SIGNERS_INVALID")
    try:
        blob = base64.b64decode(found.group(2), validate=True)
    except ValueError:
        raise Stop("CUT_G6_GO_SIGNERS_INVALID") from None
    if len(blob) != len(_GO_PUB_PREFIX) + 32 or not blob.startswith(_GO_PUB_PREFIX):
        raise Stop("CUT_G6_GO_SIGNERS_INVALID")
    return "SHA256:" + base64.b64encode(hashlib.sha256(blob).digest()).decode().rstrip("=")


def _g6_ident(st):
    return (st.st_dev, st.st_ino, st.st_size, st.st_mtime_ns, st.st_ctime_ns)


def _g6_open_keygen(cfg):
    """(fd, identity) of the hash-pinned binary; the caller executes THIS fd (no path swap window)."""
    path = cfg["keygen_path"]
    if type(path) is not str or not os.path.isabs(path) or os.path.normpath(path) != path:
        raise Stop("CUT_G6_GO_KEYGEN_INVALID")
    want = cfg["keygen_sha256"]
    if __import__("re").fullmatch(r"sha256:[a-f0-9]{64}", want) is None:
        raise Stop("CUT_G6_GO_VERIFIER_NOT_PINNED")
    fd = None
    try:
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
        st = os.fstat(fd)
        limit = 32 * 1024 * 1024
        if (not stat.S_ISREG(st.st_mode) or st.st_uid != cfg["binary_uid"] or st.st_nlink != 1
                or st.st_mode & 0o022 or not st.st_mode & 0o111 or not 0 < st.st_size <= limit):
            raise Stop("CUT_G6_GO_KEYGEN_UNTRUSTED")
        digest, total = hashlib.sha256(), 0
        while True:
            block = os.read(fd, 1 << 20)
            if not block:
                break
            total += len(block)
            if total > limit:
                raise Stop("CUT_G6_GO_KEYGEN_UNTRUSTED")
            digest.update(block)
        if total != st.st_size or _g6_ident(os.fstat(fd)) != _g6_ident(st):
            raise Stop("CUT_G6_GO_KEYGEN_CHANGED")
        import hmac
        if not hmac.compare_digest("sha256:" + digest.hexdigest(), want):
            raise Stop("CUT_G6_GO_KEYGEN_PIN_MISMATCH")
        return fd, _g6_ident(st)
    except BaseException as exc:
        if fd is not None:
            os.close(fd)
        if isinstance(exc, OSError):
            raise Stop("CUT_G6_GO_KEYGEN_UNAVAILABLE") from None
        raise


def _g6_verify_signature(go_bytes, sig_bytes, cfg):
    """True only if the pinned OpenSSH verifier prints exactly the expected `Good ...` line for the pinned key."""
    import hmac
    import shutil
    import tempfile
    if not hmac.compare_digest(_g6_signers_fingerprint(cfg["signers"]), cfg["fingerprint"]):
        raise Stop("CUT_G6_GO_FINGERPRINT_MISMATCH")
    if (type(go_bytes) is not bytes or not 0 < len(go_bytes) <= G6_GO_MAX_BYTES or type(sig_bytes) is not bytes
            or not sig_bytes.startswith(b"-----BEGIN SSH SIGNATURE-----\n")
            or not sig_bytes.endswith(b"-----END SSH SIGNATURE-----\n") or not 0 < len(sig_bytes) <= G6_GOSIG_MAX_BYTES):
        raise Stop("CUT_G6_GO_SIGNATURE_INVALID")
    if os.geteuid() != cfg["required_euid"]:
        raise Stop("CUT_G6_GO_ROOT_REQUIRED")
    try:
        tst = os.lstat(cfg["temp_root"])
    except OSError:
        raise Stop("CUT_G6_GO_TEMP_UNSAFE") from None
    if not stat.S_ISDIR(tst.st_mode) or tst.st_uid != cfg["temp_uid"] or tst.st_mode & 0o077:
        raise Stop("CUT_G6_GO_TEMP_UNSAFE")
    fd, before = _g6_open_keygen(cfg)
    tmp, cleanup_failed = None, False
    try:
        try:
            tmp = tempfile.mkdtemp(prefix="g6go-", dir=cfg["temp_root"])
            os.chmod(tmp, 0o700)
            for name, payload in (("allowed", cfg["signers"]), ("go.sig", sig_bytes)):
                pfd = os.open(os.path.join(tmp, name), os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
                try:
                    os.write(pfd, payload)
                    os.fsync(pfd)
                finally:
                    os.close(pfd)
            argv = ["ssh-keygen", "-Y", "verify", "-f", os.path.join(tmp, "allowed"), "-I", G6_GO_PRINCIPAL,
                    "-n", cfg.get("namespace", G6_GO_NAMESPACE), "-s", os.path.join(tmp, "go.sig")]
            with tempfile.TemporaryFile(mode="w+b", dir=tmp) as output:
                done = subprocess.run(argv, executable="/proc/self/fd/%d" % fd, pass_fds=(fd,), input=go_bytes,
                                      stdout=output, stderr=subprocess.DEVNULL, check=False, timeout=30, cwd=tmp,
                                      env={}, shell=False, close_fds=True)
                output.seek(0, os.SEEK_END)
                if output.tell() > 1024:
                    raise Stop("CUT_G6_GO_SIGNATURE_INVALID")
                output.seek(0)
                printed = output.read()
        except (OSError, subprocess.SubprocessError):
            raise Stop("CUT_G6_GO_EXEC_DENIED") from None
        if _g6_ident(os.fstat(fd)) != before:
            raise Stop("CUT_G6_GO_KEYGEN_CHANGED")
    finally:
        os.close(fd)
        if tmp is not None:
            try:
                shutil.rmtree(tmp)
            except OSError:
                cleanup_failed = True
    if cleanup_failed:
        raise Stop("CUT_G6_GO_TEMP_CLEANUP_FAILED")
    expected = ('Good "%s" signature for %s with ED25519 key %s\n'
                % (cfg.get("namespace", G6_GO_NAMESPACE), G6_GO_PRINCIPAL, cfg["fingerprint"])).encode()
    return done.returncode == 0 and hmac.compare_digest(printed, expected)


def g6_go_canonical(go):
    """The one canonical byte form (sorted keys, compact separators, ASCII); the Sponsor signs exactly these bytes."""
    import json
    return json.dumps(go, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii")


def g6_go_parse(go_bytes):
    import json
    try:
        go = json.loads(go_bytes.decode("ascii"))
    except (UnicodeError, ValueError, AttributeError):
        raise Stop("CUT_G6_GO_FORMAT_INVALID") from None
    if (type(go) is not dict or set(go) != G6_GO_FIELDS or type(go["command"]) is not str
            or type(go["op_sha256"]) is not str or _HEX64.fullmatch(go["op_sha256"]) is None
            or type(go["driver_sha256"]) is not str or _HEX64.fullmatch(go["driver_sha256"]) is None
            or type(go["nonce"]) is not str or _GO_NONCE.fullmatch(go["nonce"]) is None
            or type(go["expires_at"]) is not int or isinstance(go["expires_at"], bool)):
        raise Stop("CUT_G6_GO_FORMAT_INVALID")
    if g6_go_canonical(go) != go_bytes:  # rejects duplicate keys, whitespace, escapes, any non-canonical spelling
        raise Stop("CUT_G6_GO_FORMAT_INVALID")
    return go


def g6_check_go(go_bytes, sig_bytes, command, op_sha, driver_hex, now, cfg):
    """Authenticity first (pinned verifier), then the closed fields.  Returns the parsed GO or raises a fixed Stop."""
    if not _g6_verify_signature(go_bytes, sig_bytes, cfg):
        raise Stop("CUT_G6_GO_SIGNATURE_INVALID")
    go = g6_go_parse(go_bytes)
    if go["command"] != command or go["op_sha256"] != op_sha or go["driver_sha256"] != driver_hex:
        raise Stop("CUT_G6_GO_MISMATCH")
    if type(now) is not int or isinstance(now, bool) or not now < go["expires_at"]:
        raise Stop("CUT_G6_GO_EXPIRED")
    if go["expires_at"] - now > G6_GO_TTL_MAX:
        raise Stop("CUT_G6_GO_TTL_EXCEEDED")
    return go


_GO_NAME = __import__("re").compile(r"[A-Za-z0-9][A-Za-z0-9._-]{0,79}\Z")


def _g6_check_go_location(path, uid, go_dir):
    """GO and signature live DIRECTLY in the root-only directory `go_dir` (production: G6_GO_TEMP_ROOT): parent is a real
    directory (no symlink), owned by `uid`, mode exactly 0700 (no group/world access), and is not the journal root."""
    d, name = os.path.split(path)
    if d != go_dir or _GO_NAME.fullmatch(name) is None or os.path.normpath(d) == os.path.normpath(G6_JOURNAL_ROOT):
        raise Stop("CUT_G6_GO_LOCATION_INVALID")
    try:
        fd = os.open(d, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        raise Stop("CUT_G6_GO_LOCATION_INVALID") from None
    try:
        st = os.fstat(fd)
        if not stat.S_ISDIR(st.st_mode) or st.st_uid != uid or stat.S_IMODE(st.st_mode) != 0o700:
            raise Stop("CUT_G6_GO_LOCATION_INVALID")
    finally:
        os.close(fd)


def _g6_read_go_file(path, uid, limit):
    try:
        data = _read_meta(path, uid, (0o600, 0o400), limit)
    except (Stop, OSError):
        raise Stop("CUT_G6_GO_FILE_INVALID") from None
    if not data:
        raise Stop("CUT_G6_GO_FILE_INVALID")
    return data


def _self_sha256():
    fd = os.open(os.path.abspath(__file__), os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode):
            raise Stop("CUT_DRIVER_UNREADABLE")
        return hashlib.sha256(_read_exact(fd, st.st_size)).hexdigest()
    finally:
        os.close(fd)


def _spend_authorization(root, auth_sha, uid):
    """One Sponsor authorization text = one attempt: O_EXCL marker keyed by the literal-text hash, fsynced, spent BEFORE any
    effect and never re-opened (a repeat with the same text is STOP)."""
    path = os.path.join(root, "auth-" + auth_sha + ".spent")
    try:
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
    except FileExistsError:
        raise Stop("CUT_G6_AUTHORIZATION_SPENT") from None
    except OSError:
        raise Stop("CUT_G6_AUTHORIZATION_MARKER_FAILED") from None
    try:
        os.write(fd, b"spent\n")
        os.fsync(fd)
    finally:
        os.close(fd)
    dfd = os.open(root, os.O_RDONLY | os.O_DIRECTORY | os.O_CLOEXEC)
    try:
        os.fsync(dfd)
    finally:
        os.close(dfd)


def main_g6(argv, deps=None):
    """ONE G6 command per process.  Authority = pinned bytes + the Sponsor's literal-text hash passed in argv + host/root
    checks + locks + fresh nonce + journal marker, all BEFORE dispatch.  `deps` is for hermetic tests only."""
    d = deps or {}
    if not d.get("enabled", G6_MODE_ENABLED):
        raise Stop("G6_MODE_DISABLED")
    command, auth_sha, go_path, sig_path, options = _g6_parse(argv)
    cfg = _g6_go_cfg(d)  # STOP while the real key / verifier hash are not pinned (never invented)
    pins = dict(G6_PINS)
    pins["qa525-vnext-go-nonce-journal.py"] = LIB_PINS["qa525-vnext-go-nonce-journal.py"]
    mods = load_libs(d.get("lib_dir", G6_LIB_DIR), pins)
    uid = d.get("uid", os.geteuid())
    run = mods[G6_RUN]
    _, op_sha = g6_operation(run, command, options)
    if d.get("env") is not None:
        env = d["env"](mods)
    else:
        import socket
        env = build_g6_env(mods, uid, socket.gethostname(), os.geteuid())
    driver_hex = d.get("driver_sha256") or _self_sha256()
    now = d.get("now", int(__import__("time").time()))
    go_dir = d.get("go_dir", G6_GO_TEMP_ROOT)
    _g6_check_go_location(go_path, uid, go_dir)
    _g6_check_go_location(sig_path, uid, go_dir)
    go = g6_check_go(_g6_read_go_file(go_path, uid, G6_GO_MAX_BYTES), _g6_read_go_file(sig_path, uid, G6_GOSIG_MAX_BYTES),
                     command, op_sha, driver_hex, now, cfg)
    driver = "sha256:" + driver_hex
    policy = "sha256:" + hashlib.sha256(G6_POLICY.encode()).hexdigest()
    admission = "sha256:" + hashlib.sha256("|".join([driver, policy, auth_sha, op_sha]).encode()).hexdigest()
    authorization = {"driver_sha256": driver, "policy_sha256": policy, "admission_sha256": admission,
                     "g6_operation_sha256": op_sha, "g6_command": command}
    nonce = go["nonce"]  # comes from the authenticated GO: fresh, opaque, one per command; never derived or generated here
    root = d.get("root", G6_JOURNAL_ROOT)
    with Plane(d.get("lock_paths", LOCKS)) as plane:
        _require_plane(plane)
        _spend_authorization(root, auth_sha, uid)
        code = run_g6(mods, plane, root, uid, now, nonce, authorization, command, options, env, d.get("dispatch"),
                      expires_at=go["expires_at"])
    if code == 0 and command == "review":  # params stage: only after a successful review, same authorization/nonce
        opts = dict(options)
        state_root = d.get("state_root", run.STATE_ROOT)
        rec = build_a0_g6_params(mods, state_root, opts["archive-name"], opts["repo-id"], opts["key-epoch"],
                                 authorization, nonce, uid)
        write_a0_g6_params(os.path.join(state_root, "state-v2", G6_PARAMS_NAME), rec)
    return code


# ---- commit A: spec/params derivation from the signed plan + A0 command (read-only) ------------------------------
CUT_NETWORK = "centenario-qa-lab2_pmgm_srv01_internal"
CUT_PG_CONTAINER = "centenario-qa-lab2-postgres-1"
CUT_WRITE_ROLES = ("pmgm_app", "pmgm_runtime")
# TO_CONFIRM_BY_COTEJO: host-specific paths (root 0600) that the Sponsor/gate must create; never read for content here.
CUT_MIGRATOR_ENV = "/root/.qa525-cut-migrator.env"
CUT_GRANTS_ENV = "/root/.qa525-cut-grants.env"
CUT_PLAN_PATH = "/root/qa525-schema-cut-plan.json"
CUT_SPEC_TTL_S = 7200
A0_FLAG = "--a0"
A0_PINS_FLAG = "--pins-sha256"
_PLAN_PIN_KEYS = ("app_archive_sha256", "app_source_sha", "api_image_id", "baseline_history_sha256",
                  "grant_script_sha256", "migrator_image_digest", "plan_sha256", "postgate_sha256", "web_image_id")


def derive_cut(mods, plan_raw, pins, grant_script, gate_sql, now, uid=0):
    """Pure.  Validate the plan bytes with the REVIEWED check_plan against `pins`, then build (spec, params).
    Anything not bound by the plan (network, container, roles, env-file paths) is a driver constant above."""
    import json
    cp = mods["qa525-vnext-schema-cut-plan.py"]
    if type(pins) is not dict or set(pins) != set(_PLAN_PIN_KEYS):
        raise Stop("CUT_PINS_INVALID")
    try:
        cp.check_plan(plan_raw, pins)
    except Exception:  # noqa: BLE001 - library Stop text is not echoed
        raise Stop("CUT_PLAN_REJECTED") from None
    plan = json.loads(plan_raw.decode("ascii"))
    history = list(plan["history_ids"])
    dg = lambda b: "sha256:" + hashlib.sha256(b).hexdigest()  # noqa: E731
    revision = plan["app_source_sha"]
    if revision != SOURCE_SHA:
        raise Stop("CUT_PLAN_SOURCE_MISMATCH")
    spec = {"pg_container": CUT_PG_CONTAINER, "expires_at": int(now) + CUT_SPEC_TTL_S,
            "images": {"api": plan["api_image_id"], "web": plan["web_image_id"]},
            "revisions": {"api": revision, "web": revision},
            "migrator_image_id": plan["migrator_image_digest"],
            "baseline_sha256": dg("\n".join(history).encode("ascii")),
            "api_container_id": plan["api_container_id"], "write_roles": CUT_WRITE_ROLES}
    params = {"network": CUT_NETWORK, "pg_container": CUT_PG_CONTAINER,
              "migrator_env_file": CUT_MIGRATOR_ENV, "grants_env_file": CUT_GRANTS_ENV,
              "migrator_image_id": plan["migrator_image_digest"], "baseline_history_ids": history,
              "grant_script": grant_script, "gate_sql": gate_sql,
              "grant_script_sha256": plan["grant_script_sha256"], "postgate_sha256": plan["postgate_sha256"]}
    try:
        mods["qa525-vnext-schema-adapter.py"]._check_params(params)  # same validator the adapter applies at run time
    except Exception:  # noqa: BLE001 - library Stop text is not echoed
        raise Stop("CUT_PARAMS_REJECTED") from None
    try:
        mods["qa525-vnext-schema-cut-ports.py"]._common(spec)  # reviewed spec validator
    except Exception:  # noqa: BLE001
        raise Stop("CUT_SPEC_REJECTED") from None
    return spec, params


def _read_root_file(path, uid, max_bytes, mode=0o600):
    """Root-owned regular single-link file with exact mode, read through one fd, bounded."""
    try:
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
    except OSError:
        raise Stop("CUT_FILE_UNREADABLE") from None
    try:
        st = os.fstat(fd)
        if (not stat.S_ISREG(st.st_mode) or st.st_uid != uid or st.st_nlink != 1
                or stat.S_IMODE(st.st_mode) != mode or st.st_size > max_bytes):
            raise Stop("CUT_FILE_UNSAFE")
        data = _read_exact(fd, st.st_size)
        if os.read(fd, 1):
            raise Stop("CUT_FILE_TOO_LARGE")
    finally:
        os.close(fd)
    return data


def main_a0(argv, deps=None):
    """`--a0 --pins-sha256 HEX64`: READ-ONLY.  No marker, no lock held, no write, no journal, no GO.  The pins JSON is
    read from the host plan directory and must hash to HEX64 (Sponsor-literal in a later authorization)."""
    import json
    d = deps or {}
    if len(argv) != 3 or argv[0] != A0_FLAG or argv[1] != A0_PINS_FLAG or not _HEX64.fullmatch(argv[2]):
        raise Stop("A0_ARGS_INVALID")
    uid = d.get("uid", os.geteuid())
    mods = load_libs(d.get("lib_dir", G6_LIB_DIR))
    rf = d.get("read_root_file", _read_root_file)
    pins_raw = rf(d.get("pins_path", CUT_PLAN_PATH + ".pins"), uid, 4096)
    if hashlib.sha256(pins_raw).hexdigest() != argv[2]:
        raise Stop("A0_PINS_HASH_MISMATCH")
    pins = json.loads(pins_raw.decode("ascii"))
    plan_raw = rf(d.get("plan_path", CUT_PLAN_PATH), uid, 65536)
    grant = rf(d.get("grants_path", CUT_GRANTS_SCRIPT_PATH), uid, MAX_OUT, 0o600)
    gate = rf(d.get("gate_path", CUT_GATE_SQL_PATH), uid, MAX_OUT, 0o600)
    now = d.get("now", int(__import__("time").time()))
    spec, params = derive_cut(mods, plan_raw, pins, grant, gate, now, uid)
    run = d.get("run") or _a0_run
    rep = a0_report(run, mods, spec, params, d.get("driver_sha256") or _self_sha256(), uid=uid, fs=d.get("fs"))
    for key in sorted(rep):
        sys.stdout.write("A0_%s=%s\n" % (key.upper(), rep[key]))
    return 0 if rep["overall"] == "A0_PASS_READ_ONLY_EVIDENCE" else 1


CUT_GRANTS_SCRIPT_PATH = "/root/.qa525-cut-grants.sh"  # TO_CONFIRM_BY_COTEJO
CUT_GATE_SQL_PATH = "/root/.qa525-cut-postgate.sql"    # TO_CONFIRM_BY_COTEJO


def _a0_run(argv):
    """Fixed A0_ARGV tuples only (host read-only probes + docker through the closed runner in a0_report)."""
    argv = tuple(argv)
    if argv not in tuple(A0_ARGV.values()):
        raise Stop("A0_ARGV_NOT_ALLOWED")
    proc = subprocess.run(argv, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=ENV, shell=False,
                          timeout=60, check=False)
    return proc.returncode, proc.stdout[:MAX_OUT + 1]


# ---- commit B: collaborators (evidence reader, abort probe, flight wiring) --------------------------------------
EVIDENCE_MAX_BYTES = 1 << 20


def make_evidence_reader(state_dir, names, uid=0, rf=None):
    """Read ONLY the named evidence files (closed set) from `state_dir`; root 0600, bounded.  Names are the reviewed
    ports' EVIDENCE keys; any other name => STOP (no path built from caller text)."""
    rf = rf or _read_root_file
    closed = frozenset(names)

    def read_evidence(name):
        if name not in closed or not _NAME.fullmatch(name):
            raise Stop("CUT_EVIDENCE_NAME_INVALID")
        return rf(os.path.join(state_dir, name), uid, EVIDENCE_MAX_BYTES)
    return read_evidence


def build_collab(mods, spec, pins, archive_epoch, read_evidence, verifier, flight_io, uat_checks, clock, sleep,
                 expected_104_sha256, abort_path=A0_ABORT):
    """Assemble the ten collaborators `build_steps` needs.  Pure wiring: no effect, no I/O at build time.
    The flight is forward-only (make_flight): no automatic rollback, no retry of the swap."""
    pt = mods["qa525-vnext-schema-cut-ports.py"]
    if (type(pins) is not dict or set(pins) != set(pt.EVIDENCE) or not callable(read_evidence)
            or not callable(verifier) or type(uat_checks) is not tuple or not uat_checks):
        raise Stop("CUT_COLLAB_INPUT_INVALID")
    target = spec["revisions"]["web"]
    return {
        "clock": clock,
        "abort": lambda: os.path.lexists(abort_path),
        "read_evidence": read_evidence, "verifier": verifier,
        "evidence_pins": dict(pins), "archive_epoch": archive_epoch,
        "flight": make_flight(flight_io, spec, target, lambda: clock().timestamp(), sleep),
        "target_web_sha": target, "checks": uat_checks,
        "expected_104_sha256": expected_104_sha256,
    }


# ---- commit D1c: pinned "extra" file + production collaborator wiring ----------------------------------------------
CUT_EXTRA_PATH = CUT_PLAN_PATH + ".extra"           # TO_CONFIRM_BY_COTEJO
CUT_LAYOUT_PATH = "/root/qa525-cut-host-layout.json"  # TO_CONFIRM_BY_COTEJO
CUT_UAT_SPEC_PATH = "/root/qa525-cut-uat-spec.json"   # TO_CONFIRM_BY_COTEJO
EXTRA_SCHEMA = "qa525-cut-extra-v2"
EXTRA_FIELDS = frozenset({"schema", "layout_sha256", "uat_spec_sha256", "evidence_pins", "evidence_paths", "g6_expected",
                          "archive_epoch"})
EVIDENCE_NAMES = ("capture", "identity", "review", "receipt", "restore")
# The reviewed port (`make_verify_backup`) has two opaque pinned-bytes slots called "admission" and "approval".  The extra file
# uses the REAL names of the fresh-G6 state files bound there (capture record, repository identity); they carry no admission or
# approval semantics and are only hash-checked against their pins.  The verifier reads review/receipt/restore only.
PORT_SLOT = {"admission": "capture", "approval": "identity", "review": "review", "receipt": "receipt", "restore": "restore"}


def load_extra(raw, pin_sha256):
    """Canonical JSON bound by the authorization (`--extra-sha256`) and by the GO operation hash."""
    import json
    if type(raw) is not bytes or not 0 < len(raw) <= 16384 or hashlib.sha256(raw).hexdigest() != pin_sha256:
        raise Stop("CUT_EXTRA_PIN_MISMATCH")
    try:
        ex = json.loads(raw.decode("ascii"))
    except (UnicodeError, ValueError):
        raise Stop("CUT_EXTRA_INVALID") from None
    dg = __import__("re").compile(r"sha256:[0-9a-f]{64}\Z")
    ok = (type(ex) is dict and set(ex) == EXTRA_FIELDS and ex["schema"] == EXTRA_SCHEMA
          and raw == json.dumps(ex, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii") + b"\n"
          and type(ex["layout_sha256"]) is str and _HEX64.fullmatch(ex["layout_sha256"])
          and type(ex["uat_spec_sha256"]) is str and _HEX64.fullmatch(ex["uat_spec_sha256"])
          and type(ex["evidence_pins"]) is dict and set(ex["evidence_pins"]) == set(EVIDENCE_NAMES)
          and all(type(v) is str and dg.fullmatch(v) for v in ex["evidence_pins"].values())
          and type(ex["evidence_paths"]) is dict and set(ex["evidence_paths"]) == set(EVIDENCE_NAMES)
          and all(type(v) is str and _ABS.fullmatch(v) and ".." not in v.split("/") and "//" not in v
                  for v in ex["evidence_paths"].values())
          and type(ex["g6_expected"]) is dict
          and set(ex["g6_expected"]) == {"archive_sha256", "offhost_sha256", "restic_repo_id", "key_epoch"}
          and all(type(ex["g6_expected"][k]) is str and dg.fullmatch(ex["g6_expected"][k])
                  for k in ("archive_sha256", "offhost_sha256"))
          and type(ex["g6_expected"]["restic_repo_id"]) is str and _HEX64.fullmatch(ex["g6_expected"]["restic_repo_id"])
          and type(ex["g6_expected"]["key_epoch"]) is str
          and __import__("re").fullmatch(r"[a-f0-9]{32}", ex["g6_expected"]["key_epoch"])
          and type(ex["archive_epoch"]) is int and not isinstance(ex["archive_epoch"], bool) and ex["archive_epoch"] > 0)
    if not ok:
        raise Stop("CUT_EXTRA_INVALID")
    return ex


def make_evidence_reader_paths(paths, names, uid=0, rf=None):
    """Closed name -> pinned absolute path; the reviewed port still hash-checks every file against its pin."""
    rf = rf or _read_root_file
    closed = frozenset(names)

    def read_evidence(name):
        if name not in closed or name not in paths:
            raise Stop("CUT_EVIDENCE_NAME_INVALID")
        return rf(paths[name], uid, EVIDENCE_MAX_BYTES)
    return read_evidence


def host_collab(mods, spec, params, d, uid, now, extra):
    """Production collaborators from pinned data only.  Injectable (`deps`) for hermetic tests; nothing is inferred."""
    import datetime as _dt
    import time as _t
    pt = mods["qa525-vnext-schema-cut-ports.py"]
    ad = mods["qa525-vnext-schema-adapter.py"]
    rf = d.get("read_root_file", _read_root_file)
    lay = load_layout(rf(d.get("layout_path", CUT_LAYOUT_PATH), uid, 16384), extra["layout_sha256"])
    uat_spec = load_uat_spec(rf(d.get("uat_spec_path", CUT_UAT_SPEC_PATH), uid, 16384), extra["uat_spec_sha256"])
    token = read_uat_token(rf(d.get("uat_cred_path", A0_UAT), uid, 8192), now)
    flight_io = d.get("flight_io") or HostFlightIO(lay, spec)
    uat_io = d.get("uat_io") or HostUatGet(flight_io)
    evlib = d.get("evidence_lib") or load_libs(d.get("lib_dir", G6_LIB_DIR), {G6_LIB: G6_PIN})[G6_LIB]
    clock = d.get("clock") or (lambda: _dt.datetime.now(_dt.timezone.utc))
    sleep = d.get("sleep") or _t.sleep
    if set(PORT_SLOT) != set(pt.EVIDENCE):
        raise Stop("CUT_EVIDENCE_SLOTS_DRIFT")
    slot_paths = {slot: extra["evidence_paths"][real] for slot, real in PORT_SLOT.items()}
    slot_pins = {slot: extra["evidence_pins"][real] for slot, real in PORT_SLOT.items()}
    reader = make_evidence_reader_paths(slot_paths, pt.EVIDENCE, uid, rf)
    verifier = make_evidence_verifier(evlib, extra["g6_expected"], clock, spec["expires_at"])
    after = ad.expected_history_after(params["baseline_history_ids"])
    expected_104 = "sha256:" + hashlib.sha256("\n".join(after).encode("ascii")).hexdigest()
    checks = make_uat_checks(uat_spec, uat_io, token, lay["ports"])
    return build_collab(mods, spec, slot_pins, extra["archive_epoch"], reader, verifier, flight_io, checks,
                        clock, sleep, expected_104, d.get("abort_path", A0_ABORT))


# ---- commit C: `--cut` command (signed GO + literal authorization + A0 PASS + locks + marker -> run_cut) -------------
CUT_FLAG = "--cut"
CUT_EXTRA_FLAG = "--extra-sha256"
_CUT_NONCE = __import__("re").compile(r"[a-f0-9]{64}\Z")  # = schema-cut journal store/contract NONCE (2026-12-04 root cause)
CUT_GO_NAMESPACE = "qa525-go-cut-v1@pmgm"
CUT_COMMAND = "cut"
CUT_OPERATION_SCHEMA = "qa525-cut-operation-v1"
CUT_POLICY = "qa525-manual-cut-cut-policy-v1"
CUT_OPS_ALLOWED_SIGNERS = (b'qa525-ops namespaces="qa525-go-cut-v1@pmgm" '
                           b'ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAINmhs+MJy3gtpDc5mZNlPetUbii9II528HjcGemiBGa/\n')
CUT_RESULT_OK = "QA525_MANUAL_CUT=PASS UAT_PASS"
CUT_TERMINALS = ("PRE_DDL_STOP", "PARTIAL_SCHEMA_STOP", "APP_PARTIAL_STOP", "UAT_STOP")


def cut_operation(spec, params, plan_sha256, extra_sha256="0" * 64):
    """Canonical operation bytes + sha256 that the cut GO binds: the exact plan, images, migrator, SQL pins and targets.
    Any change in what will be applied changes this hash, so a signed GO cannot be reused for another plan."""
    import json
    body = {"schema": CUT_OPERATION_SCHEMA, "source_sha": SOURCE_SHA, "plan_sha256": plan_sha256, "extra_sha256": extra_sha256,
            "migrator_image_id": spec["migrator_image_id"], "images": spec["images"],
            "api_container_id": spec["api_container_id"], "baseline_sha256": spec["baseline_sha256"],
            "grant_script_sha256": params["grant_script_sha256"], "postgate_sha256": params["postgate_sha256"],
            "pg_container": spec["pg_container"], "network": params["network"]}
    raw = json.dumps(body, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii")
    return raw, hashlib.sha256(raw).hexdigest()


def _cut_go_cfg(d):
    cfg = d.get("go_cfg")
    if cfg is None:
        cfg = {"keygen_path": G6_KEYGEN_PATH, "keygen_sha256": G6_KEYGEN_SHA256, "signers": CUT_OPS_ALLOWED_SIGNERS,
               "fingerprint": G6_OPS_FINGERPRINT, "temp_root": G6_GO_TEMP_ROOT, "required_euid": 0, "binary_uid": 0,
               "temp_uid": 0}
    cfg = dict(cfg, namespace=CUT_GO_NAMESPACE)
    if type(cfg.get("signers")) is not bytes or type(cfg.get("keygen_sha256")) is not str:
        raise Stop("CUT_GO_VERIFIER_NOT_PINNED")
    return cfg


def _cut_parse(argv):
    """`--cut --authorization-sha256 H --pins-sha256 H --extra-sha256 H --go PATH --go-sig PATH`, exact order, nothing else."""
    if len(argv) != 11 or argv[0] != CUT_FLAG or argv[1] != G6_AUTH_FLAG or argv[3] != A0_PINS_FLAG \
            or argv[5] != CUT_EXTRA_FLAG or argv[7] != G6_GO_FLAG or argv[9] != G6_GOSIG_FLAG:
        raise Stop("CUT_ARGS_INVALID")
    if not all(_HEX64.fullmatch(argv[i]) for i in (2, 4, 6)):
        raise Stop("CUT_ARGS_INVALID")
    return argv[2], argv[4], argv[6], argv[8], argv[10]


_LIBSTOP_CODE = __import__("re").compile(r"[A-Z][A-Z0-9_]{2,80}\Z")


def _stop_code(exc):
    """Fixed-class code of a STOP.  The pinned libraries define their OWN `Stop` class (same name, different class object), so
    `isinstance(exc, Stop)` misses them; accept a library Stop only by class name and only when its text is a closed
    UPPER_SNAKE code (never host text, paths or data).  Anything else stays CUT_UNEXPECTED."""
    if isinstance(exc, Stop):
        return str(exc)
    if type(exc).__name__ == "Stop":
        text = str(exc)
        if _LIBSTOP_CODE.fullmatch(text):
            return text
    return "CUT_UNEXPECTED"


_DIAG_CODE = __import__("re").compile(r"[A-Z][A-Z0-9_]{2,63}\Z")


def journal_diag(error):
    """Closed, non-sensitive diagnostic of a journal-store failure: `<ExceptionType>:<FIXED_CODE|errno N|->`.  Added
    after the real cut of 2026-12-04 stopped with SCHEMA_EXEC_JOURNAL_AMBIGUOUS and no cause: only a type name, an
    ALL-CAPS fixed code or an errno number can leave (never paths, messages or values).  The pinned executor is not
    modified, so the e5c40d3a pins stay valid."""
    import re as _re
    kind = type(error).__name__
    kind = kind if _re.fullmatch(r"[A-Za-z][A-Za-z0-9_]{0,40}", kind) else "Exception"
    errno = getattr(error, "errno", None)
    if type(errno) is int:
        return "%s:errno %d" % (kind, errno)
    text = error.args[0] if getattr(error, "args", None) and type(error.args[0]) is str else ""
    return "%s:%s" % (kind, text if _DIAG_CODE.fullmatch(text) else "-")


_JOURNAL_DIAG = __import__("re").compile(r"[A-Za-z][A-Za-z0-9_]{0,40}:(errno [0-9]{1,5}|[A-Z][A-Z0-9_]{2,63}|-)@[A-Z_0-9]{3,32}"
                                         r"|RECORD_INVALID@[A-Z_0-9]{3,32}")


def _stop_text(exc):
    """`_stop_code` plus, when the journal stopped the cut, its closed diagnostic (lesson of the 2026-12-04 cut)."""
    code = _stop_code(exc)
    diag = getattr(exc, "journal_diag", None)
    if type(diag) is str and _JOURNAL_DIAG.fullmatch(diag):
        return "%s JOURNAL_DIAG=%s" % (code, diag)
    return code


def main_cut(argv, deps=None):
    """ONE cut attempt per process.  Order (every step BEFORE the first effect):
    args -> pinned libs -> plan/pins/SQL (root 0600) -> derive -> A0 report must be PASS -> signed GO (namespace cut,
    command cut, op hash, driver hash, TTL) -> authorization text hash -> host collaborators present -> five locks ->
    authorization marker spent -> nonce marker spent -> sequencer.  Host collaborators missing => STOP, nothing spent."""
    import json
    d = deps or {}
    auth_sha, pins_sha, extra_sha, go_path, sig_path = _cut_parse(argv)
    uid = d.get("uid", os.geteuid())
    mods = load_libs(d.get("lib_dir", G6_LIB_DIR))
    rf = d.get("read_root_file", _read_root_file)
    pins_raw = rf(d.get("pins_path", CUT_PLAN_PATH + ".pins"), uid, 4096)
    if hashlib.sha256(pins_raw).hexdigest() != pins_sha:
        raise Stop("CUT_PINS_HASH_MISMATCH")
    pins = json.loads(pins_raw.decode("ascii"))
    plan_raw = rf(d.get("plan_path", CUT_PLAN_PATH), uid, 65536)
    grant = rf(d.get("grants_path", CUT_GRANTS_SCRIPT_PATH), uid, MAX_OUT)
    gate = rf(d.get("gate_path", CUT_GATE_SQL_PATH), uid, MAX_OUT)
    now = d.get("now", int(__import__("time").time()))
    spec, params = derive_cut(mods, plan_raw, pins, grant, gate, now, uid)
    driver_hex = d.get("driver_sha256") or _self_sha256()
    rep = a0_report(d.get("run") or _a0_run, mods, spec, params, driver_hex, uid=uid, fs=d.get("fs"))
    if rep["overall"] != "A0_PASS_READ_ONLY_EVIDENCE":
        raise Stop("CUT_A0_NOT_PASS")
    extra = load_extra(rf(d.get("extra_path", CUT_EXTRA_PATH), uid, 16384), extra_sha)
    _, op_sha = cut_operation(spec, params, pins["plan_sha256"], extra_sha)
    cfg = _cut_go_cfg(d)
    go_dir = d.get("go_dir", G6_GO_TEMP_ROOT)
    _g6_check_go_location(go_path, uid, go_dir)
    _g6_check_go_location(sig_path, uid, go_dir)
    go = g6_check_go(_g6_read_go_file(go_path, uid, G6_GO_MAX_BYTES), _g6_read_go_file(sig_path, uid, G6_GOSIG_MAX_BYTES),
                     CUT_COMMAND, op_sha, driver_hex, now, cfg)
    if _CUT_NONCE.fullmatch(go["nonce"]) is None:  # the journal store only takes 64 hex: refuse BEFORE anything is spent
        raise Stop("CUT_GO_NONCE_NOT_64_HEX")
    factory = d.get("collab_factory")
    if factory is None:  # production wiring: every input is pinned data; any absence/mismatch => STOP before anything is spent
        collab = host_collab(mods, spec, params, d, uid, now, extra)
    else:
        collab = factory(mods, spec, params)
    driver = "sha256:" + driver_hex
    policy = "sha256:" + hashlib.sha256(CUT_POLICY.encode()).hexdigest()
    admission = "sha256:" + hashlib.sha256("|".join([driver, policy, auth_sha, op_sha]).encode()).hexdigest()
    authorization = {"plan_sha256": pins["plan_sha256"], "driver_sha256": driver, "policy_sha256": policy,
                     "admission_sha256": admission}
    root = d.get("root", G6_JOURNAL_ROOT)
    with Plane(d.get("lock_paths", LOCKS)) as plane:
        _require_plane(plane)
        _spend_authorization(root, auth_sha, uid)
        try:
            result = run_cut(mods, plane, root, uid, now, go["nonce"], authorization, spec, params, collab)
        except Exception as exc:  # noqa: BLE001 - fixed class only, never host text
            sys.stdout.write("QA525_MANUAL_CUT=STOP %s\n" % _stop_text(exc))
            return 1
    sys.stdout.write(CUT_RESULT_OK + "\n" if result.get("phases", ())[-1:] == ("UAT_PASS",) else "QA525_MANUAL_CUT=STOP UAT_NOT_PASS\n")
    return 0 if result.get("phases", ())[-1:] == ("UAT_PASS",) else 1


# ---- commit D1a: host layout (pinned data, never inferred) + real flight IO with closed argv --------------------
LAYOUT_SCHEMA = "qa525-cut-host-layout-v2"
LAYOUT_FIELDS = frozenset({"schema", "project", "project_dir", "config_files_by_service", "env_file", "services", "network",
                           "ports", "public_version_url", "override_dir"})
_ABS = __import__("re").compile(r"/[A-Za-z0-9._/-]{1,200}\Z")
_CID = __import__("re").compile(r"[0-9a-f]{64}\Z")
_URL = __import__("re").compile(r"https://[a-z0-9.-]{1,120}/[A-Za-z0-9._/-]{1,80}\Z")


def load_layout(raw, pins_sha256):
    """The host layout is DATA captured by a separate read-only gate and pinned by hash in the authorization; any
    missing or malformed field => STOP (paths are never completed by inference)."""
    import json
    if type(raw) is not bytes or not 0 < len(raw) <= 16384 or hashlib.sha256(raw).hexdigest() != pins_sha256:
        raise Stop("CUT_LAYOUT_PIN_MISMATCH")
    try:
        lay = json.loads(raw.decode("ascii"))
    except (UnicodeError, ValueError):
        raise Stop("CUT_LAYOUT_INVALID") from None
    ok = (type(lay) is dict and set(lay) == LAYOUT_FIELDS and lay["schema"] == LAYOUT_SCHEMA
          and raw == json.dumps(lay, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii") + b"\n"
          and type(lay["project"]) is str and _NAME.fullmatch(lay["project"])
          and type(lay["project_dir"]) is str and _ABS.fullmatch(lay["project_dir"])
          and type(lay["override_dir"]) is str and _ABS.fullmatch(lay["override_dir"])
          and (lay["env_file"] is None or (type(lay["env_file"]) is str and _ABS.fullmatch(lay["env_file"])))
          and type(lay["config_files_by_service"]) is dict and set(lay["config_files_by_service"]) == {"api", "web"}
          and all(type(lst) is list and 1 <= len(lst) <= 8 and len({f["path"] for f in lst if type(f) is dict}) == len(lst)
                  and all(type(f) is dict and set(f) == {"path", "sha256"} and type(f["path"]) is str
                          and _ABS.fullmatch(f["path"]) and type(f["sha256"]) is str and _HEX64.fullmatch(f["sha256"])
                          for f in lst)
                  for lst in lay["config_files_by_service"].values())
          and type(lay["services"]) is dict and set(lay["services"]) == {"api", "web"}
          and all(type(v) is str and _NAME.fullmatch(v) for v in lay["services"].values())
          and type(lay["network"]) is str and _NAME.fullmatch(lay["network"])
          and type(lay["ports"]) is dict and set(lay["ports"]) == {"api", "web"}
          and all(type(v) is int and not isinstance(v, bool) and 1 <= v <= 65535 for v in lay["ports"].values())
          and type(lay["public_version_url"]) is str and _URL.fullmatch(lay["public_version_url"]))
    if not ok or any(".." in x.split("/") or "//" in x for x in
                     [lay["project_dir"], lay["override_dir"]] + [f["path"] for lst in lay["config_files_by_service"].values() for f in lst]):
        raise Stop("CUT_LAYOUT_INVALID")
    return lay


class HostFlightIO:
    """Real primitives for `make_flight`.  Every docker argv is built from the validated layout plus a 64-hex container
    id; compose input files are hash-verified immediately before use; HTTP goes direct to the container IP (no proxy,
    no redirects, bounded) and the public URL is the pinned one.  All effects are injectable for hermetic tests."""

    def __init__(self, layout, spec, runner=None, http=None, read_file=None, write_override=None, fetch_public=None):
        self.lay, self.spec = layout, spec
        self.runner = runner or self._run
        self.http_fn = http or self._http
        self.read_file = read_file or self._read
        self.write_override = write_override or self._write_override
        self.fetch_public = fetch_public or self._fetch_public

    @staticmethod
    def _run(argv, timeout):
        proc = subprocess.run(tuple(argv), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=ENV, shell=False,
                              timeout=timeout, check=False)
        return proc.returncode, proc.stdout[:MAX_OUT + 1]

    @staticmethod
    def _read(path):
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
        try:
            st = os.fstat(fd)
            if not stat.S_ISREG(st.st_mode) or st.st_uid != 0 or st.st_mode & 0o022 or st.st_size > (1 << 20):
                raise Stop("CUT_FLIGHT_COMPOSE_FILE_UNSAFE")
            return _read_exact(fd, st.st_size)
        finally:
            os.close(fd)

    def _argv(self, *rest):
        argv = (DOCKER,) + tuple(rest)
        if any(type(a) is not str or "\x00" in a for a in argv):
            raise Stop("CUT_FLIGHT_ARGV_INVALID")
        return argv

    def _container(self, service):
        svc = self.lay["services"][service]
        # -a: the quiesce step leaves the API STOPPED; `ps -q` only lists running containers and made the real cut
        # stop with CUT_FLIGHT_CONTAINER_AMBIGUOUS (2026-12-04).  Exactly one id per project+service label is required.
        rc, out = self.runner(self._argv("ps", "-aq", "--filter", "label=com.docker.compose.project=" + self.lay["project"],
                                         "--filter", "label=com.docker.compose.service=" + svc, "--no-trunc"), 30)
        ids = out.decode("ascii", "replace").split()
        if rc != 0 or len(ids) != 1 or not _CID.fullmatch(ids[0]):
            raise Stop("CUT_FLIGHT_CONTAINER_AMBIGUOUS")
        return ids[0]

    def inspect(self, service):
        import json
        cid = self._container(service)
        fmt = ("{\"cid\":{{json .Id}},\"image\":{{json .Image}},\"state\":{{json .State.Status}},"
               "\"restarting\":{{json .State.Restarting}},\"restarts\":{{json .RestartCount}},"
               "\"ip\":{{json (index .NetworkSettings.Networks \"" + self.lay["network"] + "\").IPAddress}}}")
        rc, out = self.runner(self._argv("inspect", "--format", fmt, cid), 30)
        try:
            st = json.loads(out.decode("ascii"))
        except (UnicodeError, ValueError):
            raise Stop("CUT_FLIGHT_INSPECT_INVALID") from None
        if rc != 0 or type(st) is not dict or st.get("cid") != cid or set(st) != {"cid", "image", "state", "restarting",
                                                                                 "restarts", "ip"}:
            raise Stop("CUT_FLIGHT_INSPECT_INVALID")
        return st

    def _verified_compose_args(self, service):
        args = ["compose", "-p", self.lay["project"], "--project-directory", self.lay["project_dir"]]
        if self.lay["env_file"] is not None:
            args += ["--env-file", self.lay["env_file"]]
        for f in self.lay["config_files_by_service"][service]:
            data = self.read_file(f["path"])
            if hashlib.sha256(data).hexdigest() != f["sha256"]:
                raise Stop("CUT_FLIGHT_COMPOSE_FILE_PIN_MISMATCH")
            args += ["-f", f["path"]]
        return args

    def _write_override(self, service, image):
        path = os.path.join(self.lay["override_dir"], "qa525-cut-override-%s.yml" % service)
        body = ("services:\n  %s:\n    image: %s\n" % (self.lay["services"][service], image)).encode("ascii")
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        try:
            os.write(fd, body)
            os.fsync(fd)
        finally:
            os.close(fd)
        return path

    def compose_up(self, service):
        """Image-only override of the TARGET image id, no pull, no build, no dependencies, single service."""
        image = self.spec["images"][service]
        if not _HEX64.fullmatch(image[len("sha256:"):]) or not image.startswith("sha256:"):
            raise Stop("CUT_FLIGHT_IMAGE_INVALID")
        args = self._verified_compose_args(service)
        override = self.write_override(service, image)
        args += ["-f", override, "up", "-d", "--no-deps", "--no-build", "--pull", "never", "--force-recreate",
                 self.lay["services"][service]]
        rc, _ = self.runner(self._argv(*args), 300)
        return rc == 0

    @staticmethod
    def _http(ip, port, path):
        import http.client
        import ipaddress
        ipaddress.IPv4Address(ip)
        conn = http.client.HTTPConnection(ip, port, timeout=5)
        try:
            conn.request("GET", path, headers={"Connection": "close"})
            resp = conn.getresponse()
            return resp.status, resp.read(1 << 16)
        finally:
            conn.close()

    def http(self, ip, port, path):
        if port not in (self.lay["ports"]["api"], self.lay["ports"]["web"]) or not path.startswith("/"):
            raise Stop("CUT_FLIGHT_HTTP_NOT_ALLOWED")
        return self.http_fn(ip, port, path)

    def public_version(self):
        """source_sha served by the WEB container itself (glmdch does not resolve its own public domain: DNS timeout on
        2026-12-04).  The check through the public domain is done from outside the host, not here."""
        sha = self.fetch_public(self.lay["public_version_url"])
        return sha if type(sha) is str and HEX40_RE.fullmatch(sha) else ""

    def _fetch_public(self, url):  # noqa: ARG002 - url kept for the injectable signature; not fetched on the host
        st = self.inspect("web")
        code, body = self.http(st["ip"], self.lay["ports"]["web"], "/qa-version.json")
        return served_source_sha(code, body)


class _NoRedirect(__import__("urllib.request").request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k):
        return None


# ---- commit D1b: G6 evidence verifier + read-only UAT checks (pinned data, GET only) -------------------------------
def make_evidence_verifier(evidence_lib, expected, clock, admission_expires_at):
    """verifier(data) for the reviewed `verify_backup` port.  `evidence_lib` = the G6 v2 evidence module loaded by its
    pin; `expected` = {archive_sha256 'sha256:..', offhost_sha256 'sha256:..', restic_repo_id, key_epoch} taken from the
    fresh G6 params file.  The library checks consistency AND its own 48 h checkpoint window; any Stop => False."""
    need = {"archive_sha256", "offhost_sha256", "restic_repo_id", "key_epoch"}
    if type(expected) is not dict or set(expected) != need:
        raise Stop("CUT_EVIDENCE_EXPECTED_INVALID")

    def verifier(data):
        try:
            res = evidence_lib.inspect(
                review_bytes=data["review"], receipt_bytes=data["receipt"], restore_bytes=data["restore"],
                pins={"review_sha256": "sha256:" + hashlib.sha256(data["review"]).hexdigest(),
                      "receipt_sha256": "sha256:" + hashlib.sha256(data["receipt"]).hexdigest(),
                      "restore_sha256": "sha256:" + hashlib.sha256(data["restore"]).hexdigest()},
                observed_archive_sha256=expected["archive_sha256"],
                downloaded_offhost_sha256=expected["offhost_sha256"],
                expected_restic_repo_id=expected["restic_repo_id"], expected_key_epoch=expected["key_epoch"],
                now=clock(), admission_expires_at=_utc(admission_expires_at))
        except Exception:  # noqa: BLE001 - library Stop text is not echoed
            return False
        return res.get("status") == evidence_lib.STATUS and res.get("may_apply") is False
    return verifier


def _utc(epoch):
    import datetime as _dt
    return _dt.datetime.fromtimestamp(epoch, _dt.timezone.utc)


UAT_SCHEMA = "qa525-cut-uat-spec-v1"
_UAT_PATH = __import__("re").compile(r"/[A-Za-z0-9._~/-]{0,160}(\?[A-Za-z0-9._~=&-]{1,120})?\Z")


def load_uat_spec(raw, pin_sha256):
    """Pinned, canonical, GET-only UAT: ordered checks {target api|web, path, status, json_keys[]}.  The data written by
    UAT is NEVER part of this spec (no POST/PUT/DELETE exist in the checker); mutating UAT needs its own reviewed gate."""
    import json
    if type(raw) is not bytes or not 0 < len(raw) <= 16384 or hashlib.sha256(raw).hexdigest() != pin_sha256:
        raise Stop("CUT_UAT_SPEC_PIN_MISMATCH")
    try:
        spec = json.loads(raw.decode("ascii"))
    except (UnicodeError, ValueError):
        raise Stop("CUT_UAT_SPEC_INVALID") from None
    ok = (type(spec) is dict and set(spec) == {"schema", "checks"} and spec["schema"] == UAT_SCHEMA
          and raw == json.dumps(spec, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii") + b"\n"
          and type(spec["checks"]) is list and 1 <= len(spec["checks"]) <= 32
          and all(type(c) is dict and set(c) == {"target", "path", "status", "json_keys", "auth"}
                  and c["target"] in ("api", "web") and type(c["path"]) is str and _UAT_PATH.fullmatch(c["path"])
                  and type(c["status"]) is int and not isinstance(c["status"], bool) and 100 <= c["status"] <= 599
                  and type(c["auth"]) is bool
                  and type(c["json_keys"]) is list and len(c["json_keys"]) <= 16
                  and all(type(k) is str and _NAME.fullmatch(k) for k in c["json_keys"])
                  for c in spec["checks"]))
    if not ok:
        raise Stop("CUT_UAT_SPEC_INVALID")
    return spec


def read_uat_token(raw, now, min_ttl_s=1800):
    """Operator token from the root 0600 credential JSON; must outlive the UAT by `min_ttl_s`.  Never echoed."""
    import json
    try:
        cred = json.loads(raw.decode("ascii"))
        token, exp = cred["operator_token"], cred["exp"]
    except (UnicodeError, ValueError, KeyError, TypeError, AttributeError):
        raise Stop("CUT_UAT_CREDENTIAL_INVALID") from None
    if (type(token) is not str or not 20 <= len(token) <= 4096 or not token.isprintable() or " " in token
            or type(exp) is not int or isinstance(exp, bool) or exp < now + min_ttl_s):
        raise Stop("CUT_UAT_CREDENTIAL_INVALID")
    return token


def make_uat_checks(spec, io, token, ports):
    """Tuple of callables for the reviewed `make_uat` port.  `io.get(target, path, token_or_None)` -> (status, body).
    `target` is resolved to the CURRENT instance by the caller; the token is only handed to `io`."""
    import json

    def one(c):
        def check():
            status, body = io.get(c["target"], c["path"], token if c["auth"] else None)
            if status != c["status"]:
                return False
            if c["json_keys"]:
                try:
                    doc = json.loads(body.decode("utf-8"))
                except (UnicodeError, ValueError):
                    return False
                return type(doc) is dict and all(k in doc for k in c["json_keys"])
            return True
        return check
    return tuple(one(c) for c in spec["checks"])


class HostUatGet:
    """GET-only probe straight to the current API/WEB container IP (via HostFlightIO.inspect), pinned ports."""

    def __init__(self, flight_io, get=None):
        self.f, self.get_fn = flight_io, get or self._get

    @staticmethod
    def _get(ip, port, path, token):
        import http.client
        import ipaddress
        ipaddress.IPv4Address(ip)
        conn = http.client.HTTPConnection(ip, port, timeout=10)
        try:
            headers = {"Connection": "close"}
            if token is not None:
                headers["Authorization"] = "Bearer " + token
            conn.request("GET", path, headers=headers)
            resp = conn.getresponse()
            return resp.status, resp.read(1 << 18)
        finally:
            conn.close()

    def get(self, target, path, token):
        st = self.f.inspect(target)
        return self.get_fn(st["ip"], self.f.lay["ports"][target], path, token)


# ---- `--cut-rehearsal`: READ-ONLY rehearsal of the first two sequencer steps (preflight, verify_backup) ------------------
REHEARSAL_FLAG = "--cut-rehearsal"


def _rehearsal_parse(argv):
    """`--cut-rehearsal --pins-sha256 H --extra-sha256 H`, exact order, nothing else."""
    if len(argv) != 5 or argv[0] != REHEARSAL_FLAG or argv[1] != A0_PINS_FLAG or argv[3] != CUT_EXTRA_FLAG:
        raise Stop("REHEARSAL_ARGS_INVALID")
    if not all(_HEX64.fullmatch(argv[i]) for i in (2, 4)):
        raise Stop("REHEARSAL_ARGS_INVALID")
    return argv[2], argv[4]


def main_rehearsal(argv, deps=None):
    """Calls the reviewed `preflight` and `verify_backup` PORTS directly and prints only closed codes.  It never calls
    main_cut/run_cut/executor.run, takes no locks, spends no GO/nonce/authorization, writes no journal or file, builds no
    host collaborators (no layout, no UAT credential), and its docker runner is the closed read-only subset: `docker image
    inspect` and the history SELECT through `docker exec ... psql`.  It describes the CURRENT state only; it does not claim to
    reproduce a historical STOP."""
    import datetime as _dt
    d = deps or {}
    pins_sha, extra_sha = _rehearsal_parse(argv)
    uid = d.get("uid", os.geteuid())
    mods = load_libs(d.get("lib_dir", G6_LIB_DIR))
    rf = d.get("read_root_file", _read_root_file)
    pins_raw = rf(d.get("pins_path", CUT_PLAN_PATH + ".pins"), uid, 4096)
    if hashlib.sha256(pins_raw).hexdigest() != pins_sha:
        raise Stop("CUT_PINS_HASH_MISMATCH")
    import json
    pins = json.loads(pins_raw.decode("ascii"))
    plan_raw = rf(d.get("plan_path", CUT_PLAN_PATH), uid, 65536)
    grant = rf(d.get("grants_path", CUT_GRANTS_SCRIPT_PATH), uid, MAX_OUT)
    gate = rf(d.get("gate_path", CUT_GATE_SQL_PATH), uid, MAX_OUT)
    now = d.get("now", int(__import__("time").time()))
    spec, params = derive_cut(mods, plan_raw, pins, grant, gate, now, uid)
    extra = load_extra(rf(d.get("extra_path", CUT_EXTRA_PATH), uid, 16384), extra_sha)
    pt = mods["qa525-vnext-schema-cut-ports.py"]
    if set(PORT_SLOT) != set(pt.EVIDENCE):
        raise Stop("CUT_EVIDENCE_SLOTS_DRIFT")
    base = d.get("runner") or make_runner(build_allowlist(mods, spec, params))
    history_sql = pt.HISTORY_SQL

    def ro_runner(argv_, timeout, stdin=None):
        a = tuple(argv_)
        if not (len(a) > 3 and a[0] == DOCKER and (a[1:3] == ("image", "inspect")
                                                  or (a[1] == "exec" and "psql" in a and a[-1] == history_sql))):
            raise Stop("REHEARSAL_COMMAND_NOT_READ_ONLY")
        return base(a, timeout, stdin)
    clock = d.get("clock") or (lambda: _dt.datetime.now(_dt.timezone.utc))
    abort_path = d.get("abort_path", A0_ABORT)
    abort = lambda: os.path.lexists(abort_path)  # noqa: E731
    slot_paths = {slot: extra["evidence_paths"][real] for slot, real in PORT_SLOT.items()}
    slot_pins = {slot: extra["evidence_pins"][real] for slot, real in PORT_SLOT.items()}
    reader = make_evidence_reader_paths(slot_paths, pt.EVIDENCE, uid, rf)
    evlib = d.get("evidence_lib") or load_libs(d.get("lib_dir", G6_LIB_DIR), {G6_LIB: G6_PIN})[G6_LIB]
    verifier = make_evidence_verifier(evlib, extra["g6_expected"], clock, spec["expires_at"])
    ok = True
    for label, make in (("PREFLIGHT", lambda: pt.make_preflight(ro_runner, clock, abort, spec)),
                        ("VERIFY_BACKUP", lambda: pt.make_verify_backup(reader, verifier, clock, slot_pins,
                                                                         extra["archive_epoch"]))):
        try:
            res = make()()
            verdict = "PASS" if res in (None, True) else "STOP REHEARSAL_UNEXPECTED_RESULT"
        except Exception as exc:  # noqa: BLE001 - closed codes only, never host text
            verdict = "STOP " + _stop_text(exc)
        ok = ok and verdict == "PASS"
        sys.stdout.write("QA525_REHEARSAL_%s=%s\n" % (label, verdict))
    sys.stdout.write("QA525_CUT_REHEARSAL=%s\n" % ("DONE_ALL_PASS" if ok else "DONE_WITH_STOPS"))
    return 0 if ok else 1


def main(argv=None, deps=None):
    argv = sys.argv[1:] if argv is None else argv
    if argv and argv[0] == A0_FLAG:
        try:
            return main_a0(argv, deps)
        except Stop as exc:
            sys.stdout.write("QA525_MANUAL_CUT_A0=STOP %s\n" % exc)
            return 1
        except Exception:  # noqa: BLE001 - never a traceback, path or secret
            sys.stdout.write("QA525_MANUAL_CUT_A0=STOP A0_UNEXPECTED\n")
            return 1
    if argv and argv[0] == G6_FLAG:
        try:
            return main_g6(argv, deps)
        except Stop as exc:
            sys.stdout.write("QA525_MANUAL_CUT_G6=STOP %s\n" % exc)
            return 1
        except Exception:  # noqa: BLE001
            sys.stdout.write("QA525_MANUAL_CUT_G6=STOP CUT_G6_UNEXPECTED\n")
            return 1
    if argv and argv[0] == REHEARSAL_FLAG:
        try:
            return main_rehearsal(argv, deps)
        except Exception as exc:  # noqa: BLE001 - closed codes only
            sys.stdout.write("QA525_CUT_REHEARSAL=STOP %s\n" % _stop_text(exc))
            return 1
    if argv and argv[0] == CUT_FLAG:
        try:
            return main_cut(argv, deps)
        except Stop as exc:
            sys.stdout.write("QA525_MANUAL_CUT=STOP %s\n" % exc)
            return 1
        except Exception as exc:  # noqa: BLE001
            sys.stdout.write("QA525_MANUAL_CUT=STOP %s\n" % _stop_text(exc))
            return 1
    if argv == [EXECUTE_TOKEN]:
        sys.stdout.write("QA525_MANUAL_CUT=STOP CUT_EXECUTE_NOT_AUTHORISED_SKELETON\n")  # legacy token stays closed
        return 1
    return 2


if __name__ == "__main__":
    sys.exit(main())
