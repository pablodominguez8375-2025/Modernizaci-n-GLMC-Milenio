"""Cut GO builder (off-host) and read-only op-sha helper: byte-identical to what `--cut` demands; no writes; fixed STOP codes."""
import hashlib
import importlib.util
import io
import os
import pathlib
import shlex
import sys
import tempfile
import time
import unittest
from contextlib import redirect_stdout

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import test_qa525_manual_cut_v2_cut as ct  # noqa: E402
cut = ct.cut


def _load(name, rel):
    sp = importlib.util.spec_from_file_location(name, HERE.parent / rel)
    m = importlib.util.module_from_spec(sp)
    sp.loader.exec_module(m)
    return m


gb = _load("cutgb", "scripts/qa/operators/qa525-cut-go-build.py")
oh = _load("cutoh", "scripts/qa/operators/qa525-cut-v2-op-sha-ro.py")
OP, DRV = hashlib.sha256(b"o").hexdigest(), hashlib.sha256(b"d").hexdigest()


class Builder(unittest.TestCase):
    def test_bytes_parse_with_the_driver_and_constants_match(self):
        data = gb.build(OP, DRV, 1000, ttl=900, nonce="a" * 64)
        go = cut.g6_go_parse(data)
        self.assertEqual((go["command"], go["expires_at"]), (cut.CUT_COMMAND, 1900))
        self.assertEqual(cut.g6_go_canonical(go), data)
        self.assertEqual(gb.NAMESPACE, cut.CUT_GO_NAMESPACE)
        self.assertEqual(gb.TTL_MAX, cut.G6_GO_TTL_MAX)

    def test_invalid_inputs_refused(self):
        for kw in ({"op_sha256": "x"}, {"driver_sha256": DRV.upper()}, {"ttl": 901}, {"ttl": 0}, {"ttl": True},
                   {"nonce": "a" * 31}, {"nonce": "a" * 32}, {"nonce": "a" * 63}, {"now": True}):
            args = dict(op_sha256=OP, driver_sha256=DRV, now=1000, ttl=600)
            args.update(kw)
            with self.assertRaises(gb.BuildError):
                gb.build(**args)

    def test_regression_20261204_default_nonce_is_accepted_by_the_real_journal_store(self):
        """Root cause of the 2026-12-04 SCHEMA_EXEC_JOURNAL_AMBIGUOUS: the builder's default nonce was token_hex(16)
        (32 hex) and the pinned journal store/contract only accept 64 hex (SCHEMA_STORE_NONCE_INVALID at RESERVED)."""
        import importlib.util as iu
        lib = pathlib.Path(__file__).resolve().parents[1] / "scripts" / "qa"
        for name in ("qa525-vnext-schema-cut-journal-store.py", "qa525-vnext-schema-cut-journal-contract.py"):
            spec = iu.spec_from_file_location("x" + name.replace("-", "_")[:-3], lib / name)
            mod = iu.module_from_spec(spec)
            spec.loader.exec_module(mod)
            for _ in range(5):
                nonce = cut.g6_go_parse(gb.build(OP, DRV, 1000))["nonce"]
                self.assertIsNotNone(mod.NONCE.fullmatch(nonce), name)
            self.assertIsNone(mod.NONCE.fullmatch("a" * 32), name)

    def test_sign_command_quotes_output_path_as_one_absolute_argument(self):
        with tempfile.TemporaryDirectory() as t:
            out = os.path.join(t, "go ;$(touch pwned)'\\n.json")
            argv = ["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out]
            buf = io.StringIO()
            with redirect_stdout(buf):
                self.assertEqual(gb.main(argv), 0)
            line = next(x for x in buf.getvalue().splitlines() if x.startswith("QA525_CUT_GO_SIGN="))
            command = line.split("=", 1)[1]
            self.assertEqual(shlex.split(command), ["ssh-keygen", "-Y", "sign", "-f", "<OPS_KEY>",
                                                   "-n", gb.NAMESPACE, os.path.abspath(out)])
            self.assertTrue(os.path.exists(out))

    def test_never_overwrites(self):
        with tempfile.TemporaryDirectory() as t:
            out = os.path.join(t, "go.json")
            argv = ["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out]
            with redirect_stdout(io.StringIO()):
                self.assertEqual(gb.main(argv), 0)
            self.assertEqual(oct(os.stat(out).st_mode & 0o777), "0o600")
            with self.assertRaises(FileExistsError):
                gb.main(argv)


class BuilderWrites(unittest.TestCase):
    def setUp(self):
        self.real = gb._os_write
        self.addCleanup(setattr, gb, "_os_write", self.real)

    def test_zero_progress_leaves_nothing_and_reports_fixed_stop(self):
        gb._os_write = lambda fd, data: 0
        with tempfile.TemporaryDirectory() as t:
            out = os.path.join(t, "go.json")
            buf = io.StringIO()
            with redirect_stdout(buf):
                rc = gb.main(["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out])
            self.assertEqual((rc, buf.getvalue()), (1, "QA525_CUT_GO=STOP GO_WRITE_FAILED\n"))
            self.assertEqual(os.listdir(t), [])

    def test_short_writes_are_completed_by_the_loop(self):
        gb._os_write = lambda fd, data: self.real(fd, bytes(data)[:3])
        with tempfile.TemporaryDirectory() as t:
            out = os.path.join(t, "go.json")
            with redirect_stdout(io.StringIO()):
                self.assertEqual(gb.main(["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out]), 0)
            go = cut.g6_go_parse(open(out, "rb").read())
            self.assertEqual(go["op_sha256"], OP)

    def test_close_and_directory_failures_leave_no_go_at_the_final_path(self):
        real_close, real_fsync, real_open = gb._os_close, gb._os_fsync, os.open
        args = ["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000"]
        self.addCleanup(setattr, gb, "_os_close", real_close)
        self.addCleanup(setattr, gb, "_os_fsync", real_fsync)

        def bad_close(fd):
            real_close(fd)
            raise OSError("close failed")
        calls = {"n": 0}

        def second_fsync_fails(fd):  # 1st = file, 2nd = directory
            calls["n"] += 1
            if calls["n"] == 2:
                raise OSError("dir fsync failed")
            real_fsync(fd)

        def dir_open_fails(path, flags, *a, **k):
            if flags & getattr(os, "O_DIRECTORY", 0):
                raise OSError("dir open failed")
            return real_open(path, flags, *a, **k)
        cases = [("close", lambda: setattr(gb, "_os_close", bad_close)),
                 ("dir-fsync", lambda: setattr(gb, "_os_fsync", second_fsync_fails)),
                 ("dir-open", lambda: setattr(os, "open", dir_open_fails))]
        for name, arm in cases:
            with self.subTest(name), tempfile.TemporaryDirectory() as t:
                out = os.path.join(t, "go.json")
                calls["n"] = 0
                gb._os_close, gb._os_fsync = real_close, real_fsync
                arm()
                try:
                    buf = io.StringIO()
                    with redirect_stdout(buf):
                        rc = gb.main(args + ["--out", out])
                finally:
                    os.open = real_open
                if name == "dir-open":  # the cleanup cannot reopen the directory either: removed, but not proven durable
                    self.assertEqual(rc, 1)
                    self.assertTrue(buf.getvalue().startswith("QA525_CUT_GO=STOP GO_WRITE_FAILED_REMOVAL_NOT_DURABLE path="))
                else:
                    self.assertEqual((rc, buf.getvalue()), (1, "QA525_CUT_GO=STOP GO_WRITE_FAILED\n"))
                self.assertEqual(os.listdir(t), [])

    def test_unlink_failure_is_reported_as_possible_residue_after_each_stage(self):
        real = dict(w=gb._os_write, c=gb._os_close, f=gb._os_fsync, u=gb._os_unlink)
        for k, n in (("w", "_os_write"), ("c", "_os_close"), ("f", "_os_fsync"), ("u", "_os_unlink")):
            self.addCleanup(setattr, gb, n, real[k])

        def bad_unlink(path):
            raise OSError("unlink failed")
        calls = {"n": 0}

        def fsync_nth(nth):
            def f(fd):
                calls["n"] += 1
                if calls["n"] == nth:
                    raise OSError("fsync failed")
                real["f"](fd)
            return f

        def bad_close(fd):
            real["c"](fd)
            raise OSError("close failed")
        stages = [("write", "_os_write", lambda fd, d: 0), ("file-fsync", "_os_fsync", fsync_nth(1)),
                  ("close", "_os_close", bad_close), ("dir-fsync", "_os_fsync", fsync_nth(2))]
        for name, attr, fn in stages:
            with self.subTest(name), tempfile.TemporaryDirectory() as t:
                out = os.path.join(t, "go.json")
                calls["n"] = 0
                gb._os_write, gb._os_close, gb._os_fsync = real["w"], real["c"], real["f"]
                setattr(gb, attr, fn)
                gb._os_unlink = bad_unlink
                buf = io.StringIO()
                with redirect_stdout(buf):
                    rc = gb.main(["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out])
                self.assertEqual(rc, 1)
                self.assertTrue(buf.getvalue().startswith("QA525_CUT_GO=STOP GO_WRITE_FAILED_RESIDUE_POSSIBLE path=" + out))
                self.assertNotIn(OP, buf.getvalue())
                self.assertTrue(os.path.lexists(out))  # state reported honestly; contents never printed

    def test_interrupted_cleanup_and_non_durable_removal_are_reported(self):
        real = dict(f=gb._os_fsync, u=gb._os_unlink)
        self.addCleanup(setattr, gb, "_os_fsync", real["f"])
        self.addCleanup(setattr, gb, "_os_unlink", real["u"])
        args = ["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000"]

        def interrupt(path):
            raise KeyboardInterrupt()
        calls = {"n": 0}

        def fsync_fails_from_1(fd):  # file fsync fails (first failure) and so does the directory fsync after the unlink
            calls["n"] += 1
            raise OSError("fsync failed")

        def dir_fsync_after_unlink_fails(fd):
            calls["n"] += 1
            if calls["n"] == 1:
                raise OSError("file fsync failed")
            raise OSError("dir fsync after unlink failed")
        cases = [("interrupt-in-unlink", "_os_unlink", interrupt, "GO_WRITE_FAILED_RESIDUE_POSSIBLE", True),
                 ("unlink-ok-dir-fsync-fails", "_os_fsync", dir_fsync_after_unlink_fails, "GO_WRITE_FAILED_REMOVAL_NOT_DURABLE", False)]
        for name, attr, fn, code, residue in cases:
            with self.subTest(name), tempfile.TemporaryDirectory() as t:
                out = os.path.join(t, "go.json")
                calls["n"] = 0
                gb._os_fsync, gb._os_unlink = real["f"], real["u"]
                if attr == "_os_unlink":
                    gb._os_fsync = lambda fd: (_ for _ in ()).throw(OSError("fsync failed"))
                setattr(gb, attr, fn)
                buf = io.StringIO()
                with redirect_stdout(buf):
                    rc = gb.main(args + ["--out", out])
                self.assertEqual(rc, 1)
                self.assertTrue(buf.getvalue().startswith("QA525_CUT_GO=STOP %s path=%s" % (code, out)), buf.getvalue())
                self.assertNotIn(OP, buf.getvalue())
                self.assertEqual(os.path.lexists(out), residue)

    def test_failure_after_write_removes_the_partial_file_but_never_an_existing_one(self):
        with tempfile.TemporaryDirectory() as t:
            out = os.path.join(t, "go.json")
            real_fsync = os.fsync
            os.fsync = lambda fd: (_ for _ in ()).throw(OSError("fsync"))
            try:
                with redirect_stdout(io.StringIO()):
                    self.assertEqual(gb.main(["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out]), 1)
            finally:
                os.fsync = real_fsync
            self.assertEqual(os.listdir(t), [])
            open(out, "w").write("keep")
            with self.assertRaises(FileExistsError):
                gb.main(["--op-sha256", OP, "--driver-sha256", DRV, "--host-epoch", "1000", "--out", out])
            self.assertEqual(open(out).read(), "keep")


class OpSha(ct.CutGates):
    """Reuses the cut fixtures (plan, pins, grants, gate SQL, extra) and the driver's own functions."""

    def run_helper(self, **kw):
        ns = dict(vars(cut))
        paths = {"pins": "pins", "plan": "plan", "grants": "grants", "gate": "gate", "extra": "extra", "lib_dir": ct.LIBDIR}
        argv = [oh.DRIVER_PATH, DRV, "--pins-sha256", hashlib.sha256(self.pins_raw).hexdigest()]
        argv = kw.pop("argv", argv)
        out = io.StringIO()
        with redirect_stdout(out):
            rc = oh.main(argv, {"ns": ns, "uid": 0, "now": self.now, "rf": self.rf, "paths": paths, **kw})
        return rc, out.getvalue()

    def test_op_sha_equals_the_one_the_cut_checks(self):
        rc, out = self.run_helper()
        self.assertEqual(rc, 0, out)
        self.assertIn("OPSHA_OP_SHA256=%s\n" % self.op, out)
        self.assertIn("OPSHA_EXTRA_SHA256=%s\n" % self.extra_sha, out)
        self.assertIn("OPSHA_PLAN_SHA256=%s\n" % self.pins["plan_sha256"], out)
        self.assertTrue(out.endswith("QA525_CUT_OPSHA=PASS\n"))

    def test_output_has_no_file_content(self):
        rc, out = self.run_helper()
        for blob in (self.raw, self.grant, self.gate, self.extra_raw):
            self.assertNotIn(blob[:40].decode("ascii", "replace"), out)

    def test_go_built_from_helper_passes_the_driver_check(self):
        _, out = self.run_helper()
        op = [l.split("=", 1)[1] for l in out.splitlines() if l.startswith("OPSHA_OP_SHA256=")][0]
        go = gb.build(op, DRV, self.now, ttl=600, nonce="b" * 64)
        self.assertEqual(cut.g6_go_parse(go)["op_sha256"], self.op)

    def test_stops_are_fixed_codes(self):
        for argv in ([], [oh.DRIVER_PATH, DRV, "--pins-sha256", "x"], ["/tmp/x", DRV, "--pins-sha256", "a" * 64]):
            rc, out = self.run_helper(argv=argv)
            self.assertEqual((rc, out), (1, "QA525_CUT_OPSHA=STOP OPSHA_ARGS_INVALID\n"))
        rc, out = self.run_helper(argv=[oh.DRIVER_PATH, DRV, "--pins-sha256", "a" * 64])
        self.assertEqual((rc, out), (1, "QA525_CUT_OPSHA=STOP OPSHA_PINS_HASH_MISMATCH\n"))
        rc, out = self.run_helper(uid=1000)
        self.assertEqual((rc, out), (1, "QA525_CUT_OPSHA=STOP OPSHA_NOT_ROOT\n"))
        self.files["extra"] = self.extra_raw + b"x"
        rc, out = self.run_helper()
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("QA525_CUT_OPSHA=STOP "), out)

    def test_both_installed_driver_names_are_accepted_and_nothing_else(self):
        self.assertEqual([os.path.basename(p) for p in oh.DRIVER_PATHS],
                         ["qa525-manual-cut-e5c40d3a-v2.py", "qa525-manual-cut-e5c40d3a-v3.py"])
        for p in oh.DRIVER_PATHS:
            rc, out = self.run_helper(argv=[p, DRV, "--pins-sha256", hashlib.sha256(self.pins_raw).hexdigest()])
            self.assertEqual(rc, 0, out)
        rc, out = self.run_helper(argv=[oh.DRIVER_DIR + "other.py", DRV, "--pins-sha256", "a" * 64])
        self.assertEqual((rc, out), (1, "QA525_CUT_OPSHA=STOP OPSHA_ARGS_INVALID\n"))

    def test_driver_hash_mismatch_and_no_write(self):
        with tempfile.TemporaryDirectory() as t:
            p = os.path.join(t, "d.py")
            open(p, "w").write("X=1\n")
            with self.assertRaises(oh.Stop):
                oh.load_driver(p, DRV)
            ns = oh.load_driver(p, hashlib.sha256(b"X=1\n").hexdigest())
            self.assertEqual(ns["X"], 1)
            self.assertEqual(ns["__name__"], "qa525_cut_driver_lib")
            self.assertEqual(os.listdir(t), ["d.py"])


if __name__ == "__main__":
    unittest.main()
