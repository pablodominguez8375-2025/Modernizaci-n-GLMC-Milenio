"""Hermetic tests for the extra/manifest builders; outputs must be accepted by the driver's and installer's own loaders."""
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import tempfile
import unittest
from contextlib import redirect_stdout

OPS = pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/operators"


def load(name, file):
    s = importlib.util.spec_from_file_location(name, OPS / file)
    m = importlib.util.module_from_spec(s)
    s.loader.exec_module(m)
    return m


bd = load("bd", "qa525-cut-v2-build-data.py")
drv = load("bdrv", "qa525-manual-cut-e5c40d3a-v2.py")
inst = load("binst", "qa525-cut-v2-install-files.py")
H = lambda c: c * 64  # noqa: E731


def valid_extra():
    return {"schema": drv.EXTRA_SCHEMA, "layout_sha256": H("a"), "uat_spec_sha256": H("b"),
            "evidence_pins": {n: "sha256:" + H("c") for n in drv.EVIDENCE_NAMES},
            "evidence_paths": {n: "/root/ev/%s.json" % n for n in drv.EVIDENCE_NAMES},
            "g6_expected": {"archive_sha256": "sha256:" + H("d"), "offhost_sha256": "sha256:" + H("e"),
                            "restic_repo_id": H("f"), "key_epoch": "1" * 32}, "archive_epoch": 1796000000}


class Build(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.d = os.path.realpath(t.name)

    def run_main(self, *a):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = bd.main(list(a))
        return rc, buf.getvalue()

    def test_extra_is_canonical_and_accepted_by_the_driver(self):
        src = self.d + "/in.json"
        pathlib.Path(src).write_text(json.dumps(valid_extra(), indent=2))  # arbitrary formatting in, canonical out
        rc, out = self.run_main("extra", src, self.d + "/extra")
        raw = pathlib.Path(self.d + "/extra").read_bytes()
        self.assertEqual((rc, out), (0, "BUILD_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest()))
        self.assertEqual(drv.load_extra(raw, hashlib.sha256(raw).hexdigest())["archive_epoch"], 1796000000)
        self.assertTrue(raw.endswith(b"\n") and b" " not in raw)
        self.assertEqual(self.run_main("extra", src, self.d + "/extra")[1], "BUILD_STOP BUILD_OUT_EXISTS_OR_UNWRITABLE\n")

    def test_extra_defects_are_rejected_without_output(self):
        for mut in (lambda e: e.pop("archive_epoch"), lambda e: e.update(extra=1),
                    lambda e: e["g6_expected"].update(key_epoch="zz"), lambda e: e["evidence_paths"].update(review="rel/x")):
            e = valid_extra()
            mut(e)
            pathlib.Path(self.d + "/in.json").write_text(json.dumps(e))
            self.assertEqual(self.run_main("extra", self.d + "/in.json", self.d + "/o")[1],
                             "BUILD_STOP BUILD_EXTRA_REJECTED_BY_DRIVER\n")
        pathlib.Path(self.d + "/in.json").write_text("not json")
        self.assertEqual(self.run_main("extra", self.d + "/in.json", self.d + "/o")[1], "BUILD_STOP BUILD_INPUT_INVALID\n")
        self.assertFalse(os.path.exists(self.d + "/o"))

    def test_manifest_matches_staged_files_and_installer_accepts_it(self):
        stage = self.d + "/stage"
        os.mkdir(stage)
        for n in inst.DEST:
            p = pathlib.Path(stage, n)
            p.write_bytes(("c-" + n).encode())
            os.chmod(p, 0o600)
        rc, out = self.run_main("manifest", stage, stage + "/manifest.json")
        self.assertEqual(rc, 0)
        raw = pathlib.Path(stage + "/manifest.json").read_bytes()
        self.assertEqual(out, "BUILD_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest())
        files = inst.load_manifest(stage, hashlib.sha256(raw).hexdigest(), os.geteuid())
        self.assertEqual({f["name"] for f in files}, set(inst.DEST))

    def test_manifest_missing_file_and_bad_args(self):
        stage = self.d + "/stage"
        os.mkdir(stage)
        self.assertEqual(self.run_main("manifest", stage, self.d + "/m")[1], "BUILD_STOP BUILD_STAGE_FILE_MISSING\n")
        for a in ([], ["extra"], ["nope", "a", "b"]):
            self.assertEqual(self.run_main(*a)[1], "BUILD_STOP BUILD_ARGS_INVALID\n")


if __name__ == "__main__":
    unittest.main()
