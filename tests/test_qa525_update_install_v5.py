"""Hermetic tests for UPDATE-INSTALL-V5 (one installer: v5 driver + simplified updater): temp opt dir, fake pins/blobs."""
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


ui = load("uiv5", "qa525-update-install-v5.py")
bld = load("uiv5b", "qa525-update-install-v5-build.py")


def entry(data):
    b = base64.b64encode(data).decode()
    return (hashlib.sha256(data).hexdigest(), len(data), tuple(b[i:i + 76] for i in range(0, len(b), 76)))


def w(path, data, mode=0o644):
    with open(path, "wb") as f:
        f.write(data)
    os.chmod(path, mode)


class V5(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.opt = os.path.realpath(t.name)
        os.chmod(self.opt, 0o755)
        self.base = self.opt + "/" + ui.BASE
        os.mkdir(self.base, 0o755)
        os.chmod(self.base, 0o755)
        os.mkdir(self.base + "/lib", 0o755)
        libs = {"libA.py": b"a", "libB.py": b"b"}
        for n, d in libs.items():
            w(self.base + "/lib/" + n, d)
        files = {"G6_DRIVER": (ui.G6_DRIVER_NAME, b"g6"), "SUPERSEDED": (ui.SUPERSEDED_NAME, b"old"),
                 "V2": (ui.V2_NAME, b"v2"), "V3_OLD": (ui.V3_OLD_NAME, b"v3"), "V4": (ui.V4_NAME, b"v4-cut-20261204")}
        ev = b"evidence"
        w(self.base + "/lib/" + ui.EVIDENCE_NAME, ev)
        names = ("LIBS", "BLOBS", "EVIDENCE", "_hook", "_os_fsync") + tuple(files)
        saved = {n: getattr(ui, n) for n in names}
        self.addCleanup(lambda: [setattr(ui, n, v) for n, v in saved.items()])
        for const, (name, data) in files.items():
            w(self.base + "/" + name, data)
            setattr(ui, const, (hashlib.sha256(data).hexdigest(), len(data)))
        ui.LIBS = {n: hashlib.sha256(d).hexdigest() for n, d in libs.items()}
        ui.EVIDENCE = (hashlib.sha256(ev).hexdigest(), len(ev))
        self.v5, self.upd = b"v5-driver", b"updater"
        ui.BLOBS = {ui.V5_NAME: entry(self.v5), ui.UPDATER_NAME: entry(self.upd)}
        self.uid = os.geteuid()

    def run_mode(self, *a):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = ui.main(list(a), self.opt, self.uid)
        return rc, buf.getvalue()

    def bind(self):
        return self.run_mode("preflight")[1].split("bind=")[1].split()[0]

    def read(self, name):
        with open(self.base + "/" + name, "rb") as f:
            return f.read()

    def test_preflight_apply_rollback(self):
        rc, out = self.run_mode("preflight")
        self.assertEqual(rc, 0)
        self.assertTrue(out.startswith("V5UI_PREFLIGHT_OK bind="))
        bind = self.bind()
        rc, out = self.run_mode("apply", bind)
        self.assertEqual((rc, out.split()[0]), (0, "V5UI_APPLY_OK"))
        self.assertEqual((self.read(ui.V5_NAME), self.read(ui.UPDATER_NAME)), (self.v5, self.upd))
        self.assertEqual(oct(os.stat(self.base + "/" + ui.UPDATER_NAME).st_mode & 0o777), "0o644")
        self.assertEqual(self.read(ui.V4_NAME), b"v4-cut-20261204")  # never touched
        self.assertEqual(self.run_mode("apply", bind)[1], "V5UI_STOP BASE_LISTING_UNEXPECTED\n")
        st = os.stat(self.base)
        rc, out = self.run_mode("rollback", "%d:%d" % (st.st_dev, st.st_ino))
        self.assertEqual(rc, 0)
        self.assertIn(ui.UPDATER_NAME + ui.SUFFIX_RB, out)
        self.assertFalse(os.path.exists(self.base + "/" + ui.V5_NAME))
        self.assertEqual(self.read(ui.V5_NAME + ui.SUFFIX_RB), self.v5)

    def test_failure_after_driver_moves_aside_only_what_this_run_created(self):
        def hook(stage):
            if stage == "after-updater":
                raise OSError("boom /root/x")
        ui._hook = hook
        rc, out = self.run_mode("apply", self.bind())
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V5UI_STOP APPLY_FAILED_IO_MOVED_"))
        self.assertNotIn("/root", out)
        left = sorted(os.listdir(self.base))
        self.assertIn(ui.V5_NAME + ui.SUFFIX_FAIL, left)
        self.assertIn(ui.UPDATER_NAME + ui.SUFFIX_FAIL, left)
        self.assertNotIn(ui.V5_NAME, left)
        self.assertEqual(self.read(ui.V4_NAME), b"v4-cut-20261204")

    def test_installed_state_is_pinned(self):
        w(self.base + "/" + ui.V4_NAME, b"v4-cut-20261205")  # same size, other bytes
        self.assertEqual(self.run_mode("preflight")[1], "V5UI_STOP V4_HASH_MISMATCH\n")
        w(self.base + "/" + ui.V4_NAME, b"v4-cut-20261204")
        w(self.base + "/" + ui.UPDATER_NAME, b"x")
        self.assertEqual(self.run_mode("preflight")[1], "V5UI_STOP BASE_LISTING_UNEXPECTED\n")
        os.unlink(self.base + "/" + ui.UPDATER_NAME)
        self.assertEqual(self.run_mode("apply", "1:2")[1], "V5UI_STOP BIND_MISMATCH\n")
        self.assertEqual(self.run_mode("apply")[1], "V5UI_STOP ARGS_INVALID\n")

    def test_blob_integrity(self):
        ui.BLOBS[ui.UPDATER_NAME] = (ui.BLOBS[ui.UPDATER_NAME][0], 3, ui.BLOBS[ui.UPDATER_NAME][2])
        self.assertEqual(self.run_mode("preflight")[1], "V5UI_STOP BLOB_HASH_MISMATCH\n")


class GeneratedFileInSync(unittest.TestCase):
    def test_generated_installer_equals_builder_output_and_pins(self):
        gen = load("uiv5gen", "qa525-update-install-v5.py")
        out = bld.build((OPS / "qa525-update-install-v5.template.py").read_text(), OPS / bld.DRIVER_FILE,
                        OPS / bld.EVIDENCE_SRC, OPS / bld.UPDATER_FILE)
        self.assertEqual((OPS / "qa525-update-install-v5.py").read_text(), out)
        frozen = (OPS / "qa525-manual-cut-e5c40d3a-v4.frozen.py").read_bytes()
        self.assertEqual(gen.V4, (hashlib.sha256(frozen).hexdigest(), len(frozen)))  # = the driver of the 2026-12-04 cut
        self.assertEqual(gen.BLOBS[gen.V5_NAME][0],
                         hashlib.sha256((OPS / "qa525-manual-cut-e5c40d3a-v2.py").read_bytes()).hexdigest())
        self.assertEqual(gen.BLOBS[gen.UPDATER_NAME][0],
                         hashlib.sha256((OPS / "qa525-qa-update-simple.py").read_bytes()).hexdigest())
        v4gen = load("div4gen_for_v5", "qa525-driver-install-v4.py")
        for const in ("G6_DRIVER", "V2", "V3_OLD", "EVIDENCE", "SUPERSEDED", "LIBS"):
            self.assertEqual(getattr(gen, const), getattr(v4gen, const), const)

    def test_updater_loads_the_driver_this_installer_writes(self):
        upd = load("upd_for_v5", "qa525-qa-update-simple.py")
        self.assertEqual((upd.DRIVER_NAME, upd.DRIVER_DIR), (ui.V5_NAME, ui.OPT_PARENT + "/" + ui.BASE))


if __name__ == "__main__":
    unittest.main()
