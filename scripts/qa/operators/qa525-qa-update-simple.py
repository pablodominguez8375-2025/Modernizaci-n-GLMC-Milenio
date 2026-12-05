#!/usr/bin/env python3
"""QA525 simplified QA updater (Issue #1010): ONE gate, ONE script, ONE report.  QA only, never main or production.

Lessons of the real cut of 2026-12-04 (claude/qa525-lecciones-corte-simplificado-para-actualizador-auto-20261204.md):
~20 gates (signed GO with a 900 s window, nonce journal, a literal per step) cost more than the cut itself, and three
latent defects (stopped API not found, own-domain DNS, 32-hex GO nonce vs 64-hex journal) were only found on the host.

What this script keeps from the reviewed driver (loaded by EXACT sha256, never edited here):
  * derive + A0 read-only evidence (must PASS) + host collaborators from pinned data (G6 evidence, layout, UAT spec)
  * the five legacy locks for the whole run and the reviewed executor phases RESERVED..UAT_PASS / terminal classes
  * one literal Sponsor authorization = one attempt (O_EXCL marker spent before any effect, never re-opened)
What it drops:
  * the signed GO + nonce journal store: replaced by an append-only file `simple-<nonce>.log` (root 0600, O_EXCL create,
    O_APPEND, fsync per phase) whose lines are the SAME canonical events of the reviewed journal contract (hash chain).

Commands (stdout = one closed line; never host text, paths or secrets):
  --check  --driver-sha256 D --pins-sha256 P --extra-sha256 E                    read-only: driver+libs+A0+collaborators
  --run    --driver-sha256 D --pins-sha256 P --extra-sha256 E --authorization-sha256 A   the cut, exactly once
  --verify --driver-sha256 D --pins-sha256 P --extra-sha256 E                    read-only: images, health, version, UAT
A STOP of --run is never retried: the state is read with --verify (and, if needed, restored from the G6 backup).

TRUST BOUNDARY (explicit, review of #1101): this script is run DIRECTLY by the Sponsor as root on the QA host, after an
installer whose sha256 is published and checked.  Its root of trust is that installation, not a signature:
  * the driver is accepted only if its bytes equal DRIVER_SHA256 (a constant fixed at build time and re-checked by a
    test against the driver source); --driver-sha256 must repeat that constant, it never chooses the code;
  * pins/plan/extra/SQL are root 0600 files whose hashes the Sponsor pastes from the reviewed gate text;
  * --authorization-sha256 is the hash of the literal "Autorizo" text of that gate.  The O_EXCL marker proves single
    use only; it is NOT a cryptographic proof of who authorised.  A separate operator (not the Sponsor at the console)
    must keep the signed GO of the manual-cut driver instead of this script.
"""
import hashlib
import importlib.util
import os
import re
import secrets
import stat
import sys

DRIVER_NAME = "qa525-manual-cut-e5c40d3a-v5.py"
DRIVER_SHA256 = "4c04f9ebe255f8ba3e5aaabc886b30108f48cf1b33d2f9614858083b780fd6d8"  # = sha256 of qa525-manual-cut-e5c40d3a-v2.py (test-enforced)
DRIVER_DIR = "/opt/centenario/qa525-manual-cut-e5c40d3a"  # same base as the v4 driver; pinned libs stay in ./lib
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
OUT = "QA525_QA_UPDATE"
COMMANDS = ("--check", "--run", "--verify")
FLAGS = ("--driver-sha256", "--pins-sha256", "--extra-sha256", "--authorization-sha256")
MAX_EVENT = 1024


class Stop(Exception):
    """Fixed UPPER_SNAKE code only."""


def parse(argv):
    if not argv or argv[0] not in COMMANDS or len(argv) % 2 != 1:
        raise Stop("UPDATE_ARGS_INVALID")
    cmd, opts = argv[0], {}
    for flag, value in zip(argv[1::2], argv[2::2]):
        if flag not in FLAGS or flag in opts or HEX64.fullmatch(value) is None:
            raise Stop("UPDATE_ARGS_INVALID")
        opts[flag] = value
    need = set(FLAGS[:3]) | ({"--authorization-sha256"} if cmd == "--run" else set())
    if set(opts) != need:
        raise Stop("UPDATE_ARGS_INVALID")
    return cmd, opts


def load_driver(path, sha256):
    """Exec the reviewed driver from its EXACT bytes (fd read, regular root file, no group/other write)."""
    try:
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        raise Stop("UPDATE_DRIVER_UNREADABLE") from None
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_mode & 0o022 or st.st_size > (1 << 21):
            raise Stop("UPDATE_DRIVER_UNSAFE")
        data = b""
        while len(data) < st.st_size:
            chunk = os.read(fd, st.st_size - len(data))
            if not chunk:
                break
            data += chunk
    finally:
        os.close(fd)
    if hashlib.sha256(data).hexdigest() != sha256:
        raise Stop("UPDATE_DRIVER_HASH_MISMATCH")
    spec = importlib.util.spec_from_loader("qa525_update_driver", loader=None)
    mod = importlib.util.module_from_spec(spec)
    mod.__file__ = path
    exec(compile(data, path, "exec"), mod.__dict__)  # noqa: S102 - exact reviewed bytes, hash checked above
    return mod


class SimpleJournal:
    """Append-only `simple-<nonce>.log`: each line is the reviewed contract's canonical event (prev_sha256 chain).
    The file is created O_EXCL (a fresh nonce per run), every phase is written whole and fsynced before the executor
    continues; nothing is ever rewritten, truncated or deleted.  A failure raises; the executor turns it into STOP."""

    def __init__(self, root, contract, plan_sha256, authorization_sha256, uid, nonce=None):
        self.contract, self.uid = contract, uid
        self.nonce = nonce or secrets.token_hex(32)
        if contract.NONCE.fullmatch(self.nonce) is None:
            raise Stop("UPDATE_JOURNAL_NONCE_INVALID")
        self.binding = {"nonce": self.nonce, "go_sha256": "sha256:" + authorization_sha256,
                        "plan_sha256": plan_sha256 if plan_sha256.startswith("sha256:") else "sha256:" + plan_sha256}
        self.root, self.name, self.events, self.fd = root, "simple-%s.log" % self.nonce, [], None

    def _open(self):
        dfd = os.open(self.root, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC)
        try:
            st = os.fstat(dfd)
            if st.st_uid != self.uid or stat.S_IMODE(st.st_mode) != 0o700:
                raise Stop("UPDATE_JOURNAL_ROOT_UNSAFE")
            self.fd = os.open(self.name, os.O_RDWR | os.O_CREAT | os.O_EXCL | os.O_APPEND | os.O_NOFOLLOW
                              | os.O_CLOEXEC, 0o600, dir_fd=dfd)
            os.fsync(dfd)
        finally:
            os.close(dfd)

    def __call__(self, phase):
        decision = self.contract.next_event(self.events, self.binding, phase)
        raw = decision["event"]
        if type(raw) is not bytes or not 0 < len(raw) <= MAX_EVENT:
            raise Stop("UPDATE_JOURNAL_EVENT_INVALID")
        if self.fd is None:
            self._open()
        view = memoryview(raw)
        start = sum(len(e) for e in self.events)
        while view:
            n = os.write(self.fd, view)
            if type(n) is not int or n <= 0:
                raise Stop("UPDATE_JOURNAL_WRITE_NO_PROGRESS")
            view = view[n:]
        os.fsync(self.fd)
        st = os.fstat(self.fd)  # readback: the file must be exactly the chain written so far, nothing more or less
        if (not stat.S_ISREG(st.st_mode) or st.st_uid != self.uid or st.st_nlink != 1
                or stat.S_IMODE(st.st_mode) != 0o600 or st.st_size != start + len(raw)
                or os.pread(self.fd, len(raw) + 1, start) != raw):
            raise Stop("UPDATE_JOURNAL_READBACK_MISMATCH")
        self.events.append(raw)
        return {"phase": phase, "event_sha256": decision["event_sha256"],
                "failure_class_if_interrupted": decision["failure_class_if_interrupted"], "may_apply": False}

    def close(self):
        if self.fd is not None:
            os.close(self.fd)
            self.fd = None


def read_journal(root, contract, uid):
    """Read-only reduction of the newest simple journal with the REVIEWED contract.  Returns a closed code:
    JOURNAL_NONE | JOURNAL_<LAST_PHASE> (complete chain) | JOURNAL_TAIL_PARTIAL | JOURNAL_INVALID | JOURNAL_AMBIGUOUS."""
    try:
        dfd = os.open(root, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        return "JOURNAL_ROOT_UNREADABLE"
    try:
        names = [n for n in os.listdir(dfd) if re.fullmatch(r"simple-[0-9a-f]{64}\.log", n)]
        if not names:
            return "JOURNAL_NONE"
        newest = sorted(names, key=lambda n: os.stat(n, dir_fd=dfd, follow_symlinks=False).st_mtime_ns)[-1]
        fd = os.open(newest, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=dfd)
        try:
            st = os.fstat(fd)
            if (not stat.S_ISREG(st.st_mode) or st.st_uid != uid or st.st_nlink != 1
                    or stat.S_IMODE(st.st_mode) != 0o600 or st.st_size > 16 * MAX_EVENT):
                return "JOURNAL_INVALID"
            data = os.pread(fd, st.st_size + 1, 0)
        finally:
            os.close(fd)
    finally:
        os.close(dfd)
    if not data:
        return "JOURNAL_EMPTY"
    lines = data.splitlines(keepends=True)
    if not lines[-1].endswith(b"\n"):
        return "JOURNAL_TAIL_PARTIAL"  # a write was interrupted: state after the last COMPLETE phase is unknown
    import json
    try:
        first = json.loads(lines[0].decode("ascii"))
        binding = {k: first[k] for k in ("nonce", "go_sha256", "plan_sha256")}
        if "simple-%s.log" % binding["nonce"] != newest:
            return "JOURNAL_INVALID"
        contract.next_event(lines[:-1], binding, json.loads(lines[-1].decode("ascii"))["phase"])
    except contract.Stop:
        return "JOURNAL_INVALID"
    except (ValueError, UnicodeError, KeyError, TypeError):
        return "JOURNAL_INVALID"
    return "JOURNAL_" + json.loads(lines[-1].decode("ascii"))["phase"]


def _prepare(drv, opts, d):
    """Everything BEFORE the first effect, shared by the three commands (all read-only)."""
    import json
    uid = d.get("uid", os.geteuid())
    mods = d.get("mods") or drv.load_libs(d.get("lib_dir", drv.G6_LIB_DIR))
    rf = d.get("read_root_file", drv._read_root_file)
    pins_raw = rf(d.get("pins_path", drv.CUT_PLAN_PATH + ".pins"), uid, 4096)
    if hashlib.sha256(pins_raw).hexdigest() != opts["--pins-sha256"]:
        raise Stop("UPDATE_PINS_HASH_MISMATCH")
    pins = json.loads(pins_raw.decode("ascii"))
    plan_raw = rf(d.get("plan_path", drv.CUT_PLAN_PATH), uid, 65536)
    grant = rf(d.get("grants_path", drv.CUT_GRANTS_SCRIPT_PATH), uid, drv.MAX_OUT)
    gate = rf(d.get("gate_path", drv.CUT_GATE_SQL_PATH), uid, drv.MAX_OUT)
    now = d.get("now", int(__import__("time").time()))
    spec, params = drv.derive_cut(mods, plan_raw, pins, grant, gate, now, uid)
    extra = drv.load_extra(rf(d.get("extra_path", drv.CUT_EXTRA_PATH), uid, 16384), opts["--extra-sha256"])
    return {"uid": uid, "mods": mods, "pins": pins, "spec": spec, "params": params, "now": now, "extra": extra}


def check(drv, opts, d):
    ctx = _prepare(drv, opts, d)
    rep = drv.a0_report(d.get("run") or drv._a0_run, ctx["mods"], ctx["spec"], ctx["params"], opts["--driver-sha256"],
                        uid=ctx["uid"], fs=d.get("fs"))
    if rep["overall"] != "A0_PASS_READ_ONLY_EVIDENCE":
        raise Stop("UPDATE_A0_NOT_PASS")
    factory = d.get("collab_factory")
    collab = factory(ctx["mods"], ctx["spec"], ctx["params"]) if factory else drv.host_collab(
        ctx["mods"], ctx["spec"], ctx["params"], d, ctx["uid"], ctx["now"], ctx["extra"])
    return ctx, collab


def run(drv, opts, d):
    ctx, collab = check(drv, opts, d)
    mods, root = ctx["mods"], d.get("root", drv.G6_JOURNAL_ROOT)
    ex = mods["qa525-vnext-schema-cut-executor.py"]
    contract = mods["qa525-vnext-schema-cut-journal-contract.py"]
    steps = drv.build_steps(mods, drv.make_runner(drv.build_allowlist(mods, ctx["spec"], ctx["params"])),
                            ctx["spec"], ctx["params"], collab)
    journal = SimpleJournal(root, contract, ctx["pins"]["plan_sha256"], opts["--authorization-sha256"], ctx["uid"],
                            d.get("nonce"))
    diag = []

    def write(phase):
        try:
            return journal(phase)
        except Exception as error:  # noqa: BLE001 - closed code kept, re-raised unchanged (the executor masks it)
            if not diag:
                diag.append("%s@%s" % (drv.journal_diag(error), phase))
            raise
    with drv.Plane(d.get("lock_paths", drv.LOCKS)) as plane:
        drv._require_plane(plane)
        drv._spend_authorization(root, opts["--authorization-sha256"], ctx["uid"])  # one literal = one attempt
        try:
            result = ex.run(write, plane, steps)
        except Exception as stop:  # noqa: BLE001
            if diag:
                try:
                    stop.journal_diag = diag[0]
                except AttributeError:
                    pass
            stop.journal_name = journal.name
            raise
        finally:
            journal.close()
    phases = tuple(result.get("phases", ())) if type(result) is dict else ()
    if phases[-1:] != ("UAT_PASS",):
        raise Stop("UPDATE_UAT_NOT_PASS")
    return journal.name


def verify(drv, opts, d):
    """Read-only state after a run (PASS or STOP): never recreates, migrates or writes anything."""
    ctx = _prepare(drv, opts, d)
    rf = d.get("read_root_file", drv._read_root_file)
    lay = drv.load_layout(rf(d.get("layout_path", drv.CUT_LAYOUT_PATH), ctx["uid"], 16384), ctx["extra"]["layout_sha256"])
    io = d.get("flight_io") or drv.HostFlightIO(lay, ctx["spec"])
    failed = []
    for service, port, path in (("api", 8080, "/health/ready"), ("web", 80, "/health/web")):
        st = io.inspect(service)
        if not (type(st) is dict and st.get("image") == ctx["spec"]["images"][service] and st.get("state") == "running"
                and st.get("restarting") is False and st.get("restarts") == 0):
            failed.append(service.upper() + "_INSTANCE")
            continue
        if io.http(st["ip"], port, path)[0] != 200:
            failed.append(service.upper() + "_HEALTH")
    if io.public_version() != drv.SOURCE_SHA:
        failed.append("WEB_VERSION")
    contract = ctx["mods"]["qa525-vnext-schema-cut-journal-contract.py"]
    journal = read_journal(d.get("root", drv.G6_JOURNAL_ROOT), contract, ctx["uid"])
    if journal not in ("JOURNAL_UAT_PASS", "JOURNAL_NONE"):
        failed.append(journal)
    if not failed:
        uat_spec = drv.load_uat_spec(rf(d.get("uat_spec_path", drv.CUT_UAT_SPEC_PATH), ctx["uid"], 16384),
                                     ctx["extra"]["uat_spec_sha256"])
        token = drv.read_uat_token(rf(d.get("uat_cred_path", drv.A0_UAT), ctx["uid"], 8192), ctx["now"], 60)
        uat = d.get("uat_io") or drv.HostUatGet(io)
        if not all(c() is True for c in drv.make_uat_checks(uat_spec, uat, token, lay["ports"])):
            failed.append("UAT")
    return failed


def _code(exc, drv):
    if isinstance(exc, Stop):
        return str(exc)
    text = drv._stop_text(exc) if drv is not None else "UPDATE_UNEXPECTED"
    name = getattr(exc, "journal_name", None)
    if type(name) is str and re.fullmatch(r"simple-[0-9a-f]{64}\.log", name):
        text += " JOURNAL=" + name
    return text


def main(argv=None, deps=None):
    d = deps or {}
    argv = sys.argv[1:] if argv is None else argv
    drv = None
    try:
        cmd, opts = parse(argv)
        if "driver" not in d and opts["--driver-sha256"] != DRIVER_SHA256:
            raise Stop("UPDATE_DRIVER_NOT_THE_BUILT_ONE")  # the argument repeats the constant; it never selects code
        drv = d.get("driver") or load_driver(d.get("driver_path", os.path.join(DRIVER_DIR, DRIVER_NAME)), DRIVER_SHA256)
        if cmd == "--check":
            check(drv, opts, d)
            sys.stdout.write(OUT + "_CHECK=PASS\n")
        elif cmd == "--run":
            name = run(drv, opts, d)
            sys.stdout.write("%s=PASS UAT_PASS JOURNAL=%s\n" % (OUT, name))
        else:
            failed = verify(drv, opts, d)
            sys.stdout.write(OUT + "_VERIFY=" + ("PASS\n" if not failed else "STOP " + ",".join(failed) + "\n"))
            return 0 if not failed else 1
        return 0
    except Exception as exc:  # noqa: BLE001 - closed codes only
        sys.stdout.write("%s%s=STOP %s\n" % (OUT, {"--check": "_CHECK", "--verify": "_VERIFY"}.get(
            argv[0] if argv else "", ""), _code(exc, drv)))
        return 1


if __name__ == "__main__":
    sys.exit(main())
