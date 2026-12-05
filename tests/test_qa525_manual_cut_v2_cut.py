"""Hermetic tests for cut driver v2, commit C: the `--cut` gate chain.  Real ssh-keygen with an EPHEMERAL key; the
sequencer itself is covered by test_qa525_manual_cut_driver (run_cut) and is stubbed here to prove ORDER and spending."""
import hashlib
import importlib.util
import io
import os
import pathlib
import sys
import tempfile
import time
import unittest
from contextlib import redirect_stdout

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import g6_go_support as gs  # noqa: E402
sp = importlib.util.spec_from_file_location("cutv2c", HERE.parent / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py")
cut = importlib.util.module_from_spec(sp)
sp.loader.exec_module(cut)
sp2 = importlib.util.spec_from_file_location("a0t2", HERE / "test_qa525_manual_cut_v2_a0.py")
a0t = importlib.util.module_from_spec(sp2)
sp2.loader.exec_module(a0t)
LIBDIR = str(HERE.parent / "scripts/qa")
CUT_NS = "qa525-go-cut-v1@pmgm"
AUTH = "c" * 64
DRIVER = "d" * 64


@unittest.skipUnless(gs.have_keygen(), "ssh-keygen required")
class CutGates(unittest.TestCase):
    def setUp(self):
        self.mods = cut.load_libs(LIBDIR)
        self.plan, self.raw, self.pins, self.grant, self.gate = a0t.fixtures(self.mods)
        self.pins_raw = __import__("json").dumps(self.pins, sort_keys=True).encode()
        self.files = {"pins": self.pins_raw, "plan": self.raw, "grants": self.grant, "gate": self.gate}
        self.now = int(time.time())
        self.spec, self.params = cut.derive_cut(self.mods, self.raw, self.pins, self.grant, self.gate, self.now)
        dgs = lambda c: "sha256:" + c * 64  # noqa: E731
        self.extra_raw = (__import__("json").dumps({
            "schema": cut.EXTRA_SCHEMA, "layout_sha256": "1" * 64, "uat_spec_sha256": "2" * 64,
            "evidence_pins": {n: dgs("3") for n in cut.EVIDENCE_NAMES},
            "evidence_paths": {n: "/var/lib/g6/%s.json" % n for n in cut.EVIDENCE_NAMES},
            "g6_expected": {"archive_sha256": dgs("4"), "offhost_sha256": dgs("4"), "restic_repo_id": "5" * 64,
                            "key_epoch": "6" * 32}, "archive_epoch": 1795000000},
            sort_keys=True, separators=(",", ":")) + "\n").encode()
        self.files["extra"] = self.extra_raw
        self.extra_sha = hashlib.sha256(self.extra_raw).hexdigest()
        _, self.op = cut.cut_operation(self.spec, self.params, self.pins["plan_sha256"], self.extra_sha)
        self.signer = gs.Signer(cut, namespace=CUT_NS)
        self.addCleanup(self.signer.close)
        self.signer.signers = self.signer.signers.replace(b"qa525-go-g6-v1@pmgm", CUT_NS.encode())
        self.t = tempfile.TemporaryDirectory()
        self.addCleanup(self.t.cleanup)
        self.root = os.path.join(os.path.realpath(self.t.name), "journal")
        os.mkdir(self.root, 0o700)
        self.locks = []
        for i in range(5):
            p = os.path.join(os.path.realpath(self.t.name), "lock%d" % i)
            open(p, "w").close()
            os.chmod(p, 0o600)
            self.locks.append(p)
        self.runs = []
        self.a0 = {"overall": "A0_PASS_READ_ONLY_EVIDENCE"}
        orig_a0, orig_run = cut.a0_report, cut.run_cut
        cut.a0_report = lambda *a, **k: self.a0
        cut.run_cut = self.fake_run_cut
        self.addCleanup(setattr, cut, "a0_report", orig_a0)
        self.addCleanup(setattr, cut, "run_cut", orig_run)
        self.result = {"phases": ("RESERVED", "UAT_PASS")}

    def fake_run_cut(self, mods, plane, root, uid, now, nonce, authorization, spec, params, collab):
        self.runs.append((nonce, authorization))
        if isinstance(self.result, Exception):
            raise self.result
        return self.result

    def deps(self, **kw):
        d = {"uid": os.geteuid(), "lib_dir": LIBDIR, "driver_sha256": DRIVER, "now": self.now,
             "read_root_file": self.rf, "pins_path": "pins", "plan_path": "plan",
             "grants_path": "grants", "gate_path": "gate", "extra_path": "extra", "go_cfg": self.signer.cfg(signers=self.signer.signers),
             "go_dir": self.signer.dir, "root": self.root, "lock_paths": self.locks,
             "collab_factory": lambda mods, spec, params: {}}
        d.update(kw)
        return d

    def rf(self, p, uid, mx, mode=0o600):
        if p not in self.files:
            raise cut.Stop("CUT_FILE_UNREADABLE")
        return self.files[p]

    def go(self, **k):
        return self.signer.go("cut", k.pop("op", self.op), k.pop("driver", DRIVER), self.now, **k)

    def argv(self, go, auth=AUTH, pins=None):
        pins = pins or hashlib.sha256(self.pins_raw).hexdigest()
        return ["--cut", "--authorization-sha256", auth, "--pins-sha256", pins, "--extra-sha256", self.extra_sha,
                "--go", go[0], "--go-sig", go[1]]

    def invoke(self, argv, deps):
        out = io.StringIO()
        with redirect_stdout(out):
            rc = cut.main(argv, deps)
        return rc, out.getvalue()

    def spent(self):
        return sorted(os.listdir(self.root))

    def test_valid_chain_runs_once_and_spends_authorization_and_prints_pass(self):
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual((rc, out), (0, cut.CUT_RESULT_OK + "\n"))
        self.assertEqual(len(self.runs), 1)
        nonce, auth = self.runs[0]
        self.assertRegex(nonce, r"^[a-f0-9]{64}$")
        self.assertEqual(auth["plan_sha256"], self.pins["plan_sha256"])
        self.assertIn("auth-" + AUTH + ".spent", self.spent())

    def test_same_authorization_cannot_run_twice(self):
        self.invoke(self.argv(self.go()), self.deps())
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual(rc, 1)
        self.assertIn("CUT_G6_AUTHORIZATION_SPENT", out)
        self.assertEqual(len(self.runs), 1)

    def test_a0_not_pass_stops_before_go_lock_or_marker(self):
        self.a0 = {"overall": "A0_STOP"}
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP CUT_A0_NOT_PASS\n"))
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_go_defects_stop_before_anything_is_spent(self):
        cases = {"CUT_G6_GO_MISMATCH": [self.go(op="1" * 64), self.go(driver="2" * 64), self.signer.go(
                    "init", self.op, DRIVER, self.now)],
                 "CUT_G6_GO_EXPIRED": [self.go(ttl=0)],
                 "CUT_G6_GO_TTL_EXCEEDED": [self.go(ttl=901)],
                 "CUT_G6_GO_SIGNATURE_INVALID": [self.go(namespace="qa525-go-g6-v1@pmgm"),
                                                 self.go(key=self.signer.other_key())]}
        for code, gos in cases.items():
            for g in gos:
                rc, out = self.invoke(self.argv(g), self.deps())
                self.assertEqual(rc, 1, code)
                self.assertIn(code, out)
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_missing_host_collaborators_stops_without_spending(self):
        d = self.deps()
        d.pop("collab_factory")
        rc, out = self.invoke(self.argv(self.go()), d)
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP CUT_FILE_UNREADABLE\n"))  # default wiring: layout absent
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_extra_pin_and_shape_are_enforced(self):
        d = self.deps()
        argv = self.argv(self.go())
        argv[6] = "e" * 64
        rc, out = self.invoke(argv, d)
        self.assertIn("CUT_EXTRA_PIN_MISMATCH", out)
        for bad in (self.extra_raw.replace(b"qa525-cut-extra-v2", b"x"), self.extra_raw.rstrip(b"\n")):
            with self.assertRaises(cut.Stop):
                cut.load_extra(bad, hashlib.sha256(bad).hexdigest())
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_bad_pins_hash_and_bad_args_stop_first(self):
        rc, out = self.invoke(self.argv(self.go(), pins="e" * 64), self.deps())
        self.assertIn("CUT_PINS_HASH_MISMATCH", out)
        for argv in (["--cut"], ["--cut", "--authorization-sha256", "zz", "--pins-sha256", "a" * 64, "--go", "x",
                                 "--go-sig", "y"], self.argv(self.go()) + ["extra"]):
            rc, out = self.invoke(argv, self.deps())
            self.assertIn("CUT_ARGS_INVALID", out)
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_busy_lock_stops_before_marker(self):
        import fcntl
        fd = os.open(self.locks[2], os.O_RDONLY)
        self.addCleanup(os.close, fd)
        fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertIn("CUT_LOCK_BUSY_OR_MISSING", out)
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_sequencer_failure_prints_fixed_stop_code_only(self):
        self.result = cut.Stop("SCHEMA_EXEC_PREFLIGHT_FAILED")
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP SCHEMA_EXEC_PREFLIGHT_FAILED\n"))
        self.result = RuntimeError("secret host text /root/x")
        rc, out = self.invoke(self.argv(self.go(), auth="f" * 64), self.deps())
        self.assertEqual(out, "QA525_MANUAL_CUT=STOP CUT_UNEXPECTED\n")

    def test_regression_20261204_journal_ambiguity_prints_closed_diag(self):
        """Real cut 2026-12-04: STOP SCHEMA_EXEC_JOURNAL_AMBIGUOUS with no cause.  The journal wrapper now attaches a
        closed diagnostic (type + fixed code / errno + phase) that is printed; host text never leaks."""
        Foreign = type("Stop", (Exception,), {})
        stop = Foreign("SCHEMA_EXEC_JOURNAL_AMBIGUOUS")
        stop.journal_diag = "PermissionError:errno 13@RESERVED"
        self.result = stop
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP SCHEMA_EXEC_JOURNAL_AMBIGUOUS "
                                        "JOURNAL_DIAG=PermissionError:errno 13@RESERVED\n"))
        for i, bad in enumerate(("PermissionError:/root/secret@RESERVED", "x" * 200, "Stop:lower@RESERVED", 7)):
            stop = Foreign("SCHEMA_EXEC_JOURNAL_AMBIGUOUS")
            stop.journal_diag = bad
            self.result = stop
            rc, out = self.invoke(self.argv(self.go(), auth=("%x" % (i + 3)) * 64), self.deps())
            self.assertEqual(out, "QA525_MANUAL_CUT=STOP SCHEMA_EXEC_JOURNAL_AMBIGUOUS\n")

    def test_regression_20261204_32_hex_nonce_stops_before_anything_is_spent(self):
        """The journal store only accepts 64-hex nonces; a 32-hex cut GO must STOP before the marker or nonce is spent."""
        rc, out = self.invoke(self.argv(self.go(nonce="c" * 32)), self.deps())
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP CUT_GO_NONCE_NOT_64_HEX\n"))
        self.assertEqual((self.runs, self.spent()), ([], []))

    def test_journal_diag_is_closed(self):
        self.assertEqual(cut.journal_diag(PermissionError(13, "denied /root/x")), "PermissionError:errno 13")
        self.assertEqual(cut.journal_diag(cut.Stop("JOURNAL_STORE_PARENT_UNSAFE")), "Stop:JOURNAL_STORE_PARENT_UNSAFE")
        self.assertEqual(cut.journal_diag(ValueError("secret /root/x")), "ValueError:-")
        self.assertEqual(cut.journal_diag(type("Bad Name", (Exception,), {})("X")), "Exception:-")

    def test_library_stop_class_is_reported_by_its_fixed_code(self):
        """Regression (2026-12-04 CUT_UNEXPECTED): the pinned libraries define their OWN `Stop` class, so isinstance(exc,
        cut.Stop) missed SCHEMA_EXEC_* codes and the real cause was hidden.  A foreign class named Stop with a closed
        UPPER_SNAKE code is reported; host text, lowercase, long or other class names stay CUT_UNEXPECTED."""
        Foreign = type("Stop", (Exception,), {})
        self.assertIsNot(Foreign, cut.Stop)
        self.result = Foreign("SCHEMA_EXEC_PREFLIGHT_FAILED")
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP SCHEMA_EXEC_PREFLIGHT_FAILED\n"))
        for i, bad in enumerate((Foreign("secret host text /root/x"), Foreign("lower_case"), Foreign("A" * 90),
                                 Foreign(""), type("Other", (Exception,), {})("SCHEMA_EXEC_PREFLIGHT_FAILED"))):
            self.result = bad
            rc, out = self.invoke(self.argv(self.go(), auth=("%x" % (i + 1)) * 64), self.deps())
            self.assertEqual(out, "QA525_MANUAL_CUT=STOP CUT_UNEXPECTED\n", repr(bad))

    # ---- --cut-rehearsal: read-only rehearsal of preflight + verify_backup ---------------------------------------------
    def rehearsal_argv(self):
        return ["--cut-rehearsal", "--pins-sha256", hashlib.sha256(self.pins_raw).hexdigest(), "--extra-sha256", self.extra_sha]

    def fake_docker(self, history_ok=True, images_ok=True):
        pt = self.mods["qa525-vnext-schema-cut-ports.py"]
        self.recorded = []
        spec, ids = self.spec, self.params["baseline_history_ids"]

        def run(argv, timeout, stdin=None):
            argv = tuple(argv)
            self.recorded.append(argv)
            if argv[1:3] == ("image", "inspect"):
                image = argv[-1]
                if not images_ok:
                    return 1, b""
                if image == spec["migrator_image_id"]:
                    return 0, (image + "\n").encode()
                for svc, iid in spec["images"].items():
                    if image == iid:
                        return 0, (spec["revisions"][svc] + "\n").encode()
                return 1, b""
            if argv[1] == "exec" and argv[-1] == pt.HISTORY_SQL:
                return (0, ("\n".join(ids) + "\n").encode()) if history_ok else (1, b"")
            raise AssertionError("mutating or unexpected docker argv: %r" % (argv,))
        return run

    def test_rehearsal_reports_closed_codes_and_is_strictly_read_only(self):
        before = (self.spent(), sorted(os.listdir(self.t.name)))
        rc, out = self.invoke(self.rehearsal_argv(), self.deps(runner=self.fake_docker(), evidence_lib=object()))
        self.assertEqual(rc, 1)
        self.assertEqual(out, "QA525_REHEARSAL_PREFLIGHT=PASS\nQA525_REHEARSAL_VERIFY_BACKUP=STOP CUT_FILE_UNREADABLE\n"
                              "QA525_CUT_REHEARSAL=DONE_WITH_STOPS\n")
        pt = self.mods["qa525-vnext-schema-cut-ports.py"]
        for argv in self.recorded:  # only `docker image inspect` and the history SELECT; never stop/exec of anything else
            self.assertTrue(argv[1:3] == ("image", "inspect") or (argv[1] == "exec" and argv[-1] == pt.HISTORY_SQL), argv)
        # no GO/nonce/authorization spent, no journal, no files, no sequencer
        self.assertEqual((self.runs, self.spent(), sorted(os.listdir(self.t.name))), ([], before[0], before[1]))

    def test_rehearsal_names_the_failing_port_without_host_text(self):
        rc, out = self.invoke(self.rehearsal_argv(), self.deps(runner=self.fake_docker(images_ok=False), evidence_lib=object()))
        self.assertEqual(rc, 1)
        self.assertIn("QA525_REHEARSAL_PREFLIGHT=STOP SCHEMA_PORT_MIGRATOR_IMAGE_MISSING\n", out)
        rc, out = self.invoke(self.rehearsal_argv(), self.deps(runner=self.fake_docker(history_ok=False), evidence_lib=object()))
        self.assertIn("QA525_REHEARSAL_PREFLIGHT=STOP SCHEMA_PORT_HISTORY_UNREADABLE\n", out)
        self.assertEqual(self.runs, [])

    def test_rehearsal_refuses_any_non_read_only_docker_command_and_bad_args(self):
        def evil(argv, timeout, stdin=None):  # the guard must refuse before this is ever reached for `stop`
            raise AssertionError("guard let a mutating command through: %r" % (argv,))
        pt = self.mods["qa525-vnext-schema-cut-ports.py"]
        orig = pt.make_preflight

        def sneaky(runner, clock, abort, spec, b7_inspect=None):
            def pre():
                runner((cut.DOCKER, "stop", "--time", "30", spec["api_container_id"]), 5, None)
            return pre
        pt.make_preflight = sneaky
        self.addCleanup(setattr, pt, "make_preflight", orig)
        orig_ll = cut.load_libs
        cut.load_libs = lambda *a, **k: self.mods  # same module objects, so the patched port is the one the driver calls
        self.addCleanup(setattr, cut, "load_libs", orig_ll)
        rc, out = self.invoke(self.rehearsal_argv(), self.deps(runner=evil, evidence_lib=object()))
        self.assertIn("QA525_REHEARSAL_PREFLIGHT=STOP REHEARSAL_COMMAND_NOT_READ_ONLY\n", out)
        for argv in (["--cut-rehearsal"], ["--cut-rehearsal", "--pins-sha256", "zz", "--extra-sha256", "a" * 64],
                     self.rehearsal_argv() + ["x"]):
            rc, out = self.invoke(argv, self.deps(runner=self.fake_docker(), evidence_lib=object()))
            self.assertEqual((rc, out), (1, "QA525_CUT_REHEARSAL=STOP REHEARSAL_ARGS_INVALID\n"))

    def test_non_pass_phase_is_not_reported_as_pass(self):
        self.result = {"phases": ("RESERVED", "APP_APPLIED")}
        rc, out = self.invoke(self.argv(self.go()), self.deps())
        self.assertEqual((rc, out), (1, "QA525_MANUAL_CUT=STOP UAT_NOT_PASS\n"))

    def test_operation_hash_changes_with_every_bound_pin(self):
        base = self.op
        for key, val in (("migrator_image_id", "sha256:" + "9" * 64), ("api_container_id", "8" * 64),
                         ("baseline_sha256", "sha256:" + "7" * 64)):
            spec = dict(self.spec, **{key: val})
            self.assertNotEqual(cut.cut_operation(spec, self.params, self.pins["plan_sha256"])[1], base)
        params = dict(self.params, postgate_sha256="sha256:" + "6" * 64)
        self.assertNotEqual(cut.cut_operation(self.spec, params, self.pins["plan_sha256"])[1], base)
        self.assertNotEqual(cut.cut_operation(self.spec, self.params, "sha256:" + "5" * 64)[1], base)

    def test_production_cut_signers_match_the_pinned_ops_fingerprint(self):
        self.assertEqual(cut._g6_signers_fingerprint(cut.CUT_OPS_ALLOWED_SIGNERS), cut.G6_OPS_FINGERPRINT)
        self.assertEqual(cut._g6_signers_fingerprint(cut.G6_OPS_ALLOWED_SIGNERS), cut.G6_OPS_FINGERPRINT)

    def test_legacy_execute_token_and_no_args_stay_closed(self):
        rc, out = self.invoke([cut.EXECUTE_TOKEN], None)
        self.assertEqual(rc, 1)
        self.assertIn("NOT_AUTHORISED", out)
        self.assertEqual(cut.main([]), 2)


if __name__ == "__main__":
    unittest.main()


class RunCutJournalDiag(unittest.TestCase):
    """run_cut wraps the journal store: a store failure masked by the pinned executor still yields a closed diag."""

    def test_store_failure_is_attached_as_closed_diag(self):
        import types
        Foreign = type("Stop", (Exception,), {})

        def run(journal, plane, steps):
            try:
                journal("RESERVED")
            except Exception:  # the pinned executor masks the cause exactly like this
                raise Foreign("SCHEMA_EXEC_JOURNAL_AMBIGUOUS") from None

        def append(*a, **k):
            raise PermissionError(13, "denied /root/secret")
        mods = {"qa525-vnext-go-nonce-journal.py": types.SimpleNamespace(consume=lambda *a, **k: None),
                "qa525-vnext-schema-cut-journal-store.py": types.SimpleNamespace(append=append),
                "qa525-vnext-schema-cut-journal-contract.py": object(),
                "qa525-vnext-schema-cut-executor.py": types.SimpleNamespace(run=run)}
        saved = (cut.make_runner, cut.build_allowlist, cut.build_steps, cut._require_plane)
        cut.make_runner = cut.build_allowlist = cut.build_steps = lambda *a, **k: None
        cut._require_plane = lambda plane: None
        try:
            auth = {"plan_sha256": "a" * 64, "driver_sha256": "b" * 64, "policy_sha256": "c" * 64,
                    "admission_sha256": "d" * 64}
            with self.assertRaises(Foreign) as ctx:
                cut.run_cut(mods, None, "/nonexistent", 0, 0, "n" * 32, auth, {}, {}, {})
        finally:
            cut.make_runner, cut.build_allowlist, cut.build_steps, cut._require_plane = saved
        self.assertEqual(ctx.exception.journal_diag, "PermissionError:errno 13@RESERVED")
        self.assertEqual(cut._stop_text(ctx.exception),
                         "SCHEMA_EXEC_JOURNAL_AMBIGUOUS JOURNAL_DIAG=PermissionError:errno 13@RESERVED")
