"""Hermetic tests for manual cut driver v2, commit A: derive_cut + read-only --a0 (no docker, no host, no root)."""
import hashlib
import importlib.util
import json
import os
import pathlib
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
SRC = ROOT / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py"
sp = importlib.util.spec_from_file_location("cutv2", SRC)
cut = importlib.util.module_from_spec(sp)
sp.loader.exec_module(cut)
LIBDIR = str(ROOT / "scripts/qa")
dg = lambda b: "sha256:" + hashlib.sha256(b).hexdigest()  # noqa: E731


def fixtures(mods):
    cp = mods["qa525-vnext-schema-cut-plan.py"]
    hist = sorted(["20260101%06d_M%d" % (i, i) for i in range(99)] + [cp.PREVIOUS])
    grant, gate = b"echo grants\n", b"SELECT 1;\n"
    plan = {"schema": "qa525-schema-cut-plan-v1", "host": "glmdch", "environment": "QA_SYNTHETIC",
            "app_source_sha": cut.SOURCE_SHA, "app_archive_sha256": dg(b"arch"),
            "migrator_image_digest": dg(b"mig"), "api_image_id": dg(b"api"), "web_image_id": dg(b"web"),
            "api_container_id": "a" * 64, "history_ids": hist, "pending_ids": list(cp.REQUIRED),
            "grant_script_sha256": dg(grant), "postgate_sha256": dg(gate)}
    raw = (json.dumps(plan, sort_keys=True, separators=(",", ":")) + "\n").encode()
    pins = {k: plan[k] for k in ("app_archive_sha256", "app_source_sha", "api_image_id", "grant_script_sha256",
                                 "migrator_image_digest", "postgate_sha256", "web_image_id")}
    pins["baseline_history_sha256"] = dg("\n".join(hist).encode())
    pins["plan_sha256"] = dg(raw)
    return plan, raw, pins, grant, gate


class V2(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.mods = cut.load_libs(LIBDIR)
        cls.plan, cls.raw, cls.pins, cls.grant, cls.gate = fixtures(cls.mods)

    def test_derive_builds_valid_spec_and_params(self):
        spec, params = cut.derive_cut(self.mods, self.raw, self.pins, self.grant, self.gate, 1000)
        self.assertEqual(spec["expires_at"], 1000 + cut.CUT_SPEC_TTL_S)
        self.assertEqual(spec["images"], {"api": self.plan["api_image_id"], "web": self.plan["web_image_id"]})
        self.assertEqual(params["baseline_history_ids"], self.plan["history_ids"])
        self.assertEqual(spec["baseline_sha256"], self.pins["baseline_history_sha256"])
        # the closed allowlist builds from the derived values
        self.assertTrue(cut.build_allowlist(self.mods, spec, params))

    def test_wrong_pin_or_tampered_plan_stops(self):
        bad = dict(self.pins, plan_sha256=dg(b"x"))
        with self.assertRaises(cut.Stop):
            cut.derive_cut(self.mods, self.raw, bad, self.grant, self.gate, 1)
        with self.assertRaises(cut.Stop):
            cut.derive_cut(self.mods, self.raw + b" ", self.pins, self.grant, self.gate, 1)
        with self.assertRaises(cut.Stop):
            cut.derive_cut(self.mods, self.raw, self.pins, b"other\n", self.gate, 1)
        with self.assertRaises(cut.Stop):
            cut.derive_cut(self.mods, self.raw, {"plan_sha256": "x"}, self.grant, self.gate, 1)

    def test_other_source_sha_stops(self):
        plan = dict(self.plan, app_source_sha="1" * 40)
        raw = (json.dumps(plan, sort_keys=True, separators=(",", ":")) + "\n").encode()
        pins = dict(self.pins, app_source_sha="1" * 40, plan_sha256=dg(raw))
        with self.assertRaises(cut.Stop):
            cut.derive_cut(self.mods, raw, pins, self.grant, self.gate, 1)


class A0(unittest.TestCase):
    def setUp(self):
        self.mods = cut.load_libs(LIBDIR)
        self.plan, self.raw, self.pins, self.grant, self.gate = fixtures(self.mods)
        self.pins_raw = json.dumps(self.pins, sort_keys=True).encode()
        self.files = {"pins": self.pins_raw, "plan": self.raw, "grants": self.grant, "gate": self.gate}
        self.out = []

        class W:
            def write(s, t):
                self.out.append(t)
        self.w = W()
        self.t = tempfile.TemporaryDirectory()
        self.addCleanup(self.t.cleanup)

    def deps(self, **kw):
        paths = {"pins_path": "pins", "plan_path": "plan", "grants_path": "grants", "gate_path": "gate"}
        d = {"uid": 0, "lib_dir": LIBDIR, "driver_sha256": "a" * 64, "now": 1000,
             "read_root_file": lambda p, uid, mx, mode=0o600: self.files[p],
             "run": lambda argv: (0, b""), **paths}
        d.update(kw)
        return d

    def go(self, argv, deps):
        import sys
        old, sys.stdout = sys.stdout, self.w
        try:
            return cut.main(argv, deps)
        finally:
            sys.stdout = old

    def test_main_no_args_and_execute_token_never_run(self):
        self.assertEqual(cut.main([]), 2)
        self.assertEqual(self.go([cut.EXECUTE_TOKEN], None), 1)
        self.assertIn("NOT_AUTHORISED", "".join(self.out))

    def test_a0_argument_validation(self):
        for argv in (["--a0"], ["--a0", "--pins-sha256", "zz"], ["--a0", "--pins-sha256", "a" * 64, "x"],
                     ["--a0", "--other", "a" * 64]):
            self.out.clear()
            self.assertEqual(self.go(argv, self.deps()), 1)
            self.assertIn("A0_ARGS_INVALID", "".join(self.out))

    def test_a0_pins_hash_mismatch_stops_before_anything(self):
        self.assertEqual(self.go(["--a0", "--pins-sha256", "b" * 64], self.deps()), 1)
        self.assertIn("A0_PINS_HASH_MISMATCH", "".join(self.out))

    def test_a0_reports_closed_checks_and_never_echoes_host_text(self):
        h = hashlib.sha256(self.pins_raw).hexdigest()
        rc = self.go(["--a0", "--pins-sha256", h], self.deps(fs={"file_ok": lambda *a: True,
                                                                 "env_dir": self.t.name + "/none",
                                                                 "abort": self.t.name + "/none2"}))
        text = "".join(self.out)
        self.assertEqual(rc, 1)  # containers/pg/images are absent in the hermetic run => STOP, never PASS
        self.assertIn("A0_OVERALL=A0_STOP", text)
        self.assertIn("A0_DRIVER_SHA256=PASS", text)
        for line in text.splitlines():
            self.assertRegex(line, r"^A0_[A-Z0-9_]+=(PASS|STOP:[A-Z0-9_]+|A0_STOP|A0_PASS_READ_ONLY_EVIDENCE)$")

    def test_a0_unreadable_or_unsafe_file_is_a_fixed_stop(self):
        def boom(p, uid, mx, mode=0o600):
            raise cut.Stop("CUT_FILE_UNSAFE")
        h = hashlib.sha256(self.pins_raw).hexdigest()
        self.assertEqual(self.go(["--a0", "--pins-sha256", h], self.deps(read_root_file=boom)), 1)
        self.assertIn("A0=STOP CUT_FILE_UNSAFE", "".join(self.out))

    def test_read_root_file_rejects_wrong_mode_owner_symlink_and_size(self):
        p = os.path.join(self.t.name, "f")
        open(p, "wb").write(b"abc")
        os.chmod(p, 0o644)
        with self.assertRaises(cut.Stop):
            cut._read_root_file(p, os.geteuid(), 100)
        os.chmod(p, 0o600)
        self.assertEqual(cut._read_root_file(p, os.geteuid(), 100), b"abc")
        with self.assertRaises(cut.Stop):
            cut._read_root_file(p, os.geteuid() + 1, 100)
        with self.assertRaises(cut.Stop):
            cut._read_root_file(p, os.geteuid(), 2)
        ln = os.path.join(self.t.name, "l")
        os.symlink(p, ln)
        with self.assertRaises(cut.Stop):
            cut._read_root_file(ln, os.geteuid(), 100)

    def test_a0_run_only_fixed_argv(self):
        with self.assertRaises(cut.Stop):
            cut._a0_run(("/bin/sh", "-c", "id"))


if __name__ == "__main__":
    unittest.main()
