"""Hermetic tests of the simplified QA updater (one gate): args, exact-bytes driver load, the append-only journal with the
REAL reviewed contract, run order (A0 -> collaborators -> locks -> authorization spent -> executor), closed STOP codes and
the read-only verifier.  No host, docker or network."""
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import tempfile
import types
import unittest
from contextlib import redirect_stdout

QA = pathlib.Path(__file__).resolve().parents[1] / "scripts" / "qa"


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


up = load("qa525_update_simple", QA / "operators" / "qa525-qa-update-simple.py")
contract = load("qa525_contract_for_simple", QA / "qa525-vnext-schema-cut-journal-contract.py")
H = "ab" * 32
AUTH = "cd" * 32
PHASES = contract.STEPS


class LibStop(Exception):
    pass


LibStop.__name__ = "Stop"


class FakePlane:
    def __init__(self, log):
        self.log = log

    def __enter__(self):
        self.log.append("locks")
        return self

    def __exit__(self, *a):
        self.log.append("unlock")


def fake_driver(log, root, executor):
    def spend(r, a, uid):
        path = os.path.join(r, "auth-" + a + ".spent")
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        os.close(fd)
        log.append("spent")

    def journal_diag(error):
        errno = getattr(error, "errno", None)
        return "%s:%s" % (type(error).__name__, "errno %d" % errno if type(errno) is int else "-")

    def stop_text(exc):
        text = str(exc) if type(exc).__name__ == "Stop" else "CUT_UNEXPECTED"
        diag = getattr(exc, "journal_diag", None)
        return text + (" JOURNAL_DIAG=" + diag if type(diag) is str else "")
    mods = {"qa525-vnext-schema-cut-executor.py": types.SimpleNamespace(run=executor),
            "qa525-vnext-schema-cut-journal-contract.py": contract}
    return types.SimpleNamespace(
        G6_LIB_DIR="/x", CUT_PLAN_PATH="/plan", CUT_GRANTS_SCRIPT_PATH="/g", CUT_GATE_SQL_PATH="/s", CUT_EXTRA_PATH="/e",
        CUT_LAYOUT_PATH="/l", CUT_UAT_SPEC_PATH="/u", A0_UAT="/t", MAX_OUT=1 << 20, G6_JOURNAL_ROOT=root, LOCKS=(),
        SOURCE_SHA="1" * 40,
        load_libs=lambda d: mods, _read_root_file=None,
        derive_cut=lambda *a: (log.append("derive") or ({"images": {"api": "img-api", "web": "img-web"}}, {})),
        load_extra=lambda raw, sha: {"layout_sha256": H, "uat_spec_sha256": H},
        a0_report=lambda *a, **k: (log.append("a0") or {"overall": log_a0[0]}),
        _a0_run=None, host_collab=None,
        build_steps=lambda *a: (log.append("steps") or ()), make_runner=lambda x: None, build_allowlist=lambda *a: None,
        Plane=lambda paths: FakePlane(log), _require_plane=lambda p: None, _spend_authorization=spend,
        journal_diag=journal_diag, _stop_text=stop_text,
        load_layout=lambda raw, sha: {"ports": {"api": 8080, "web": 80}},
        load_uat_spec=lambda raw, sha: {"checks": []}, read_uat_token=lambda raw, now, ttl: "tok",
        make_uat_checks=lambda spec, io_, tok, ports: (lambda: log_uat[0],), HostUatGet=lambda f: None)


log_a0 = ["A0_PASS_READ_ONLY_EVIDENCE"]
log_uat = [True]


class Base(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = os.path.join(self.tmp.name, "journal")
        os.mkdir(self.root, 0o700)
        self.log = []
        log_a0[0], log_uat[0] = "A0_PASS_READ_ONLY_EVIDENCE", True
        self.pins = json.dumps({"plan_sha256": "sha256:" + H}).encode()

    def rf(self, path, uid, mx, mode=0o600):
        return {"/plan.pins": self.pins}.get(path, b"{}")

    def deps(self, executor, **kw):
        d = {"driver": fake_driver(self.log, self.root, executor), "uid": os.geteuid(), "read_root_file": self.rf,
             "collab_factory": lambda m, s, p: (self.log.append("collab") or {}), "now": 1000, "root": self.root}
        d.update(kw)
        return d

    def argv(self, cmd="--run", auth=AUTH):
        a = [cmd, "--driver-sha256", H, "--pins-sha256", hashlib.sha256(self.pins).hexdigest(), "--extra-sha256", H]
        return a + (["--authorization-sha256", auth] if cmd == "--run" else [])

    def invoke(self, argv, deps):
        out = io.StringIO()
        with redirect_stdout(out):
            rc = up.main(argv, deps)
        return rc, out.getvalue()


def full_executor(journal, plane, steps):
    for phase in PHASES:
        journal(phase)
    return {"phases": PHASES}


class Args(unittest.TestCase):
    def test_closed_argv(self):
        for bad in ([], ["--run"], ["--cut"], ["--check", "--driver-sha256", "x" * 64],
                    ["--check", "--driver-sha256", H, "--pins-sha256", H],
                    ["--check", "--driver-sha256", H, "--pins-sha256", H, "--extra-sha256", H,
                     "--authorization-sha256", H],
                    ["--run", "--driver-sha256", H, "--pins-sha256", H, "--extra-sha256", H],
                    ["--check", "--driver-sha256", H, "--driver-sha256", H, "--extra-sha256", H]):
            with self.assertRaises(up.Stop):
                up.parse(bad)
        self.assertEqual(up.parse(["--check", "--driver-sha256", H, "--pins-sha256", H, "--extra-sha256", H])[0],
                         "--check")

    def test_driver_loaded_only_from_exact_bytes(self):
        with tempfile.TemporaryDirectory() as t:
            p = os.path.join(t, "drv.py")
            with open(p, "wb") as fh:
                fh.write(b"X = 7\n")
            os.chmod(p, 0o644)
            self.assertEqual(up.load_driver(p, hashlib.sha256(b"X = 7\n").hexdigest()).X, 7)
            with self.assertRaises(up.Stop) as c:
                up.load_driver(p, H)
            self.assertEqual(str(c.exception), "UPDATE_DRIVER_HASH_MISMATCH")
            os.chmod(p, 0o666)
            with self.assertRaises(up.Stop) as c:
                up.load_driver(p, hashlib.sha256(b"X = 7\n").hexdigest())
            self.assertEqual(str(c.exception), "UPDATE_DRIVER_UNSAFE")


class Journal(Base):
    def test_file_is_the_reviewed_contract_chain_and_append_only(self):
        j = up.SimpleJournal(self.root, contract, "sha256:" + H, AUTH, os.geteuid())
        for phase in PHASES:
            rec = j(phase)
            self.assertEqual(rec["phase"], phase)
        j.close()
        path = os.path.join(self.root, j.name)
        self.assertEqual(oct(os.stat(path).st_mode & 0o777), "0o600")
        lines = open(path, "rb").read().splitlines(keepends=True)
        self.assertEqual([json.loads(x)["phase"] for x in lines], list(PHASES))
        with self.assertRaises(contract.Stop):  # the reviewed reducer accepts the file as a complete, terminal chain
            contract.next_event(lines, j.binding, "UAT_STOP")

    def test_illegal_order_and_unsafe_root_raise(self):
        j = up.SimpleJournal(self.root, contract, "sha256:" + H, AUTH, os.geteuid())
        with self.assertRaises(contract.Stop):
            j("BACKUP_VERIFIED")
        self.assertEqual(os.listdir(self.root), [])  # nothing created before a legal first phase
        os.chmod(self.root, 0o755)
        with self.assertRaises(up.Stop):
            up.SimpleJournal(self.root, contract, "sha256:" + H, AUTH, os.geteuid())("RESERVED")
        with self.assertRaises(up.Stop):
            up.SimpleJournal(self.root, contract, H, AUTH, os.geteuid(), nonce="a" * 32)


class Run(Base):
    def test_pass_order_and_single_report_line(self):
        rc, out = self.invoke(self.argv(), self.deps(full_executor))
        self.assertEqual(rc, 0)
        self.assertRegex(out, r"^QA525_QA_UPDATE=PASS UAT_PASS JOURNAL=simple-[0-9a-f]{64}\.log\n$")
        self.assertEqual(self.log, ["derive", "a0", "collab", "steps", "locks", "spent", "unlock"])

    def test_same_authorization_is_one_attempt(self):
        self.invoke(self.argv(), self.deps(full_executor))
        rc, out = self.invoke(self.argv(), self.deps(full_executor))
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("QA525_QA_UPDATE=STOP "))

    def test_a0_not_pass_stops_before_locks_or_spending(self):
        log_a0[0] = "A0_STOP"
        rc, out = self.invoke(self.argv(), self.deps(full_executor))
        self.assertEqual((rc, out), (1, "QA525_QA_UPDATE=STOP UPDATE_A0_NOT_PASS\n"))
        self.assertNotIn("spent", self.log)
        self.assertEqual(sorted(os.listdir(self.root)), [])

    def test_executor_stop_prints_closed_code_journal_and_diag(self):
        def executor(journal, plane, steps):
            journal("RESERVED")
            try:
                journal("SCHEMA_104")  # illegal order -> the contract raises -> executor masks it
            except Exception:
                raise LibStop("SCHEMA_EXEC_JOURNAL_AMBIGUOUS") from None
        rc, out = self.invoke(self.argv(), self.deps(executor))
        self.assertEqual(rc, 1)
        self.assertRegex(out, r"^QA525_QA_UPDATE=STOP SCHEMA_EXEC_JOURNAL_AMBIGUOUS JOURNAL_DIAG=Stop:-@SCHEMA_104 "
                              r"JOURNAL=simple-[0-9a-f]{64}\.log\n$")

    def test_host_text_never_leaks(self):
        def executor(journal, plane, steps):
            raise RuntimeError("secret /root/x")
        rc, out = self.invoke(self.argv(), self.deps(executor))
        self.assertEqual(rc, 1)
        self.assertNotIn("secret", out)
        self.assertTrue(out.startswith("QA525_QA_UPDATE=STOP CUT_UNEXPECTED"))

    def test_uat_not_pass_is_stop(self):
        rc, out = self.invoke(self.argv(), self.deps(lambda j, p, s: (j("RESERVED"), {"phases": ("RESERVED",)})[1]))
        self.assertEqual((rc, out), (1, "QA525_QA_UPDATE=STOP UPDATE_UAT_NOT_PASS\n"))

    def test_check_is_read_only(self):
        rc, out = self.invoke(self.argv("--check"), self.deps(full_executor))
        self.assertEqual((rc, out), (0, "QA525_QA_UPDATE_CHECK=PASS\n"))
        self.assertEqual(self.log, ["derive", "a0", "collab"])
        self.assertEqual(os.listdir(self.root), [])


class FakeIO:
    def __init__(self, **over):
        self.st = {s: {"image": "img-" + s, "state": "running", "restarting": False, "restarts": 0, "ip": "10.0.0.2"}
                   for s in ("api", "web")}
        self.code, self.version = 200, "1" * 40
        self.__dict__.update(over)

    def inspect(self, s):
        return self.st[s]

    def http(self, ip, port, path):
        return self.code, b""

    def public_version(self):
        return self.version


class Verify(Base):
    def test_pass_and_each_failure_is_named(self):
        rc, out = self.invoke(self.argv("--verify"), self.deps(full_executor, flight_io=FakeIO()))
        self.assertEqual((rc, out), (0, "QA525_QA_UPDATE_VERIFY=PASS\n"))
        bad = FakeIO(version="2" * 40)
        bad.st["api"] = dict(bad.st["api"], restarts=1)
        rc, out = self.invoke(self.argv("--verify"), self.deps(full_executor, flight_io=bad))
        self.assertEqual((rc, out), (1, "QA525_QA_UPDATE_VERIFY=STOP API_INSTANCE,WEB_VERSION\n"))
        log_uat[0] = False
        rc, out = self.invoke(self.argv("--verify"), self.deps(full_executor, flight_io=FakeIO()))
        self.assertEqual((rc, out), (1, "QA525_QA_UPDATE_VERIFY=STOP UAT\n"))
        self.assertNotIn("spent", self.log)



class RealDriverSurface(unittest.TestCase):
    def test_every_driver_symbol_used_exists_in_the_reviewed_driver(self):
        import re
        src = (QA / "operators" / "qa525-qa-update-simple.py").read_text()
        used = set(re.findall(r"\bdrv\.([A-Za-z_][A-Za-z0-9_]*)", src))
        drv = load("qa525_driver_surface", QA / "operators" / "qa525-manual-cut-e5c40d3a-v2.py")
        self.assertEqual(sorted(n for n in used if not hasattr(drv, n)), [])
        self.assertIsNotNone(contract.NONCE.fullmatch(up.SimpleJournal("/", contract, H, AUTH, 0).nonce))



class Review1101(Base):
    """Findings of the static review of #1101 (7430662012)."""

    def test_driver_hash_is_a_build_constant_not_an_argument(self):
        src = (QA / "operators" / "qa525-manual-cut-e5c40d3a-v2.py").read_bytes()
        self.assertEqual(up.DRIVER_SHA256, hashlib.sha256(src).hexdigest())
        d = self.deps(full_executor)
        del d["driver"]
        rc, out = self.invoke(self.argv("--check"), d)  # H != DRIVER_SHA256
        self.assertEqual((rc, out), (1, "QA525_QA_UPDATE_CHECK=STOP UPDATE_DRIVER_NOT_THE_BUILT_ONE\n"))

    def test_zero_progress_write_stops_instead_of_looping(self):
        j = up.SimpleJournal(self.root, contract, "sha256:" + H, AUTH, os.geteuid())
        real = os.write
        up.os.write = lambda fd, data: 0
        try:
            with self.assertRaises(up.Stop) as c:
                j("RESERVED")
        finally:
            up.os.write = real
            j.close()
        self.assertEqual(str(c.exception), "UPDATE_JOURNAL_WRITE_NO_PROGRESS")

    def test_readback_detects_foreign_bytes(self):
        j = up.SimpleJournal(self.root, contract, "sha256:" + H, AUTH, os.geteuid())
        j("RESERVED")
        with open(os.path.join(self.root, j.name), "ab") as fh:
            fh.write(b"x")
        with self.assertRaises(up.Stop) as c:
            j("BACKUP_VERIFIED")
        j.close()
        self.assertEqual(str(c.exception), "UPDATE_JOURNAL_READBACK_MISMATCH")

    def test_verify_reduces_the_journal_with_the_reviewed_contract(self):
        R = lambda: up.read_journal(self.root, contract, os.geteuid())  # noqa: E731
        self.assertEqual(R(), "JOURNAL_NONE")
        j = up.SimpleJournal(self.root, contract, "sha256:" + H, AUTH, os.geteuid())
        for phase in PHASES[:5]:
            j(phase)
        j.close()
        path = os.path.join(self.root, j.name)
        self.assertEqual(R(), "JOURNAL_SCHEMA_104")
        data = open(path, "rb").read()
        with open(path, "wb") as fh:  # crash mid-write: partial tail
            fh.write(data[:-7])
        self.assertEqual(R(), "JOURNAL_TAIL_PARTIAL")
        lines = data.splitlines(keepends=True)
        with open(path, "wb") as fh:  # chain break: a phase removed
            fh.write(b"".join(lines[:2] + lines[3:]))
        self.assertEqual(R(), "JOURNAL_INVALID")
        with open(path, "wb") as fh:
            fh.write(data)
        rc, out = self.invoke(self.argv("--verify"), self.deps(full_executor, flight_io=FakeIO()))
        self.assertEqual((rc, out), (1, "QA525_QA_UPDATE_VERIFY=STOP JOURNAL_SCHEMA_104\n"))


if __name__ == "__main__":
    unittest.main()
