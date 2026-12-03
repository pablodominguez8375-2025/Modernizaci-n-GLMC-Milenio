"""Hermetic tests for cut driver v2, commit D1c: production collaborator wiring from pinned data (all IO injected)."""
import datetime as dt
import hashlib
import importlib.util
import json
import pathlib
import unittest

HERE = pathlib.Path(__file__).resolve().parent
sp = importlib.util.spec_from_file_location("cutv2h", HERE.parent / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py")
cut = importlib.util.module_from_spec(sp)
sp.loader.exec_module(cut)
for name in ("a0", "flightio", "uat_evidence"):
    m = importlib.util.spec_from_file_location("t_" + name, HERE / ("test_qa525_manual_cut_v2_%s.py" % name))
    mod = importlib.util.module_from_spec(m)
    m.loader.exec_module(mod)
    globals()["t_" + name] = mod
LIB = str(HERE.parent / "scripts/qa")
canon = lambda d: (json.dumps(d, sort_keys=True, separators=(",", ":")) + "\n").encode()  # noqa: E731


class HostCollab(unittest.TestCase):
    def setUp(self):
        self.mods = cut.load_libs(LIB)
        _, raw, pins, grant, gate = t_a0.fixtures(self.mods)
        self.now = 1795500000
        self.spec, self.params = cut.derive_cut(self.mods, raw, pins, grant, gate, self.now)
        self.layout = t_flightio.layout_raw()
        self.uat = t_uat_evidence.uat_raw()
        self.cred = json.dumps({"operator_token": "t" * 40, "exp": self.now + 7200}).encode()
        dg = lambda b: "sha256:" + hashlib.sha256(b).hexdigest()  # noqa: E731
        ev = {n: ("evidence-" + n).encode() for n in cut.EVIDENCE_NAMES}
        self.ev = ev
        self.extra = {"schema": cut.EXTRA_SCHEMA, "layout_sha256": hashlib.sha256(self.layout).hexdigest(),
                      "uat_spec_sha256": hashlib.sha256(self.uat).hexdigest(),
                      "evidence_pins": {n: dg(v) for n, v in ev.items()},
                      "evidence_paths": {n: "/var/lib/g6/%s.json" % n for n in cut.EVIDENCE_NAMES},
                      "g6_expected": {"archive_sha256": "sha256:" + "4" * 64, "offhost_sha256": "sha256:" + "4" * 64,
                                      "restic_repo_id": "5" * 64, "key_epoch": "6" * 32},
                      "archive_epoch": self.now - 3600}
        self.files = {"/l": self.layout, "/u": self.uat, "/c": self.cred}
        for n, v in ev.items():
            self.files["/var/lib/g6/%s.json" % n] = v

    def rf(self, p, uid, mx, mode=0o600):
        if p not in self.files:
            raise cut.Stop("CUT_FILE_UNREADABLE")
        return self.files[p]

    def deps(self, **kw):
        d = {"read_root_file": self.rf, "layout_path": "/l", "uat_spec_path": "/u", "uat_cred_path": "/c",
             "flight_io": object(), "uat_io": object(), "evidence_lib": cut.load_libs(LIB, {cut.G6_LIB: cut.G6_PIN})[cut.G6_LIB],
             "clock": lambda: dt.datetime.fromtimestamp(self.now, dt.timezone.utc), "sleep": lambda n: None,
             "abort_path": "/nonexistent-abort"}
        d.update(kw)
        return d

    def build(self, **kw):
        return cut.host_collab(self.mods, self.spec, self.params, self.deps(**kw), 0, self.now, self.extra)

    def test_builds_all_ten_collaborators_and_steps(self):
        c = self.build()
        runner = cut.make_runner(cut.build_allowlist(self.mods, self.spec, self.params))
        steps = cut.build_steps(self.mods, runner, self.spec, self.params, c)
        self.assertEqual(len(steps), 7)
        self.assertEqual(c["read_evidence"]("review"), b"evidence-review")
        self.assertEqual(len(c["checks"]), 3)
        self.assertEqual(c["target_web_sha"], cut.SOURCE_SHA)

    def test_port_slots_map_real_evidence_names_without_semantic_change(self):
        c = self.build()
        # the reviewed port's opaque slots "admission"/"approval" read the REAL files "capture"/"identity" (pinned bytes only)
        self.assertEqual(cut.PORT_SLOT["admission"], "capture")
        self.assertEqual(cut.PORT_SLOT["approval"], "identity")
        self.assertEqual(c["read_evidence"]("admission"), b"evidence-capture")
        self.assertEqual(c["read_evidence"]("approval"), b"evidence-identity")
        self.assertEqual(c["evidence_pins"]["admission"], self.extra["evidence_pins"]["capture"])
        self.assertEqual(c["evidence_pins"]["approval"], self.extra["evidence_pins"]["identity"])
        for real in ("capture", "identity"):  # real names are not valid slot names: no alias leaks
            with self.assertRaises(cut.Stop):
                c["read_evidence"](real)
        self.assertEqual(set(cut.PORT_SLOT), set(self.mods["qa525-vnext-schema-cut-ports.py"].EVIDENCE))
        old = dict(self.extra, evidence_pins={("admission" if n == "capture" else "approval" if n == "identity" else n): v
                                              for n, v in self.extra["evidence_pins"].items()})
        raw = json.dumps(old, sort_keys=True, separators=(",", ":")).encode("ascii") + b"\n"
        with self.assertRaises(cut.Stop):  # the old names are rejected by the schema
            cut.load_extra(raw, hashlib.sha256(raw).hexdigest())

    def test_expected_104_matches_adapter_history(self):
        c = self.build()
        after = self.mods["qa525-vnext-schema-adapter.py"].expected_history_after(self.params["baseline_history_ids"])
        self.assertEqual(c["expected_104_sha256"], "sha256:" + hashlib.sha256("\n".join(after).encode()).hexdigest())

    def test_any_missing_or_tampered_input_stops(self):
        for path in ("/l", "/u", "/c"):
            saved = self.files.pop(path)
            with self.assertRaises(cut.Stop, msg=path):
                self.build()
            self.files[path] = saved
        self.files["/l"] = self.layout.replace(b"centenario-qa-lab2", b"other", 1)
        with self.assertRaises(cut.Stop):
            self.build()
        self.files["/l"] = self.layout
        self.files["/u"] = self.uat + b" "
        with self.assertRaises(cut.Stop):
            self.build()
        self.files["/u"] = self.uat
        self.files["/c"] = json.dumps({"operator_token": "t" * 40, "exp": self.now + 60}).encode()
        with self.assertRaises(cut.Stop):  # token too short-lived for the UAT
            self.build()

    def test_evidence_with_wrong_hash_is_caught_by_the_reviewed_port(self):
        c = self.build()
        runner = cut.make_runner(cut.build_allowlist(self.mods, self.spec, self.params))
        steps = cut.build_steps(self.mods, runner, self.spec, self.params, c)
        self.files["/var/lib/g6/review.json"] = b"tampered"
        with self.assertRaises(Exception):
            steps["verify_backup"]()

    def test_unknown_evidence_name_stops(self):
        with self.assertRaises(cut.Stop):
            self.build()["read_evidence"]("../etc/passwd")


if __name__ == "__main__":
    unittest.main()
