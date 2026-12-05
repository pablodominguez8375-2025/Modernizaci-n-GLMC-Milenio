"""Conformance of the REAL auto-web engine with the F1 simulator (the norm): every row of the contract table §6 is replayed
against both with the same envelope, expectation and situation; outcome/code/state/spent/critical must be identical.
Plus engine-only properties: order of effects, nothing spent before the intent, crash after spending is sticky."""
import copy
import datetime as dt
import importlib.util
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def _load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


T = _load("awe_envelope_fixtures", ROOT / "tests" / "test_qa525_vnext_release_envelope.py")
ENGINE = _load("awe_engine", ROOT / "scripts/qa/qa525-autoweb-engine.py")
E, C, S = T.E, T.C, T.S
KEYS = ("outcome", "code", "state", "spent", "critical")


class LockBusy(Exception):
    pass


class NetworkDown(Exception):
    pass


class Reject(Exception):
    def __init__(self, code):
        super().__init__(code)
        self.code = code


class Lock:
    def __init__(self, host):
        self.host = host

    def __enter__(self):
        self.host.log.append("lock")

    def __exit__(self, *a):
        self.host.log.append("unlock")


class FakeHost:
    LockBusy, NetworkDown, Reject = LockBusy, NetworkDown, Reject

    def __init__(self, state, raw, expect, events, image_config):
        ev = dict(S.DEFAULT_EVENTS)
        ev.update(events)
        self.ev, self._state, self.raw, self._expect, self.cfg = ev, state, raw, expect, image_config
        self.log, self.finished = [], None
        self.invariant_calls = 0

    def state(self):
        return self._state

    def lock(self):
        if self.ev["lock_busy"]:
            raise LockBusy()
        return Lock(self)

    def policy(self):
        self.log.append("policy")
        if not self.ev["policy_ok"]:
            raise ValueError("bad signature /root/x")
        return {"policy_id": "p"}

    def fetch(self, policy):
        self.log.append("fetch")
        if self.ev["network_drop"]:
            raise NetworkDown()
        if self.ev["asset_count"] != 1 or self.ev["asset_oversize"]:
            raise Reject("ASSET_INVALID")
        return {"envelope_raw": self.raw, "image_tar": "/cache/x.tar", "attestation_ok": self.ev["attestation_ok"]}

    def expect(self, policy):
        return copy.deepcopy(self._expect)

    def invariants(self):
        self.invariant_calls += 1
        return self.ev["invariants_pre_ok"] if self.invariant_calls == 1 else self.ev["invariants_post_ok"]

    def load_image(self, tar, decision):
        self.log.append("load")
        if not self.ev["loaded_digest_ok"]:
            raise Reject("LOADED_DIGEST_MISMATCH")
        return self.cfg

    def spend(self, decision):
        self.log.append("spend")

    def mark(self, phase):
        self.log.append(phase)
        if self.ev["crash"] == phase:
            raise KeyboardInterrupt()

    def apply_web(self):
        self.log.append("apply")
        if self.ev["crash"] == "APPLYING":
            raise KeyboardInterrupt()
        return True

    def healthy(self, sha):
        self.log.append("health:" + sha[:1])
        return self.ev["health_ok"] if sha != T.INST else True

    def rollback_web(self):
        self.log.append("rollback")
        return self.ev["rollback_ok"]

    def finish(self, state, receipt):
        self.finished = (state, receipt)


class F1Conformance(unittest.TestCase):
    def both(self, raw=None, state="IDLE", now=T.NOW, expect=None, **events):
        exp = copy.deepcopy(T.EXPECT)
        exp.update(expect or {})
        cfg = events.pop("image_config", T.image_config())
        raw = T.make() if raw is None else raw
        sim = S.tick(state=state, raw=raw, expect=exp, now=now, image_config=cfg, events=events)
        host = FakeHost(state, raw, exp, events, cfg)
        real = ENGINE.tick(host, now, envelope_module=E, classifier_module=C)
        self.assertEqual({k: real[k] for k in KEYS}, {k: sim[k] for k in KEYS}, (events, host.log))
        return real, host

    def test_every_f1_row_matches_the_simulator(self):
        M, F = T.make, T.F
        cases = [
            {}, {"raw": M([F("backend/src/Migrations/20261114_X.cs")])}, {"raw": M([F("frontend/src/main.tsx")])},
            {"raw": M([F("frontend/public/x.wasm", "added")])}, {"raw": M(merge_base="c" * 40)}, {"raw": M(ahead=0)},
            {"raw": M(complete=False)}, {"raw": M(total=9)}, {"raw": M(seq=11)}, {"raw": M(seq=13)},
            {"raw": M(seq=15), "expect": {"last_applied_sequence": 14}},
            {"now": T.NOW - dt.timedelta(minutes=45)}, {"now": T.NOW + dt.timedelta(days=2)},
            {"policy_ok": False}, {"attestation_ok": False},
            {"raw": M(ci={"workflow_ref": "refs/heads/x"})}, {"raw": M(cls_sha=T.D("e"))},
            {"loaded_digest_ok": False}, {"image_config": T.image_config(layers=T.LAYERS[:3] + [T.D("0"), T.D("1")])},
            {"image_config": None}, {"expect": {"installed": dict(T.INSTALLED, compose_bytes_sha256=T.D("f"))}},
            {"invariants_pre_ok": False}, {"health_ok": False}, {"invariants_post_ok": False},
            {"health_ok": False, "rollback_ok": False}, {"crash": "APPLYING"}, {"crash": "VERIFYING"},
            {"lock_busy": True}, {"state": "BLOCKED"}, {"network_drop": True}, {"asset_count": 2},
            {"asset_oversize": True}, {"raw": M(cand={"sha": T.INST}, ci={"source_sha": T.INST})},
            {"raw": M(cand=E.image_binding(T.image_config(User="root"), 2))},
            {"raw": M(cand={"base_image_digests": {"build": T.D("6"), "final": T.D("c")}})},
        ]
        for case in cases:
            with self.subTest(case=sorted(case)):
                self.both(**copy.deepcopy(case))

    def test_order_of_effects_on_success_and_nothing_spent_before_intent(self):
        real, host = self.both()
        self.assertEqual(host.log, ["lock", "policy", "fetch", "load", "spend", "apply", "VERIFYING",
                                    "health:b", "unlock"])
        self.assertEqual(host.finished, ("IDLE", real))
        for case in ({"raw": T.make([T.F("frontend/src/main.tsx")])}, {"loaded_digest_ok": False},
                     {"invariants_pre_ok": False}, {"policy_ok": False}, {"network_drop": True}):
            real, host = self.both(**case)
            self.assertNotIn("spend", host.log, case)
            self.assertNotIn("apply", host.log, case)

    def test_rollback_targets_the_measured_installed_sha_once(self):
        real, host = self.both(health_ok=False)
        self.assertEqual(host.log.count("rollback"), 1)
        self.assertIn("health:a", host.log)  # installed sha from the host measurement, not the envelope

    def test_manual_release_is_prepared_for_one_sponsor_authorization(self):
        real, _ = self.both(raw=T.make([T.F("backend/src/Migrations/20261114_X.cs")]))
        self.assertEqual((real["outcome"], real["next_action"]), ("manual", "PENDING_SPONSOR"))

    def test_policy_errors_never_leak_host_text(self):
        real, _ = self.both(policy_ok=False)
        self.assertEqual(real["code"], "POLICY_INVALID")

    def test_failed_intent_write_is_blocked_never_applied(self):
        exp = copy.deepcopy(T.EXPECT)
        host = FakeHost("IDLE", T.make(), exp, {}, T.image_config())

        def boom(decision):
            raise OSError("disk full")
        host.spend = boom
        real = ENGINE.tick(host, T.NOW, envelope_module=E, classifier_module=C)
        self.assertEqual((real["outcome"], real["code"], real["spent"]), ("BLOCKED", "RECOVERY_REQUIRED_INTENT", True))
        self.assertNotIn("apply", host.log)

    def test_crash_during_rollback_is_critical(self):
        real, host = None, FakeHost("IDLE", T.make(), copy.deepcopy(T.EXPECT), {"health_ok": False}, T.image_config())
        host.ev["crash"] = "ROLLING_BACK"
        real = ENGINE.tick(host, T.NOW, envelope_module=E, classifier_module=C)
        self.assertEqual((real["code"], real["critical"]), ("RECOVERY_REQUIRED_ROLLING_BACK", True))


if __name__ == "__main__":
    unittest.main()
