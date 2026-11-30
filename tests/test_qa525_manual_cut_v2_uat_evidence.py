"""Hermetic tests for cut driver v2, commit D1b: G6 evidence verifier (real evidence lib, synthetic evidence) and the
GET-only pinned UAT checks."""
import datetime as dt
import hashlib
import importlib.util
import json
import pathlib
import unittest

HERE = pathlib.Path(__file__).resolve().parent
sp = importlib.util.spec_from_file_location("cutv2e", HERE.parent / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py")
cut = importlib.util.module_from_spec(sp)
sp.loader.exec_module(cut)
LIB = str(HERE.parent / "scripts/qa")
canon = lambda d: (json.dumps(d, sort_keys=True, separators=(",", ":")) + "\n").encode()  # noqa: E731
STAMP = "20261129T034708Z"
ARCH_SHA = "9" * 64
REPO, EPOCH = "a" * 64, "b" * 32


class Evidence(unittest.TestCase):
    def setUp(self):
        self.lib = cut.load_libs(LIB, {cut.G6_LIB: cut.G6_PIN})[cut.G6_LIB]
        name = "centenario-qa-g6-v2-CIFRADO-%s.tar.gz" % STAMP
        self.data = {
            "review": canon({"schema": "qa525-g6-v2-review", "g6_archive_name": name, "g6_archive_sha256": ARCH_SHA,
                             "g6_restore_report_name": "isolated-restore-v2-%s.report.json" % STAMP,
                             "g6_offhost_sha256_verified": True, "g6_drive_file_id": "1" * 33,
                             "restic_repo_id": REPO, "key_epoch": EPOCH}),
            "receipt": canon({"schema": "qa525-g6-v2-receipt", "archive_name": name, "sha256": ARCH_SHA,
                              "status": "ENCRYPTED_LOCAL_ARCHIVE_READY_OFFHOST_PENDING", "restic_repo_id": REPO,
                              "key_epoch": EPOCH}),
            "restore": canon({"schema": "qa525-g6-v2-restore", "result": "G6_SAME_HOST_ISOLATED_RESTORE_PASS_NOT_DISASTER_RECOVERY",
                              "archive_filename": name, "archive_sha256": ARCH_SHA, "restic_repo_id": REPO,
                              "key_epoch": EPOCH, "postgres_tables_by_database": {"pmgm": 10, "pmgm_keycloak": 5},
                              "silo_objects_verified": 3, "production_touched": False})}
        self.expected = {"archive_sha256": "sha256:" + ARCH_SHA, "offhost_sha256": "sha256:" + ARCH_SHA,
                         "restic_repo_id": REPO, "key_epoch": EPOCH}
        self.start = dt.datetime(2026, 11, 29, 3, 47, 8, tzinfo=dt.timezone.utc)
        self.now = self.start + dt.timedelta(hours=30)

    def verifier(self, expected=None, now=None, adm=None):
        now = now or self.now
        return cut.make_evidence_verifier(self.lib, expected or self.expected, lambda: now,
                                          adm or int((now + dt.timedelta(hours=2)).timestamp()))

    def test_coherent_evidence_inside_window_passes(self):
        self.assertIs(self.verifier()(self.data), True)

    def test_fresh_g6_needed_after_48h_from_the_archive_stamp(self):
        late = self.start + dt.timedelta(hours=47, minutes=30)  # admission would end beyond the 48 h checkpoint
        self.assertIs(self.verifier(now=late)(self.data), False)
        self.assertIs(self.verifier(now=self.start + dt.timedelta(hours=49))(self.data), False)

    def test_every_mismatch_is_false_never_an_exception(self):
        for key, val in (("archive_sha256", "sha256:" + "8" * 64), ("offhost_sha256", "sha256:" + "8" * 64),
                         ("restic_repo_id", "c" * 64), ("key_epoch", "d" * 32)):
            self.assertIs(self.verifier(dict(self.expected, **{key: val}))(self.data), False, key)
        bad = dict(self.data, restore=canon({"schema": "x"}))
        self.assertIs(self.verifier()(bad), False)
        self.assertIs(self.verifier()({}), False)

    def test_bad_expected_shape_stops(self):
        with self.assertRaises(cut.Stop):
            cut.make_evidence_verifier(self.lib, {"x": 1}, lambda: self.now, 1)


def uat_raw(**over):
    spec = {"schema": cut.UAT_SCHEMA, "checks": [
        {"target": "api", "path": "/health/ready", "status": 200, "json_keys": [], "auth": False},
        {"target": "api", "path": "/api/v1/workshops?page=1", "status": 200, "json_keys": ["items"], "auth": True},
        {"target": "web", "path": "/qa-version.json", "status": 200, "json_keys": ["source_sha"], "auth": False}]}
    spec.update(over)
    return canon(spec)


class Uat(unittest.TestCase):
    def test_spec_valid_and_pinned(self):
        raw = uat_raw()
        self.assertEqual(len(cut.load_uat_spec(raw, hashlib.sha256(raw).hexdigest())["checks"]), 3)
        with self.assertRaises(cut.Stop):
            cut.load_uat_spec(raw, "0" * 64)

    def test_invalid_specs_stop(self):
        base = json.loads(uat_raw())
        bad_checks = [
            [], [dict(base["checks"][0], target="db")], [dict(base["checks"][0], path="http://evil/x")],
            [dict(base["checks"][0], method="POST")], [dict(base["checks"][0], status=99)],
            [dict(base["checks"][0], path="/a b")], [dict(base["checks"][0], json_keys=["a b"])]]
        for checks in bad_checks:
            raw = uat_raw(checks=checks)
            with self.assertRaises(cut.Stop, msg=str(checks)[:60]):
                cut.load_uat_spec(raw, hashlib.sha256(raw).hexdigest())
        raw = uat_raw().rstrip(b"\n")
        with self.assertRaises(cut.Stop):
            cut.load_uat_spec(raw, hashlib.sha256(raw).hexdigest())

    def test_token_rules_and_no_echo(self):
        ok = json.dumps({"operator_token": "t" * 40, "master_token": "m" * 40, "exp": 10000}).encode()
        self.assertEqual(cut.read_uat_token(ok, 100), "t" * 40)
        for cred in ({"operator_token": "t" * 40, "exp": 1000}, {"operator_token": "short", "exp": 10000},
                     {"exp": 10000}, {"operator_token": "a b" * 20, "exp": 10000}):
            with self.assertRaises(cut.Stop) as cm:
                cut.read_uat_token(json.dumps(cred).encode(), 100)
            self.assertNotIn("t" * 20, str(cm.exception))
        with self.assertRaises(cut.Stop):
            cut.read_uat_token(b"not json", 100)

    def test_checks_run_in_order_and_use_token_only_when_auth(self):
        raw = uat_raw()
        spec = cut.load_uat_spec(raw, hashlib.sha256(raw).hexdigest())
        seen = []

        class IO:
            def get(self, target, path, token):
                seen.append((target, path, token))
                return 200, json.dumps({"items": [], "source_sha": "x"}).encode()
        checks = cut.make_uat_checks(spec, IO(), "TOKEN", {})
        self.assertTrue(all(c() is True for c in checks))
        self.assertEqual([s[2] for s in seen], [None, "TOKEN", None])

    def test_failures_return_false(self):
        raw = uat_raw()
        spec = cut.load_uat_spec(raw, hashlib.sha256(raw).hexdigest())
        for status, body in ((500, b"{}"), (200, b"not json"), (200, b"{}"), (200, b"[1]")):
            class IO:
                def get(self, t, p, tok, status=status, body=body):
                    return status, body
            checks = cut.make_uat_checks(spec, IO(), "T", {})
            self.assertIs(checks[1](), False)

    def test_host_get_resolves_current_instance_and_pinned_port(self):
        calls = []

        class F:
            lay = {"ports": {"api": 8080, "web": 80}}

            def inspect(self, t):
                return {"ip": "10.1.1.%d" % (2 if t == "api" else 3)}
        g = cut.HostUatGet(F(), get=lambda ip, port, path, token: calls.append((ip, port, path, token)) or (200, b"{}"))
        g.get("web", "/x", None)
        g.get("api", "/y", "T")
        self.assertEqual(calls, [("10.1.1.3", 80, "/x", None), ("10.1.1.2", 8080, "/y", "T")])


if __name__ == "__main__":
    unittest.main()
