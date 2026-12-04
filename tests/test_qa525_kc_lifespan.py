import importlib.util
import io
import json
import os
import pathlib
import tempfile
import unittest
from unittest.mock import patch
from contextlib import redirect_stdout

OPS = pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/operators"
spec = importlib.util.spec_from_file_location("kcl", OPS / "qa525-kc-lifespan.py")
kcl = importlib.util.module_from_spec(spec)
spec.loader.exec_module(kcl)


class Fake:
    def __init__(self, ttl=300, running="true", env=None, login_ok=True, update_ok=True, drift=None):
        self.ttl, self.running, self.login_ok, self.update_ok, self.drift = ttl, running, login_ok, update_ok, drift
        self.env = env if env is not None else ["KC_HTTP_RELATIVE_PATH=/identity", "KC_BOOTSTRAP_ADMIN_PASSWORD=TOPSECRET", "KC_HTTP_PORT=8080"]
        self.calls, self.logged = [], False
        self.removed, self.rm_fails = False, False

    def __call__(self, argv, capture):
        self.calls.append(argv)
        a = argv[2:]
        if argv[1] == "inspect":
            return 0, ("%s %s" % (self.running, json.dumps(self.env))).encode()
        if a[:1] == ["-it"]:  # login (tty)
            assert not capture
            self.logged = self.login_ok
            return (0 if self.login_ok else 1), b""
        a = a[1:]  # drop container
        if a[0] == "rm":
            if self.rm_fails:
                return 1, b""
            self.logged = False
            self.removed = True
            return 0, b""
        if a[0] == "test" and a[1] == "!":
            return (0 if self.removed else 1), b""
        if a[0] == "test":
            return 0, b""
        assert a[0] == kcl.KCADM
        k = a[1:]
        if k[:2] == ["config", "truncate"]:
            raise AssertionError("this kcadm has no config truncate")
        if k[0] == "get":
            if not self.logged:
                return 1, b""
            return 0, json.dumps({"id": "abc-123", "realm": "pmgm", "accessTokenLifespan": self.ttl}).encode()
        if k[0] == "update":
            if not self.update_ok:
                return 1, b""
            self.ttl = self.drift if self.drift is not None else int(k[-1].split("=")[1])
            return 0, b""
        raise AssertionError(argv)


class Case(unittest.TestCase):
    def run_main(self, args, fake, user="admin.user"):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        buf = io.StringIO()
        deps = {"run": fake, "uid": 0, "ask_user": lambda: user, "backup_dir": t.name, "now": 1000}
        with redirect_stdout(buf):
            rc = kcl.main(args, deps)
        self.files = os.listdir(t.name)
        self.dir = t.name
        return rc, buf.getvalue()

    def test_inventory_prints_only_allowlisted_settings(self):
        f = Fake()
        rc, out = self.run_main(["inventory"], f)
        self.assertEqual(rc, 0)
        self.assertEqual(out, "KCL_INVENTORY_OK container=centenario-qa-lab2-keycloak-1 running=true kcadm=present relative_path=/identity port=8080\n")
        self.assertNotIn("TOPSECRET", out)

    def test_get_writes_minimal_backup_and_proves_logout(self):
        f = Fake()
        rc, out = self.run_main(["get"], f)
        self.assertEqual(rc, 0)
        self.assertTrue(out.startswith("KCL_GET_PASS realm=pmgm id=abc-123 accessTokenLifespan=300 backup="), out)
        self.assertTrue(out.rstrip().endswith("logout=proven"))
        self.assertEqual(self.files, ["qa525-kc-lifespan-get-1000.json"])
        p = pathlib.Path(self.dir) / self.files[0]
        self.assertEqual(oct(p.stat().st_mode & 0o7777), "0o600")
        self.assertEqual(json.loads(p.read_text()), {"realm": "pmgm", "id": "abc-123", "accessTokenLifespan": 300})
        self.assertFalse(f.logged)
        self.assertFalse(any("update" in c for c in f.calls))

    def test_logout_deletes_session_file_and_never_calls_config_truncate(self):
        f = Fake()
        rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual(rc, 0, out)
        self.assertTrue(f.removed)
        rm = [c for c in f.calls if "rm" in c]
        self.assertEqual(rm[0][1:], ["exec", kcl.CONTAINER, "rm", "-f", "--", kcl.CFG])
        self.assertFalse(any("truncate" in c for c in f.calls))
        self.assertTrue(out.rstrip().endswith("logout=proven"))

    def test_failed_session_delete_is_not_proven_and_is_terminal(self):
        f = Fake()
        f.rm_fails = True
        rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertNotEqual(rc, 0)
        self.assertIn("KCL_STOP KCL_LOGOUT_NOT_PROVEN", out)
        self.assertNotIn("KCL_SET_PASS", out)

    def test_set_updates_only_the_lifespan_and_readback_matches(self):
        f = Fake(ttl=300)
        rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual(rc, 0, out)
        self.assertIn("prev=300 now=7200", out)
        upd = [c for c in f.calls if "update" in c]
        self.assertEqual(len(upd), 1)
        self.assertEqual(upd[0][-2:], ["-s", "accessTokenLifespan=7200"])
        self.assertEqual(f.ttl, 7200)
        self.assertFalse(f.logged)

    def test_restore_direction(self):
        f = Fake(ttl=7200)
        rc, out = self.run_main(["set", "300", "7200"], f)
        self.assertEqual(rc, 0, out)
        self.assertEqual(f.ttl, 300)

    def test_previous_value_mismatch_changes_nothing_and_logs_out(self):
        f = Fake(ttl=600)
        rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual((rc, out), (1, "KCL_STOP KCL_PREV_VALUE_MISMATCH\n"))
        self.assertEqual(f.ttl, 600)
        self.assertFalse(f.logged)
        self.assertEqual(self.files, [])

    def test_readback_mismatch_stops(self):
        f = Fake(ttl=300, drift=900)
        rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual((rc, out), (1, "KCL_STOP KCL_READBACK_MISMATCH\n"))
        self.assertFalse(f.logged)

    def test_login_and_update_failures(self):
        self.assertEqual(self.run_main(["get"], Fake(login_ok=False))[1], "KCL_STOP KCL_LOGIN_FAILED\n")
        f = Fake(update_ok=False)
        self.assertEqual(self.run_main(["set", "7200", "300"], f)[1], "KCL_STOP KCL_UPDATE_FAILED\n")
        self.assertFalse(f.logged)

    def test_args_users_and_container_state(self):
        for a in ([], ["set"], ["set", "7200"], ["set", "7200", "7200"], ["set", "10", "300"], ["set", "99999", "300"],
                  ["delete"], ["get", "x"], ["set", "7200", "300", "x"], ["set", "-1", "300"]):
            self.assertIn(self.run_main(a, Fake())[1], ("KCL_STOP KCL_ARGS_INVALID\n", "KCL_STOP KCL_VALUE_OUT_OF_RANGE\n"), a)
        self.assertEqual(self.run_main(["get"], Fake(), user="bad user;rm")[1], "KCL_STOP KCL_USER_INVALID\n")
        self.assertEqual(self.run_main(["inventory"], Fake(running="false"))[1], "KCL_STOP KCL_CONTAINER_NOT_RUNNING\n")
        self.assertEqual(self.run_main(["inventory"], Fake(env=["KC_HTTP_RELATIVE_PATH=/id;x"]))[1], "KCL_STOP KCL_ENDPOINT_INVALID\n")

    def test_not_root_and_closed_runner(self):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = kcl.main(["inventory"], {"uid": 1000})
        self.assertEqual((rc, buf.getvalue()), (1, "KCL_STOP KCL_ROOT_REQUIRED\n"))
        with self.assertRaises(kcl.Stop):
            kcl._run(["/bin/sh", "-c", "x"], True, {"run": lambda a, c: (0, b"")})
        with self.assertRaises(kcl.Stop):
            kcl._run([kcl.DOCKER, "exec", "other-container", "x"], True, {"run": lambda a, c: (0, b"")})

    def test_existing_backup_blocks_and_no_secret_in_any_output(self):
        f = Fake()
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        pathlib.Path(t.name, "qa525-kc-lifespan-get-1000.json").write_text("old")
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = kcl.main(["get"], {"run": f, "uid": 0, "ask_user": lambda: "admin", "backup_dir": t.name, "now": 1000})
        self.assertEqual((rc, buf.getvalue()), (1, "KCL_STOP KCL_BACKUP_EXISTS_OR_UNWRITABLE\n"))
        self.assertFalse(f.logged)
        self.assertEqual(pathlib.Path(t.name, "qa525-kc-lifespan-get-1000.json").read_text(), "old")


    def test_backup_short_write_is_completed_before_keycloak_update(self):
        f = Fake(ttl=300)
        original = os.write
        calls = []

        def short_write(fd, data):
            calls.append(len(data))
            return original(fd, data[:3])

        with patch.object(kcl.os, "write", side_effect=short_write):
            rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual(rc, 0, out)
        self.assertGreater(len(calls), 1)
        self.assertEqual(f.ttl, 7200)
        p = pathlib.Path(self.dir) / "qa525-kc-lifespan-set-1000.json"
        self.assertEqual(json.loads(p.read_text()), {"realm": "pmgm", "id": "abc-123", "accessTokenLifespan": 300})

    def test_incomplete_backup_stops_before_keycloak_update(self):
        f = Fake(ttl=300)
        original = os.write
        calls = []

        def interrupted(fd, data):
            calls.append(len(data))
            if len(calls) == 1:
                return original(fd, data[:3])
            return 0

        with patch.object(kcl.os, "write", side_effect=interrupted):
            rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual((rc, out), (1, "KCL_STOP KCL_BACKUP_WRITE_INCOMPLETE\n"))
        self.assertEqual(f.ttl, 300)
        self.assertFalse(any("update" in c for c in f.calls))

    def test_backup_fsync_failure_stops_before_keycloak_update(self):
        f = Fake(ttl=300)
        with patch.object(kcl.os, "fsync", side_effect=OSError("synthetic")):
            rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual((rc, out), (1, "KCL_STOP KCL_BACKUP_DURABILITY_FAILED\n"))
        self.assertEqual(f.ttl, 300)
        self.assertFalse(any("update" in c for c in f.calls))

    def test_backup_readback_mismatch_stops_before_keycloak_update(self):
        f = Fake(ttl=300)
        with patch.object(kcl.os, "pread", return_value=b"altered"):
            rc, out = self.run_main(["set", "7200", "300"], f)
        self.assertEqual((rc, out), (1, "KCL_STOP KCL_BACKUP_READBACK_MISMATCH\n"))
        self.assertEqual(f.ttl, 300)
        self.assertFalse(any("update" in c for c in f.calls))

if __name__ == "__main__":
    unittest.main()
