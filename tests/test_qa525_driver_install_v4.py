"""Hermetic tests for DRIVER-INSTALL-V4: temp opt dir, fake pins/blobs injected into the generated module."""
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


di = load("div4", "qa525-driver-install-v4.py")
bld = load("div4b", "qa525-driver-install-v4-build.py")


def entry(data):
    b = base64.b64encode(data).decode()
    return (hashlib.sha256(data).hexdigest(), len(data), tuple(b[i:i + 76] for i in range(0, len(b), 76)))


def w(path, data, mode=0o644):
    with open(path, "wb") as f:
        f.write(data)
    os.chmod(path, mode)


class V4(unittest.TestCase):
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
        self.ev, self.v2, self.v3 = b"evidence-lib", b"v2-driver", b"v3-driver"
        w(self.base + "/lib/" + di.EVIDENCE_NAME, self.ev)
        self.g6, self.old = b"g6-driver-bytes", b"superseded-driver-bytes"
        w(self.base + "/" + di.G6_DRIVER_NAME, self.g6)
        w(self.base + "/" + di.SUPERSEDED_NAME, self.old)
        w(self.base + "/" + di.V2_NAME, self.v2)
        self.v3old = b"v3-old-driver-bytes"
        w(self.base + "/" + di.V3_OLD_NAME, self.v3old)
        names = ("_os_open", "LIBS", "BLOBS", "G6_DRIVER", "_hook", "SUPERSEDED", "V2", "EVIDENCE", "_os_write", "_os_close", "_os_fsync", "V3_OLD")
        saved = {n: getattr(di, n) for n in names}
        di.LIBS = {n: hashlib.sha256(d).hexdigest() for n, d in self.libs.items()}
        di.BLOBS = {di.V3_NAME: entry(self.v3)}
        di.G6_DRIVER = (hashlib.sha256(self.g6).hexdigest(), len(self.g6))
        di.SUPERSEDED = (hashlib.sha256(self.old).hexdigest(), len(self.old))
        di.V2 = (hashlib.sha256(self.v2).hexdigest(), len(self.v2))
        di.EVIDENCE = (hashlib.sha256(self.ev).hexdigest(), len(self.ev))
        di.V3_OLD = (hashlib.sha256(self.v3old).hexdigest(), len(self.v3old))
        self.addCleanup(lambda: [setattr(di, n, v) for n, v in saved.items()])
        self.uid = os.geteuid()
        self._real_rename, self._real_fsync = di._rename, di._os_fsync

    def run_mode(self, *a):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = di.main(list(a), self.opt, self.uid)
        return rc, buf.getvalue()

    def bind(self):
        return self.run_mode("preflight")[1].split("bind=")[1].split()[0]

    def listing(self):
        return sorted(os.listdir(self.base))

    def test_preflight_apply_rollback_roundtrip_installs_exactly_one_file(self):
        rc, out = self.run_mode("preflight")
        self.assertEqual(rc, 0)
        self.assertTrue(out.startswith("V4DI_PREFLIGHT_OK bind="))
        before = {n: open(self.base + "/" + n, "rb").read() for n in (di.G6_DRIVER_NAME, di.SUPERSEDED_NAME, di.V2_NAME)}
        b = self.bind()
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 0, out)
        self.assertTrue(out.startswith("V4DI_APPLY_OK "))
        self.assertEqual(open(self.base + "/" + di.V3_NAME, "rb").read(), self.v3)
        self.assertEqual(oct(os.stat(self.base + "/" + di.V3_NAME).st_mode & 0o7777), "0o644")
        self.assertEqual(self.listing(), sorted(["lib", di.G6_DRIVER_NAME, di.SUPERSEDED_NAME, di.V2_NAME, di.V3_OLD_NAME, di.V3_NAME]))
        self.assertEqual(sorted(os.listdir(self.base + "/lib")), sorted(list(self.libs) + [di.EVIDENCE_NAME]))
        for n, d in before.items():
            self.assertEqual(open(self.base + "/" + n, "rb").read(), d)  # nothing else touched
        self.assertEqual(self.run_mode("apply", b)[1], "V4DI_STOP BASE_LISTING_UNEXPECTED\n")  # never overwrites
        self.assertEqual(self.run_mode("rollback", b)[0], 0)
        self.assertEqual(self.listing(), sorted(["lib", di.G6_DRIVER_NAME, di.SUPERSEDED_NAME, di.V2_NAME, di.V3_OLD_NAME, di.V3_NAME + di.SUFFIX_RB]))

    def test_bind_mismatch_and_args(self):
        self.assertEqual(self.run_mode("apply", "1:2")[1], "V4DI_STOP BIND_MISMATCH\n")
        for a in ([], ["apply"], ["preflight", "x"], ["nope"]):
            self.assertEqual(self.run_mode(*a)[1], "V4DI_STOP ARGS_INVALID\n")
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_state_defects_stop_before_any_write(self):
        cases = [
            (self.base + "/" + di.V2_NAME, b"x" * len(self.v2), "V2_HASH_MISMATCH"),
            (self.base + "/" + di.V2_NAME, b"short", "INSTALLED_STATE_UNEXPECTED"),
            (self.base + "/lib/" + di.EVIDENCE_NAME, b"y" * len(self.ev), "EVIDENCE_HASH_MISMATCH"),
            (self.base + "/" + di.G6_DRIVER_NAME, b"x" * len(self.g6), "G6_DRIVER_HASH_MISMATCH"),
            (self.base + "/" + di.SUPERSEDED_NAME, b"x" * len(self.old), "SUPERSEDED_HASH_MISMATCH"),
            (self.base + "/lib/libA.py", b"evil", "LIB_HASH_MISMATCH"),
            (self.base + "/lib/extra.py", b"x", "LIB_LISTING_UNEXPECTED"),
            (self.base + "/stray", b"x", "BASE_LISTING_UNEXPECTED"),
        ]
        for path, data, code in cases:
            orig = open(path, "rb").read() if os.path.exists(path) else None
            w(path, data)
            self.assertEqual(self.run_mode("preflight")[1], "V4DI_STOP %s\n" % code, path)
            if orig is None:
                os.remove(path)
            else:
                w(path, orig)
        self.assertEqual(self.run_mode("preflight")[0], 0)
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_v3_target_present_or_v2_missing_stops(self):
        w(self.base + "/" + di.V3_NAME, b"already")
        self.assertEqual(self.run_mode("preflight")[1], "V4DI_STOP BASE_LISTING_UNEXPECTED\n")
        os.remove(self.base + "/" + di.V3_NAME)
        os.remove(self.base + "/" + di.V2_NAME)
        self.assertEqual(self.run_mode("preflight")[1], "V4DI_STOP BASE_LISTING_UNEXPECTED\n")

    def test_fault_after_driver_renames_never_deletes(self):
        b = self.bind()

        def boom(stage):
            if stage == "after-driver":
                raise OSError("boom")
        di._hook = boom
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))
        self.assertEqual(open(self.base + "/" + di.V2_NAME, "rb").read(), self.v2)

    def assert_failed_aside(self, rc, out):
        self.assertEqual(rc, 1, out)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))
        moved = self.base + "/" + di.V3_NAME + di.SUFFIX_FAIL
        st = os.stat(moved)
        self.assertEqual((st.st_nlink, oct(st.st_mode & 0o7777)), (1, "0o644"))
        self.assertEqual(open(self.base + "/" + di.V2_NAME, "rb").read(), self.v2)

    def test_every_post_create_failure_moves_the_partial_file_aside(self):
        for stage in ("after-create", "after-fchmod", "after-write", "after-fsync"):
            with self.subTest(stage=stage):
                b = self.bind()

                def boom(s, stage=stage):
                    if s == stage:
                        raise OSError("boom")
                di._hook = boom
                self.assert_failed_aside(*self.run_mode("apply", b))
                di._hook = lambda s: None
                os.rename(self.base + "/" + di.V3_NAME + di.SUFFIX_FAIL, self.base + "/moved-%s" % stage)
                os.remove(self.base + "/moved-%s" % stage)

    def test_zero_progress_and_short_writes(self):
        b = self.bind()
        real = os.write
        di._os_write = lambda fd, data: 0
        self.assert_failed_aside(*self.run_mode("apply", b))
        os.remove(self.base + "/" + di.V3_NAME + di.SUFFIX_FAIL)
        di._os_write = lambda fd, data: real(fd, bytes(data)[:2])  # short writes still complete through the loop
        try:
            rc, out = self.run_mode("apply", b)
            self.assertEqual(rc, 0, out)
            self.assertEqual(open(self.base + "/" + di.V3_NAME, "rb").read(), self.v3)
        finally:
            di._os_write = real

    def test_close_failure_is_classified(self):
        b = self.bind()
        real = os.close
        calls = {"n": 0}

        def bad_close(fd):
            calls["n"] += 1
            real(fd)
            raise OSError("close failed")
        di._os_close = bad_close
        try:
            self.assert_failed_aside(*self.run_mode("apply", b))
        finally:
            di._os_close = real
        self.assertEqual(calls["n"], 1)

    def test_interrupt_after_creation_still_moves_the_file_aside(self):
        b = self.bind()

        def interrupt(s):
            if s == "after-write":
                raise KeyboardInterrupt()
        di._hook = interrupt
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_INTERRUPTED_MOVED_"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def _arm_rename(self, exc_factory):
        real = di._rename
        self.addCleanup(setattr, di, "_rename", real)

        def bad(pfd, src, dst):
            raise exc_factory()
        di._rename = bad

    def test_interrupt_right_after_the_kernel_created_the_file_is_still_tracked(self):
        b = self.bind()
        real = di._os_open

        def create_then_interrupt(name, flags, mode, dfd):
            fd = real(name, flags, mode, dfd)
            os.close(fd)
            raise KeyboardInterrupt()
        di._os_open = create_then_interrupt
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_INTERRUPTED_MOVED_"), out)
        self.assertIn(di.V3_NAME + ":MOVED_OWNER_UNCERTAIN", out)
        self.assertNotIn("MOVED_NONE", out)
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))

    def test_interrupt_before_the_kernel_created_anything_reports_not_created(self):
        b = self.bind()

        def interrupt_before(name, flags, mode, dfd):
            raise KeyboardInterrupt()
        di._os_open = interrupt_before
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertIn(di.V3_NAME + ":NOT_CREATED", out)
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_definitive_open_failure_never_touches_a_preexisting_target(self):
        b = self.bind()

        def race(stage):  # the file appears after apply() verified the listing, before it creates the target
            if stage == "before-write":
                w(self.base + "/" + di.V3_NAME, b"someone elses file")
        di._hook = race
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_IO_MOVED_NONE"), out)
        self.assertEqual(open(self.base + "/" + di.V3_NAME, "rb").read(), b"someone elses file")
        self.assertNotIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))

    def test_interrupt_inside_recovery_rename_is_reported_not_raised(self):
        b = self.bind()
        di._hook = lambda s: (_ for _ in ()).throw(OSError("boom")) if s == "after-write" else None
        self._arm_rename(KeyboardInterrupt)
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_IO_MOVED_"), out)
        self.assertIn(di.V3_NAME + ":RENAME_UNCERTAIN", out)
        self.assertNotIn("Traceback", out)
        self.assertEqual(out.count("\n"), 1)

    def test_interrupt_inside_recovery_fsync_is_reported_as_uncertain(self):
        b = self.bind()
        di._hook = lambda s: (_ for _ in ()).throw(OSError("boom")) if s == "after-write" else None

        def interrupt_fsync(fd):
            raise KeyboardInterrupt()
        di._os_fsync = interrupt_fsync
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.rstrip().endswith("DIR_FSYNC_UNCERTAIN"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_unknown_error_inside_recovery_rename_is_uncertain(self):
        b = self.bind()
        di._hook = lambda s: (_ for _ in ()).throw(OSError("boom")) if s == "after-write" else None
        self._arm_rename(lambda: RuntimeError("weird"))
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertIn(di.V3_NAME + ":RENAME_UNCERTAIN", out)

    def test_rollback_interrupt_or_failure_in_rename_and_fsync_has_explicit_states(self):
        b = self.bind()
        self.assertEqual(self.run_mode("apply", b)[0], 0)
        self._arm_rename(KeyboardInterrupt)
        rc, out = self.run_mode("rollback", b)
        self.assertEqual((rc, out.startswith("V4DI_STOP ROLLBACK_RENAME_UNCERTAIN_")), (1, True), out)
        self.assertIn(di.V3_NAME, os.listdir(self.base))
        di._rename = self._real_rename
        for exc in (KeyboardInterrupt, lambda: OSError("fs")):
            with self.subTest(exc=exc):
                def bad_fsync(fd, exc=exc):
                    raise exc()
                di._os_fsync = bad_fsync
                rc, out = self.run_mode("rollback", b)
                self.assertEqual(rc, 1)
                self.assertEqual(out.strip(), "V4DI_STOP ROLLBACK_MOVED_%s_DIR_FSYNC_UNCERTAIN" % (di.V3_NAME + di.SUFFIX_RB))
                self.assertNotIn(di.V3_NAME, os.listdir(self.base))
                os.rename(self.base + "/" + di.V3_NAME + di.SUFFIX_RB, self.base + "/" + di.V3_NAME)  # restore for next subtest
                di._os_fsync = self._real_fsync

    def test_interrupt_outside_recovery_gives_fixed_line_without_traceback(self):
        def interrupt(s):
            raise KeyboardInterrupt()
        di._hook = interrupt
        rc, out = self.run_mode("preflight")
        self.assertEqual(rc, 0)  # preflight has no hook; guard against a vacuous test
        b = self.bind()
        di._hook = lambda s: None
        real = di.blob
        self.addCleanup(setattr, di, "blob", real)
        di.blob = lambda n: (_ for _ in ()).throw(KeyboardInterrupt())
        rc, out = self.run_mode("apply", b)
        self.assertEqual((rc, out), (1, "V4DI_STOP INTERRUPTED\n"))

    def test_directory_fsync_failure_after_move_is_reported_as_uncertain(self):
        b = self.bind()
        real = os.fsync
        di._hook = lambda s: (_ for _ in ()).throw(OSError("boom")) if s == "after-fsync" else None

        def bad_dir_fsync(fd):
            raise OSError("dir fsync failed")
        di._os_fsync = bad_dir_fsync
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_FAILED_IO_MOVED_"), out)
        self.assertTrue(out.rstrip().endswith("DIR_FSYNC_UNCERTAIN"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_post_apply_verification_failure_moves_the_file_aside(self):
        b = self.bind()

        def tamper(s):
            if s == "after-driver":
                w(self.base + "/" + di.V3_NAME, b"x" * len(self.v3))
        di._hook = tamper
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_VERIFY_FAILED_V3_STATE_HASH_MISMATCH_MOVED_"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_post_apply_io_error_moves_the_file_aside(self):
        b = self.bind()
        real_state = di._state

        def failing_state(parent, uid, expect_v3):
            if expect_v3:
                raise OSError("verification I/O failed")
            return real_state(parent, uid, expect_v3)

        di._state = failing_state
        try:
            rc, out = self.run_mode("apply", b)
        finally:
            di._state = real_state
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_VERIFY_FAILED_IO_MOVED_"), out)
        self.assertIn(di.V3_NAME + di.SUFFIX_FAIL, os.listdir(self.base))
        self.assertNotIn(di.V3_NAME, os.listdir(self.base))

    def test_post_apply_recovery_uses_original_directory(self):
        b = self.bind()
        original = self.base + ".original"

        def replace_base(s):
            if s == "after-driver":
                os.rename(self.base, original)
                os.mkdir(self.base, 0o755)
                w(self.base + "/" + di.V3_NAME, b"unrelated")

        di._hook = replace_base
        rc, out = self.run_mode("apply", b)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("V4DI_STOP APPLY_VERIFY_FAILED_"), out)
        self.assertNotIn(di.V3_NAME, os.listdir(original))
        self.assertEqual(pathlib.Path(original, di.V3_NAME + di.SUFFIX_FAIL).read_bytes(), self.v3)
        self.assertEqual(pathlib.Path(self.base, di.V3_NAME).read_bytes(), b"unrelated")

    def test_blob_integrity(self):
        di.BLOBS[di.V3_NAME] = (di.BLOBS[di.V3_NAME][0], 3, di.BLOBS[di.V3_NAME][2])
        self.assertEqual(self.run_mode("preflight")[1], "V4DI_STOP BLOB_HASH_MISMATCH\n")
        di.BLOBS = {}
        self.assertEqual(self.run_mode("preflight")[1], "V4DI_STOP BLOB_NOT_EMBEDDED\n")

    def test_non_root_refused_with_real_parent(self):
        if os.geteuid() != 0:
            buf = io.StringIO()
            with redirect_stdout(buf):
                di.main(["preflight"])
            self.assertEqual(buf.getvalue(), "V4DI_STOP ROOT_REQUIRED\n")


class GeneratedFileInSync(unittest.TestCase):
    def test_generated_installer_equals_builder_output_and_pins_match_the_installed_state(self):
        gen = load("div4gen", "qa525-driver-install-v4.py")
        out = bld.build((OPS / "qa525-driver-install-v4.template.py").read_text(), OPS / bld.DRIVER_FILE, OPS / bld.EVIDENCE_SRC)
        self.assertEqual((OPS / "qa525-driver-install-v4.py").read_text(), out)
        self.assertEqual(gen.G6_DRIVER, ("0ff26bf6c0637e9ea45e05086ba7744395c090aee3030d45018983e03f1fdccb", 52675))
        self.assertEqual(gen.V2, ("f1d87d84691946611890f42b6175ecf0beadafb6dfda07613a10efccdd8f95f7", 88297))
        self.assertEqual(gen.EVIDENCE, ("add8e206d12a5814612db0e77e9438d4a885520c724e1714734b8e5ef4697f32", 8917))
        self.assertEqual(gen.SUPERSEDED, ("c9cd98c7d2d0ab588655550e8a841f01f65f1887673ff585e7f6ad5221e91962", 51347))
        self.assertEqual(len(gen.LIBS), 11)
        gen.blob(gen.V3_NAME)
        self.assertEqual(gen.BLOBS[gen.V3_NAME][0], hashlib.sha256((OPS / bld.DRIVER_FILE).read_bytes()).hexdigest())
        self.assertEqual(set(gen.BLOBS), {gen.V3_NAME})
        # the pins the v3 driver loads equal the ones of the installed v2 driver
        drv = load("div3drv", bld.DRIVER_FILE)
        self.assertEqual(gen.LIBS, {**drv.LIB_PINS, **drv.G6_PINS})
        self.assertEqual(gen.EVIDENCE[0], drv.G6_PIN)


if __name__ == "__main__":
    unittest.main()
