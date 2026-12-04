"""Hermetic tests for DRIVER-INSTALL-V2: temp opt dir, fake pins/blobs injected into the generated module."""
import base64
import hashlib
import importlib.util
import io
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


di = load("div2", "qa525-driver-install-v2.py")
bld = load("div2b", "qa525-driver-install-v2-build.py")


def entry(data):
    b = base64.b64encode(data).decode()
    return (hashlib.sha256(data).hexdigest(), len(data), tuple(b[i:i + 76] for i in range(0, len(b), 76)))


def w(path, data, mode=0o644):
    with open(path, "wb") as f:
        f.write(data)
    os.chmod(path, mode)


class V2(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.opt = os.path.realpath(t.name)
        os.chmod(self.opt, 0o755)
        self.base = self.opt + "/" + di.BASE
        os.mkdir(self.base, 0o755)
        os.chmod(self.base, 0o755)
        os.mkdir(self.base + "/lib", 0o755)
        self.libs = {"libA.py": b"a", "libB.py": b"b"}
        for n, d in self.libs.items():
            w(self.base + "/lib/" + n, d)
        self.g6 = b"g6-driver-bytes"
        w(self.base + "/" + di.G6_DRIVER_NAME, self.g6)
        self.old = b"superseded-driver-bytes"
        w(self.base + "/" + di.SUPERSEDED_NAME, self.old)
        self.ev, self.drv = b"evidence-lib", b"v2-driver"
        saved = (di.LIBS, di.BLOBS, di.G6_DRIVER, di._hook, di.SUPERSEDED)
        di.LIBS = {n: hashlib.sha256(d).hexdigest() for n, d in self.libs.items()}
        di.BLOBS = {di.EVIDENCE_NAME: entry(self.ev), di.V2_NAME: entry(self.drv)}
        di.G6_DRIVER = (hashlib.sha256(self.g6).hexdigest(), len(self.g6))
        di.SUPERSEDED = (hashlib.sha256(self.old).hexdigest(), len(self.old))
        self.addCleanup(lambda: (setattr(di, "LIBS", saved[0]), setattr(di, "BLOBS", saved[1]),
                                 setattr(di, "G6_DRIVER", saved[2]), setattr(di, "_hook", saved[3]),
                                 setattr(di, "SUPERSEDED", saved[4])))
        self.uid = os.geteuid()

    def run_mode(self, *a):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = di.main(list(a), self.opt, self.uid)
        return rc, buf.getvalue()

    def bind(self):
        out = self.run_mode("preflight")[1]
        return out.split("bind=")[1].split()[0]

    def test_preflight_apply_rollback_roundtrip(self):
        rc, out = self.run_mode("preflight")
        self.assertEqual(rc, 0)
        self.assertTrue(out.startswith("V2DI_PREFLIGHT_OK bind="))
        b = self.bind()
        self.assertEqual(self.run_mode("apply", b)[0], 0)
        self.assertEqual(open(self.base + "/" + di.V2_NAME, "rb").read(), self.drv)
        self.assertEqual(open(self.base + "/lib/" + di.EVIDENCE_NAME, "rb").read(), self.ev)
        self.assertEqual(open(self.base + "/" + di.G6_DRIVER_NAME, "rb").read(), self.g6)  # G6 driver untouched
        self.assertEqual(oct(os.stat(self.base + "/" + di.V2_NAME).st_mode & 0o7777), "0o644")
        self.assertEqual(self.run_mode("apply", b)[1], "V2DI_STOP BASE_LISTING_UNEXPECTED\n")
        self.assertEqual(self.run_mode("rollback", b)[0], 0)
        self.assertEqual(sorted(os.listdir(self.base)), sorted([di.G6_DRIVER_NAME, di.SUPERSEDED_NAME, "lib", di.V2_NAME + di.SUFFIX_RB]))
        self.assertEqual(open(self.base + "/" + di.G6_DRIVER_NAME, "rb").read(), self.g6)

    def test_bind_mismatch_and_args(self):
        self.assertEqual(self.run_mode("apply", "1:2")[1], "V2DI_STOP BIND_MISMATCH\n")
        for a in ([], ["apply"], ["preflight", "x"], ["nope"]):
            self.assertEqual(self.run_mode(*a)[1], "V2DI_STOP ARGS_INVALID\n")
        self.assertEqual(os.listdir(self.base + "/lib").__len__(), 2)

    def test_state_defects_stop_before_any_write(self):
        w(self.base + "/" + di.G6_DRIVER_NAME, b"tampered")
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP INSTALLED_STATE_UNEXPECTED\n")
        w(self.base + "/" + di.G6_DRIVER_NAME, b"x" * len(self.g6))
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP G6_DRIVER_HASH_MISMATCH\n")
        w(self.base + "/" + di.G6_DRIVER_NAME, self.g6)
        w(self.base + "/lib/libA.py", b"evil")
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP LIB_HASH_MISMATCH\n")
        w(self.base + "/lib/libA.py", b"a")
        w(self.base + "/lib/extra.py", b"x")
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP LIB_LISTING_UNEXPECTED\n")
        os.remove(self.base + "/lib/extra.py")
        w(self.base + "/stray", b"x")
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP BASE_LISTING_UNEXPECTED\n")
        os.remove(self.base + "/stray")
        self.assertEqual(sorted(os.listdir(self.base)), sorted([di.G6_DRIVER_NAME, di.SUPERSEDED_NAME, "lib"]))

    def test_superseded_driver_is_pinned_and_required(self):
        w(self.base + "/" + di.SUPERSEDED_NAME, b"x" * len(self.old))
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP SUPERSEDED_HASH_MISMATCH\n")
        w(self.base + "/" + di.SUPERSEDED_NAME, b"short")
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP INSTALLED_STATE_UNEXPECTED\n")
        os.remove(self.base + "/" + di.SUPERSEDED_NAME)
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP BASE_LISTING_UNEXPECTED\n")
        w(self.base + "/" + di.SUPERSEDED_NAME, self.old)
        self.assertEqual(self.run_mode("preflight")[0], 0)
        self.assertEqual(open(self.base + "/" + di.SUPERSEDED_NAME, "rb").read(), self.old)

    def test_real_installer_pins_the_recorded_upgrade_listing(self):
        gen = load("divgen2", "qa525-driver-install-v2.py")
        self.assertEqual(gen.SUPERSEDED_NAME, "qa525-manual-cut-e5c40d3a.py.superseded-c9cd98c7")
        self.assertEqual(gen.SUPERSEDED, ("c9cd98c7d2d0ab588655550e8a841f01f65f1887673ff585e7f6ad5221e91962", 51347))

    def test_fault_after_evidence_renames_never_deletes(self):
        b = self.bind()

        def boom(stage):
            if stage == "after-evidence":
                raise OSError("boom")
        di._hook = boom
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V2DI_STOP APPLY_FAILED_"), out)
        self.assertIn(di.EVIDENCE_NAME + di.SUFFIX_FAIL, os.listdir(self.base + "/lib"))
        self.assertNotIn(di.V2_NAME, os.listdir(self.base))
        self.assertEqual(open(self.base + "/" + di.G6_DRIVER_NAME, "rb").read(), self.g6)

    def test_blob_integrity(self):
        di.BLOBS[di.V2_NAME] = (di.BLOBS[di.V2_NAME][0], 3, di.BLOBS[di.V2_NAME][2])
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP BLOB_HASH_MISMATCH\n")
        di.BLOBS = {}
        self.assertEqual(self.run_mode("preflight")[1], "V2DI_STOP BLOB_NOT_EMBEDDED\n")

    def test_non_root_refused_with_real_parent(self):
        if os.geteuid() != 0:
            buf = io.StringIO()
            with redirect_stdout(buf):
                di.main(["preflight"])
            self.assertEqual(buf.getvalue(), "V2DI_STOP ROOT_REQUIRED\n")


class GeneratedFileInSync(unittest.TestCase):
    def test_generated_installer_embeds_the_historical_installed_driver_and_real_pins(self):
        """The v2 installer is CONSUMED and pinned to the driver that was installed (f1d87d84); the repo driver has moved on
        (corrected A0 lock inventory, installed by DRIVER-INSTALL-V3), so it is no longer rebuilt from the current driver file."""
        gen = load("divgen", "qa525-driver-install-v2.py")
        self.assertEqual(gen.G6_DRIVER, ("0ff26bf6c0637e9ea45e05086ba7744395c090aee3030d45018983e03f1fdccb", 52675))
        self.assertEqual(len(gen.LIBS), 11)
        gen.blob(gen.V2_NAME)
        gen.blob(gen.EVIDENCE_NAME)
        self.assertEqual(gen.BLOBS[gen.V2_NAME][:2], ("f1d87d84691946611890f42b6175ecf0beadafb6dfda07613a10efccdd8f95f7", 88297))
        self.assertEqual(gen.BLOBS[gen.EVIDENCE_NAME][:2], ("add8e206d12a5814612db0e77e9438d4a885520c724e1714734b8e5ef4697f32", 8917))


if __name__ == "__main__":
    unittest.main()
