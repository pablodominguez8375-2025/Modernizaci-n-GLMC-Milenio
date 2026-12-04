"""Hermetic tests for cut driver v2, commit B: evidence reader, collaborators, flight outcomes (no docker/host)."""
import datetime as dt
import importlib.util
import json
import os
import pathlib
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
sp = importlib.util.spec_from_file_location("cutv2b", ROOT / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py")
cut = importlib.util.module_from_spec(sp)
sp.loader.exec_module(cut)
sp2 = importlib.util.spec_from_file_location("a0t", ROOT / "tests/test_qa525_manual_cut_v2_a0.py")
a0t = importlib.util.module_from_spec(sp2)
sp2.loader.exec_module(a0t)

SHA = cut.SOURCE_SHA


class FakeIO:
    def __init__(self, spec, ok_api=True, ok_web=True, public=SHA, served=SHA):
        self.spec, self.ok_api, self.ok_web, self.public, self.served = spec, ok_api, ok_web, public, served
        self.up = []
        self.cid = {"api": "old-api", "web": "old-web"}

    def inspect(self, svc):
        new = svc in self.up
        ok = self.ok_api if svc == "api" else self.ok_web
        return {"cid": ("new-" if new else "old-") + svc, "image": self.spec["images"][svc] if (new and ok) else "x",
                "state": "running", "restarting": False, "restarts": 0, "ip": "10.0.0.1"}

    def compose_up(self, svc):
        self.up.append(svc)
        return True

    def http(self, ip, port, path):
        if path == "/qa-version.json":  # real shape: JSON with source_sha (exact match, no substring)
            return 200, json.dumps({"source_sha": self.served}).encode()
        return 200, b""

    def public_version(self):
        return self.public


class Base(unittest.TestCase):
    def setUp(self):
        self.mods = cut.load_libs(str(ROOT / "scripts/qa"))
        plan, raw, pins, grant, gate = a0t.fixtures(self.mods)
        self.spec, self.params = cut.derive_cut(self.mods, raw, pins, grant, gate, 1000)
        self.t = tempfile.TemporaryDirectory()
        self.addCleanup(self.t.cleanup)
        self.now = [0.0]

    def clock(self):
        return dt.datetime.fromtimestamp(self.now[0], dt.timezone.utc)

    def sleep(self, n):
        self.now[0] += n

    def collab(self, io, **kw):
        pt = self.mods["qa525-vnext-schema-cut-ports.py"]
        pins = {k: "sha256:" + "a" * 64 for k in pt.EVIDENCE}
        args = dict(mods=self.mods, spec=self.spec, pins=pins, archive_epoch=1, read_evidence=lambda n: b"x",
                    verifier=lambda d: True, flight_io=io, uat_checks=(lambda: True,), clock=self.clock,
                    sleep=self.sleep, expected_104_sha256="sha256:" + "b" * 64,
                    abort_path=os.path.join(self.t.name, "abort"))
        args.update(kw)
        return cut.build_collab(**args)


class Collab(Base):
    def test_collab_has_exactly_what_build_steps_needs(self):
        c = self.collab(FakeIO(self.spec))
        runner = cut.make_runner(cut.build_allowlist(self.mods, self.spec, self.params))
        steps = cut.build_steps(self.mods, runner, self.spec, self.params, c)
        self.assertEqual(set(steps), {"preflight", "verify_backup", "quiesce_writes", "schema", "revalidate",
                                      "apply_api_web", "uat"})

    def test_abort_probe_follows_file(self):
        c = self.collab(FakeIO(self.spec))
        self.assertFalse(c["abort"]())
        open(os.path.join(self.t.name, "abort"), "w").close()
        self.assertTrue(c["abort"]())

    def test_invalid_inputs_stop(self):
        io = FakeIO(self.spec)
        with self.assertRaises(cut.Stop):
            self.collab(io, pins={"admission": "x"})
        with self.assertRaises(cut.Stop):
            self.collab(io, uat_checks=())
        with self.assertRaises(cut.Stop):
            self.collab(io, verifier=None)

    def test_flight_applied_and_failures_are_forward_only(self):
        ok = self.collab(FakeIO(self.spec))["flight"]()
        self.assertEqual(ok, {"journal": "APPLIED", "health": True, "served_sha": SHA})
        for kw in ({"ok_api": False}, {"ok_web": False}, {"public": "f" * 40}):
            io = FakeIO(self.spec, **kw)
            res = self.collab(io)["flight"]()
            self.assertEqual(res["journal"], "FAILED")
            self.assertLessEqual(len(io.up), 2)  # never retries the swap

    def test_flight_with_wrong_served_sha_does_not_apply(self):
        res = self.collab(FakeIO(self.spec, served="d" * 40))["flight"]()
        self.assertEqual(res["journal"], "FAILED")


class Evidence(Base):
    def test_reader_is_closed_set_and_bounded(self):
        names = self.mods["qa525-vnext-schema-cut-ports.py"].EVIDENCE
        calls = []
        rd = cut.make_evidence_reader(self.t.name, names, rf=lambda p, uid, mx: calls.append((p, mx)) or b"ok")
        self.assertEqual(rd("review"), b"ok")
        self.assertEqual(calls[0][0], os.path.join(self.t.name, "review"))
        for bad in ("../x", "other", "review/../a", ""):
            with self.assertRaises(cut.Stop):
                rd(bad)


if __name__ == "__main__":
    unittest.main()
