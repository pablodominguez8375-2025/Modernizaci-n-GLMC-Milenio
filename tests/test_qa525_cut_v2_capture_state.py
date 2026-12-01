"""Hermetic tests: the state capture never emits a secret value and records only booleans/fingerprints/hashes."""
import base64
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import tempfile
import unittest
from contextlib import redirect_stdout

spec = importlib.util.spec_from_file_location(
    "st", pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/operators/qa525-cut-v2-capture-state-ro.py")
st = importlib.util.module_from_spec(spec)
spec.loader.exec_module(st)
SECRET = base64.b64encode(bytes(range(1, 33))).decode()
DIGEST = "0123456789abcdef" * 4
CID = "a" * 64


class State(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.d = os.path.realpath(t.name)
        self.base = self.d + "/base"
        os.makedirs(self.base + "/lib")
        pathlib.Path(self.base + "/driver.py").write_bytes(b"driver")
        pathlib.Path(self.base + "/lib/libA.py").write_bytes(b"a")
        self.dests = [self.d + "/p1", self.d + "/p2"]
        pathlib.Path(self.dests[0]).write_text("x")
        self.env = ["PATH=/bin", "InitialLoad__ApplyEnabled=false", "InitialLoad__ReceiptSecret=" + SECRET,
                    "InitialLoad__ExternalApprovalDigest=" + DIGEST, "InitialLoad__MasterSubject=master-sub",
                    "InitialLoad__MasterIssuer=https://kc.example.invalid/realms/x", "Authentication__Authority=https://kc.example.invalid/realms/x",
                    "SOME_OTHER_SECRET=topsecret-value"]

    def run_fn(self, argv):
        if argv[1] == "ps":
            return 0, (CID + "\n").encode()
        return 0, json.dumps(self.env).encode()

    def go(self, out=None):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = st.main(["--project", "p", "--api-service", "api", "--out", out or self.d + "/state.json"],
                         {"run": self.run_fn, "base": self.base, "dests": self.dests, "uid": os.geteuid(), "allow_nonroot": True})
        return rc, buf.getvalue()

    def test_pass_records_only_booleans_fingerprints_and_hashes_never_values(self):
        rc, out = self.go()
        raw = pathlib.Path(self.d + "/state.json").read_bytes()
        self.assertEqual((rc, out), (0, "STATE_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest()))
        text = raw.decode()
        for forbidden in (SECRET, DIGEST, "master-sub", "topsecret-value", "kc.example.invalid"):
            self.assertNotIn(forbidden, text)
        rec = json.loads(text)
        self.assertEqual(rec["api"]["apply_enabled"], "false")
        self.assertEqual(rec["api"]["receipt_secret"], {"present": True, "valid_form": True})
        self.assertTrue(rec["api"]["external_approval_digest"]["valid_hex64"])
        self.assertEqual(rec["api"]["master_subject_sha256"], hashlib.sha256(b"master-sub").hexdigest())
        self.assertTrue(rec["api"]["authority_matches_master_issuer"])
        self.assertEqual([p["exists"] for p in rec["paths"]], [True, False])
        self.assertEqual({x["name"] for x in rec["lib"]}, {"libA.py"})
        self.assertEqual(oct(os.stat(self.d + "/state.json").st_mode & 0o777), "0o600")

    def test_absent_and_invalid_settings_are_reported_not_hidden(self):
        self.env = ["InitialLoad__ReceiptSecret=%%%bad", "InitialLoad__ExternalApprovalDigest=XYZ"]
        self.go()
        api = json.loads(pathlib.Path(self.d + "/state.json").read_text())["api"]
        self.assertEqual(api["apply_enabled"], "absent")
        self.assertEqual(api["receipt_secret"], {"present": True, "valid_form": False})
        self.assertFalse(api["external_approval_digest"]["valid_hex64"])
        self.assertIsNone(api["master_subject_sha256"])

    def test_stops_are_fixed_codes(self):
        self.assertEqual(self.go()[0], 0)
        self.assertEqual(self.go()[1], "STATE_STOP STATE_OUT_EXISTS_OR_UNWRITABLE\n")
        self.assertEqual(st.main(["x"], {"allow_nonroot": True}), 1)
        buf = io.StringIO()
        with redirect_stdout(buf):
            st.main(["--project", "p", "--api-service", "api", "--out", self.d + "/o2"],
                    {"run": lambda a: (0, b"\n"), "base": self.base, "dests": self.dests, "uid": os.geteuid(), "allow_nonroot": True})
        self.assertEqual(buf.getvalue(), "STATE_STOP STATE_CONTAINER_AMBIGUOUS\n")


if __name__ == "__main__":
    unittest.main()
