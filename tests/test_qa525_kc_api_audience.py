import importlib.util
import io
import json
import pathlib
import tempfile
import unittest
from contextlib import redirect_stdout
from unittest import mock

OPS = pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/operators"
spec = importlib.util.spec_from_file_location("kaa", OPS / "qa525-kc-api-audience.py")
kaa = importlib.util.module_from_spec(spec)
spec.loader.exec_module(kaa)


class FakeKeycloak:
    """Simulates docker/kcadm for realm pmgm with the pmgm-web audience mapper."""

    def __init__(self, key="included.client.audience", login_ok=True, update_ok=True, aud_follows=True, users=1):
        self.login_ok, self.update_ok, self.aud_follows, self.users = login_ok, update_ok, aud_follows, users
        self.mapper = {"id": "m-1", "name": "pmgm-api-audience", "protocol": "openid-connect",
                       "protocolMapper": "oidc-audience-mapper",
                       "config": {key: "pmgm-api", "access.token.claim": "true", "id.token.claim": "false",
                                  "userinfo.token.claim": "false"}}
        self.other = {"id": "m-2", "name": "pmgm-account-admin-audience", "protocolMapper": "oidc-audience-mapper",
                      "config": {"included.custom.audience": "pmgm-account-admin", "access.token.claim": "true"}}
        self.updates, self.removed_cfg, self.client_queries = [], False, []

    def __call__(self, argv, timeout=60, stdin=None):
        if argv[1] == "ps":
            return 0, b"c0ffee\n"
        if argv[1] == "exec" and argv[-3:-1] == ["rm", "-f"]:
            self.removed_cfg = True
            return 0, b""
        if argv[1] == "exec" and "sh" in argv and "-c" in argv:
            return (0 if self.login_ok else 1), b""
        args = argv[argv.index("/opt/keycloak/bin/kcadm.sh") + 1:-2]
        verb, path = args[0], args[1]
        if verb == "get" and path == "clients":
            cid = args[args.index("-q") + 1].split("=", 1)[1]
            self.client_queries.append(cid)
            # As in glmdch and the repo realms: only pmgm-web exists; pmgm-api is just an audience.
            return 0, json.dumps([{"id": "id-" + cid, "clientId": cid}] if cid == "pmgm-web" else []).encode()
        if verb == "get" and path.endswith("/protocol-mappers/models"):
            return 0, json.dumps([self.mapper, self.other]).encode()
        if verb == "get" and path == "users":
            return 0, json.dumps([{"id": "u-1"}][: self.users]).encode()
        if verb == "get" and path.endswith("generate-example-access-token"):
            c = self.mapper["config"]
            ok = ("included.custom.audience" in c or "included.client.audience" in c) and self.aud_follows
            return 0, json.dumps({"aud": ["pmgm-api", "pmgm-account-admin"] if ok else "pmgm-account-admin"}).encode()
        if verb == "update":
            if not self.update_ok:
                return 1, b""
            rep = json.loads(stdin.decode())
            self.updates.append(rep)
            self.mapper = rep
            return 0, b""
        raise AssertionError(argv)


class Case(unittest.TestCase):
    def go(self, args, fake):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        buf = io.StringIO()
        with mock.patch.object(kaa, "run", fake), mock.patch.object(kaa, "BACKUPS", t.name), \
                mock.patch.object(kaa.os, "geteuid", return_value=0), redirect_stdout(buf):
            rc = kaa.main(args)
        self.backups = sorted(pathlib.Path(t.name).iterdir())
        return rc, buf.getvalue()

    def test_check_is_read_only(self):
        f = FakeKeycloak()
        rc, out = self.go(["--check"], f)
        self.assertEqual((rc, out), (0, "QA525_KC_API_AUDIENCE=CHECK_OK mapper=client token_aud_api=yes\n"))
        self.assertEqual(f.updates, [])
        self.assertTrue(f.removed_cfg)

    def test_apply_switches_only_the_key_and_keeps_the_rest(self):
        f = FakeKeycloak()
        rc, out = self.go(["--apply"], f)
        self.assertEqual(rc, 0, out)
        self.assertTrue(out.startswith("QA525_KC_API_AUDIENCE=APPLIED mapper=custom token_aud_api=yes backup="))
        self.assertEqual(len(f.updates), 1)
        cfg = f.updates[0]["config"]
        self.assertEqual(cfg, {"included.custom.audience": "pmgm-api", "access.token.claim": "true",
                               "id.token.claim": "false", "userinfo.token.claim": "false"})
        self.assertEqual(f.updates[0]["id"], "m-1")
        self.assertEqual(len(self.backups), 1)
        self.assertEqual(oct(self.backups[0].stat().st_mode & 0o777), "0o600")
        self.assertIn("included.client.audience", json.loads(self.backups[0].read_text())["config"])

    def test_does_not_require_a_pmgm_api_client(self):
        f = FakeKeycloak()
        rc, out = self.go(["--check"], f)
        self.assertEqual(rc, 0, out)
        self.assertEqual(f.client_queries, ["pmgm-web"])

    def test_apply_is_idempotent(self):
        f = FakeKeycloak(key="included.custom.audience")
        rc, out = self.go(["--apply"], f)
        self.assertEqual((rc, out), (0, "QA525_KC_API_AUDIENCE=ALREADY mapper=custom token_aud_api=yes\n"))
        self.assertEqual(f.updates, [])

    def test_revert_goes_back_to_client_audience(self):
        f = FakeKeycloak(key="included.custom.audience")
        rc, out = self.go(["--revert"], f)
        self.assertEqual(rc, 0, out)
        self.assertTrue(out.startswith("QA525_KC_API_AUDIENCE=REVERTED mapper=client"))
        self.assertEqual(f.updates[0]["config"]["included.client.audience"], "pmgm-api")
        self.assertNotIn("included.custom.audience", f.updates[0]["config"])

    def test_stop_when_token_loses_api_audience(self):
        f = FakeKeycloak(aud_follows=False)
        rc, out = self.go(["--apply"], f)
        self.assertEqual((rc, out), (1, "QA525_KC_API_AUDIENCE=STOP TOKEN_AUD_API_NO\n"))

    def test_stop_on_unexpected_state_without_changes(self):
        f = FakeKeycloak()
        f.mapper["config"]["included.custom.audience"] = "otra"
        rc, out = self.go(["--apply"], f)
        self.assertEqual((rc, out), (1, "QA525_KC_API_AUDIENCE=STOP MAPPER_STATE_UNEXPECTED\n"))
        self.assertEqual(f.updates, [])
        self.assertEqual(self.backups, [])

    def test_login_failure_and_usage(self):
        rc, out = self.go(["--apply"], FakeKeycloak(login_ok=False))
        self.assertEqual((rc, out), (1, "QA525_KC_API_AUDIENCE=STOP KC_ADMIN_LOGIN_FAILED\n"))
        rc, out = self.go(["--run"], FakeKeycloak())
        self.assertEqual((rc, out), (1, "QA525_KC_API_AUDIENCE=STOP USAGE\n"))

    def test_update_failure_is_a_stop(self):
        rc, out = self.go(["--apply"], FakeKeycloak(update_ok=False))
        self.assertEqual((rc, out), (1, "QA525_KC_API_AUDIENCE=STOP MAPPER_UPDATE_FAILED\n"))

    def test_no_secret_or_user_id_in_output(self):
        rc, out = self.go(["--apply"], FakeKeycloak())
        self.assertNotIn("u-1", out)
        self.assertNotIn("PASSWORD", out)


if __name__ == "__main__":
    unittest.main()
