"""mint v2: one operator token, file {"exp","operator_token"} readable by the cut driver's read_uat_token."""
import base64
import datetime as dt
import importlib.util
import json
import os
from pathlib import Path
import stat
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]


def load(n, p):
    s = importlib.util.spec_from_file_location(n, ROOT / p)
    m = importlib.util.module_from_spec(s)
    s.loader.exec_module(m)
    return m


mint = load("uatmint_v2_t", "scripts/qa/operators/qa525-uat-credential-mint-v2.py")
drv = load("drv_v2_t", "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py")
NOW = dt.datetime(2026, 12, 4, 12, 0, tzinfo=dt.timezone.utc)
UID = os.geteuid()


def b64(o):
    return base64.urlsafe_b64encode(json.dumps(o).encode()).decode().rstrip("=")


def op_jwt(**over):
    c = {"iss": mint.ISSUER, "exp": int(NOW.timestamp()) + 7000, "pmgm_scope": "order",
         "aud": ["pmgm-api", "account"], "azp": "pmgm-web", "pmgm_role": ["grand_lodge_admin"],
         "pmgm_account_kind": "superuser"}
    c.update(over)
    return b64({"alg": "RS256"}) + "." + b64(c) + "." + "sig"


class V2(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.target = os.path.join(self.tmp.name, ".qa525-uat-credential")
        self.out = []
        self.token = op_jwt()

    def go(self, token=None, get_status=200, **kw):
        tok = token or self.token

        def post(body):
            return 200, json.dumps({"access_token": tok}).encode()
        mint.run("pablo", ask=lambda p: "PWD-SENTINEL", post=post, clock=lambda: NOW, target=self.target,
                 uid=UID, euid=UID, out=self.out.append, get=lambda p, t: get_status, **kw)

    def test_file_shape_mode_and_driver_reader_accepts_it(self):
        self.go()
        raw = Path(self.target).read_bytes()
        data = json.loads(raw)
        self.assertEqual(set(data), {"exp", "operator_token"})
        self.assertEqual(data["operator_token"], self.token)
        self.assertEqual(data["exp"], int(NOW.timestamp()) + 7000)
        st = os.stat(self.target)
        self.assertEqual(stat.S_IMODE(st.st_mode), 0o600)
        self.assertEqual(st.st_nlink, 1)
        self.assertLess(len(raw), 8192)
        self.assertEqual(drv.read_uat_token(raw, int(NOW.timestamp())), self.token)

    def test_driver_rejects_the_v1_shape(self):
        v1 = json.dumps({"master_token": "x" * 30, "operator_token": self.token}).encode()
        with self.assertRaises(drv.Stop):
            drv.read_uat_token(v1, int(NOW.timestamp()))

    def test_no_secret_in_output(self):
        self.go()
        blob = "\n".join(self.out)
        self.assertNotIn(self.token, blob)
        self.assertNotIn("PWD-SENTINEL", blob)

    def test_master_account_rejected(self):
        with self.assertRaises(mint.Stop):
            self.go(token=op_jwt(pmgm_role=["platform_superadmin"]))
        self.assertFalse(os.path.lexists(self.target))

    def test_short_lifespan_rejected(self):
        with self.assertRaises(mint.Stop):
            self.go(token=op_jwt(exp=int(NOW.timestamp()) + 1800))
        self.assertFalse(os.path.lexists(self.target))

    def test_api_rejection_writes_nothing(self):
        with self.assertRaises(mint.Stop):
            self.go(get_status=401)
        self.assertFalse(os.path.lexists(self.target))

    def test_existing_target_refused_without_replace(self):
        Path(self.target).write_text("x")
        with self.assertRaises(mint.Stop):
            self.go()

    def test_check_only_writes_nothing(self):
        self.go(check_only=True)
        self.assertFalse(os.path.lexists(self.target))

    def test_target_is_the_path_the_driver_checks(self):
        self.assertEqual(mint.TARGET, drv.A0_UAT)

    def test_zero_progress_write_stops_and_leaves_nothing(self):
        real = os.write

        def zero(fd, data):
            return 0
        mint.os.write = zero
        try:
            with self.assertRaises(mint.Stop) as cm:
                self.go()
        finally:
            mint.os.write = real
        self.assertEqual(str(cm.exception), "UATMINT_WRITE_INCOMPLETE")
        self.assertEqual(os.listdir(self.tmp.name), [])

    def test_short_writes_are_completed(self):
        real = os.write

        def short(fd, data):
            return real(fd, bytes(data)[:7])
        mint.os.write = short
        try:
            self.go()
        finally:
            mint.os.write = real
        self.assertEqual(json.loads(Path(self.target).read_bytes())["operator_token"], self.token)

    def test_directory_fsync_failure_after_placement_is_reported_as_uncertain(self):
        real = os.fsync

        def fail_on_dir(fd):
            if stat.S_ISDIR(os.fstat(fd).st_mode):
                raise OSError("boom")
            return real(fd)
        mint.os.fsync = fail_on_dir
        try:
            with self.assertRaises(mint.Stop) as cm:
                self.go()
        finally:
            mint.os.fsync = real
        self.assertEqual(str(cm.exception), "UATMINT_PLACED_DURABILITY_UNCERTAIN")
        st = os.stat(self.target)
        self.assertEqual(stat.S_IMODE(st.st_mode), 0o600)
        self.assertEqual(st.st_nlink, 1)
        self.assertEqual(os.listdir(self.tmp.name), [".qa525-uat-credential"])
        self.assertNotIn(self.token, "\n".join(self.out) + str(cm.exception))

    def test_failed_rollback_after_link_is_uncertain_and_target_is_reported_present(self):
        real = os.unlink

        def failing(path, *a, **k):
            raise OSError("boom")
        mint.os.unlink = failing
        try:
            with self.assertRaises(mint.Stop) as cm:
                self.go()
        finally:
            mint.os.unlink = real
        self.assertEqual(str(cm.exception), "UATMINT_PLACEMENT_AND_TEMP_CLEANUP_UNCERTAIN")
        self.assertTrue(os.path.lexists(self.target))
        self.assertEqual(stat.S_IMODE(os.stat(self.target).st_mode), 0o600)
        left = [n for n in os.listdir(self.tmp.name) if n.startswith(".qa525-uat-credential.tmp-")]
        self.assertEqual(len(left), 1)  # the credential-bearing temp is reported, not hidden

    def test_proven_rollback_after_tmp_unlink_failure_leaves_no_target(self):
        real = os.unlink
        state = {"n": 0}

        def first_fails(path, *a, **k):
            state["n"] += 1
            if state["n"] == 1:
                raise OSError("boom")
            return real(path, *a, **k)
        mint.os.unlink = first_fails
        try:
            with self.assertRaises(mint.Stop) as cm:
                self.go()
        finally:
            mint.os.unlink = real
        self.assertEqual(str(cm.exception), "UATMINT_WRITE_FAILED")
        self.assertFalse(os.path.lexists(self.target))

    def test_temp_cleanup_failure_before_placement_is_reported(self):
        real_write, real_unlink = os.write, os.unlink

        def zero(fd, data):
            return 0

        def no_unlink(path, *a, **k):
            raise OSError("boom")
        mint.os.write, mint.os.unlink = zero, no_unlink
        try:
            with self.assertRaises(mint.Stop) as cm:
                self.go()
        finally:
            mint.os.write, mint.os.unlink = real_write, real_unlink
        self.assertEqual(str(cm.exception), "UATMINT_TEMP_CLEANUP_UNCERTAIN")
        self.assertFalse(os.path.lexists(self.target))

    def test_fd_close_failure_after_error_is_reported_and_temp_still_removed(self):
        real_write, real_close = os.write, os.close
        state = {"first": True}

        def zero(fd, data):
            return 0

        def bad_close(fd):
            if state["first"]:
                state["first"] = False
                real_close(fd)
                raise OSError("boom")
            return real_close(fd)
        mint.os.write, mint.os.close = zero, bad_close
        try:
            with self.assertRaises(mint.Stop) as cm:
                self.go()
        finally:
            mint.os.write, mint.os.close = real_write, real_close
        self.assertEqual(str(cm.exception), "UATMINT_FILE_CLOSE_UNCERTAIN")
        self.assertEqual(os.listdir(self.tmp.name), [])

    def test_clean_success_leaves_only_the_target_and_raises_nothing(self):
        self.go()
        self.assertEqual(os.listdir(self.tmp.name), [".qa525-uat-credential"])

    def test_loopback_connection_goes_to_127_0_0_1_but_verifies_the_public_host(self):
        import unittest.mock as um
        calls = {}

        class Ctx:
            def wrap_socket(self, sock, server_hostname=None):
                calls["hostname"] = server_hostname
                return "tls-sock"
        with um.patch.object(mint.socket, "create_connection", lambda addr, timeout=None: (calls.setdefault("addr", addr), "raw")[1]):
            conn = mint._LoopbackTLS(18444, timeout=5, context=Ctx())
            conn.connect()
        self.assertEqual(calls["addr"], ("127.0.0.1", 18444))
        self.assertEqual(calls["hostname"], mint.HOST)
        self.assertEqual(conn.sock, "tls-sock")

    def test_connection_factory_default_and_loopback(self):
        self.assertIsNone(mint.LOOPBACK_PORT)
        self.assertIs(type(mint._connection()), mint.http.client.HTTPSConnection)
        mint.LOOPBACK_PORT = 18444
        try:
            self.assertIsInstance(mint._connection(), mint._LoopbackTLS)
        finally:
            mint.LOOPBACK_PORT = None

    def test_loopback_port_argument_is_validated(self):
        for bad in (["--operator-user", "a", "--via-loopback-port", "80"],
                    ["--operator-user", "a", "--via-loopback-port", "70000"],
                    ["--remove", "--via-loopback-port", "18444"]):
            self.assertEqual(mint.main(bad), 2)
            self.assertIsNone(mint.LOOPBACK_PORT)

    def test_driver_never_loads_root_schema_uat(self):
        src = (ROOT / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py").read_text()
        self.assertNotIn("root-schema-uat", src)
        self.assertNotIn("schema-uat", "".join(drv.LIB_PINS))

    def test_master_user_argument_is_gone(self):
        with self.assertRaises(SystemExit):
            mint.main(["--master-user", "a", "--operator-user", "b"])


if __name__ == "__main__":
    unittest.main()
