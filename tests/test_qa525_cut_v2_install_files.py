"""Hermetic tests for the pinned file installer (temp dirs, current uid, injected destination map)."""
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
    "inst", pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/operators/qa525-cut-v2-install-files.py")
inst = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inst)


def w(path, data, mode=0o600):
    with open(path, "wb") as f:
        f.write(data)
    os.chmod(path, mode)


class Install(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        root = os.path.realpath(t.name)
        self.stage, self.dst = root + "/stage", root + "/dst"
        os.mkdir(self.stage, 0o700)
        os.mkdir(self.dst, 0o755)
        self.dest = {n: "%s/%s" % (self.dst, n) for n in inst.DEST}
        self.uid = os.geteuid()
        files = []
        for n in inst.DEST:
            data = ("content-" + n).encode()
            w(self.stage + "/" + n, data)
            files.append({"name": n, "sha256": hashlib.sha256(data).hexdigest(), "size": len(data)})
        self.files = files
        self.write_manifest()

    def write_manifest(self):
        raw = json.dumps({"schema": inst.SCHEMA, "files": self.files}, sort_keys=True).encode()
        w(self.stage + "/manifest.json", raw)
        self.msha = hashlib.sha256(raw).hexdigest()

    def run_main(self, sha=None):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = inst.main(["--stage", self.stage, "--manifest-sha256", sha or self.msha], self.uid, self.dest)
        return rc, buf.getvalue()

    def test_pass_installs_all_ten_0600_exclusive(self):
        self.assertEqual(self.run_main(), (0, "INSTALL_PASS 10\n"))
        for n, p in self.dest.items():
            self.assertEqual(open(p, "rb").read(), ("content-" + n).encode())
            self.assertEqual(os.stat(p).st_mode & 0o7777, 0o600)
        self.assertEqual(self.run_main()[1], "INSTALL_STOP INSTALL_DEST_EXISTS\n")

    def test_stops_write_nothing(self):
        cases = {}
        cases["INSTALL_MANIFEST_HASH_MISMATCH"] = self.run_main("0" * 64)[1]
        w(self.stage + "/plan", b"tampered")
        cases["INSTALL_SOURCE_HASH_MISMATCH"] = self.run_main()[1]
        w(self.stage + "/plan", b"content-plan")
        os.chmod(self.stage + "/plan", 0o644)
        cases["INSTALL_SOURCE_UNSAFE"] = self.run_main()[1]
        os.chmod(self.stage + "/plan", 0o600)
        os.symlink(self.stage + "/plan", self.stage + "/lnk")
        os.replace(self.stage + "/lnk", self.stage + "/grants.sh")
        cases["INSTALL_SOURCE_UNSAFE#2"] = self.run_main()[1]
        for k, out in cases.items():
            self.assertTrue(out.startswith("INSTALL_STOP INSTALL_"), k)
        self.assertEqual(os.listdir(self.dst), [])

    def test_manifest_must_be_complete_exact_and_known(self):
        self.files = self.files[:-1]
        self.write_manifest()
        self.assertEqual(self.run_main()[1], "INSTALL_STOP INSTALL_MANIFEST_INCOMPLETE\n")
        self.files.append({"name": "evil", "sha256": "a" * 64, "size": 1})
        self.write_manifest()
        self.assertEqual(self.run_main()[1], "INSTALL_STOP INSTALL_MANIFEST_INVALID\n")
        self.assertEqual(os.listdir(self.dst), [])

    def test_existing_destination_blocks_everything(self):
        w(self.dest["uat-credential"], b"old")
        self.assertEqual(self.run_main()[1], "INSTALL_STOP INSTALL_DEST_EXISTS\n")
        self.assertEqual(os.listdir(self.dst), ["uat-credential"])
        self.assertEqual(open(self.dest["uat-credential"], "rb").read(), b"old")

    def test_unsafe_parent_and_args(self):
        os.chmod(self.dst, 0o777)
        self.assertEqual(self.run_main()[1], "INSTALL_STOP INSTALL_DEST_PARENT_UNSAFE\n")
        os.chmod(self.dst, 0o755)
        for a in ([], ["--stage", "rel", "--manifest-sha256", self.msha], ["--stage", self.stage, "--manifest-sha256", "xx"]):
            buf = io.StringIO()
            with redirect_stdout(buf):
                inst.main(a, self.uid, self.dest)
            self.assertEqual(buf.getvalue(), "INSTALL_STOP INSTALL_ARGS_INVALID\n")

    def test_midway_write_failure_renames_not_deletes(self):
        real = os.write
        calls = []

        def bad(fd, data):
            calls.append(1)
            if len(calls) == 3:
                raise OSError("boom")
            return real(fd, data)
        os.write = bad
        try:
            self.assertEqual(self.run_main()[1], "INSTALL_STOP INSTALL_WRITE_FAILED\n")
        finally:
            os.write = real
        names = os.listdir(self.dst)
        self.assertEqual(len(names), 3)
        self.assertTrue(all(n.endswith(".install-failed") for n in names))

    def test_non_root_refused_with_real_destinations(self):
        if os.geteuid() != 0:
            buf = io.StringIO()
            with redirect_stdout(buf):
                inst.main(["--stage", self.stage, "--manifest-sha256", self.msha])
            self.assertEqual(buf.getvalue(), "INSTALL_STOP INSTALL_ROOT_REQUIRED\n")


if __name__ == "__main__":
    unittest.main()
