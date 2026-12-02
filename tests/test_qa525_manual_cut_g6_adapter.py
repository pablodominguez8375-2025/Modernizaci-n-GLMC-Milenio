"""G6 adapter (route C) end-to-end with the runner's own closed fakes: pinned modules, one nonce per command,
no host, no network, no MinIO.  Reuses the helpers of test_qa525_vnext_g6_v2_run (same fakes the runner is tested with)."""
import datetime as dt
import hashlib
import importlib.util
import json
import os
import pathlib
import shutil
import sys
import unittest

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import test_qa525_vnext_g6_v2_run as g6t  # noqa: E402

SRC = HERE.parent / "scripts/qa/operators/qa525-manual-cut-e5c40d3a.py"
spec = importlib.util.spec_from_file_location("cut_g6", SRC)
cut = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cut)
NJ = "qa525-vnext-go-nonce-journal.py"


class Plane:
    def assert_held(self):
        pass


class AdapterCycle(g6t.G6RunBase):
    def setUp(self):
        super().setUp()
        pins = dict(cut.G6_PINS)
        pins[NJ] = cut.LIB_PINS[NJ]
        self.mods = cut.load_libs(str(HERE.parent / "scripts/qa"), pins)
        self.prun = self.mods[cut.G6_RUN]
        self.root = self.base + "/journal"
        os.mkdir(self.root, 0o700)
        self.n = 0
        self.outputs = []

    def env(self, runner, **over):
        args = dict(
            producer=g6t.prod, captor=g6t.cap, verifier=g6t.ver, uid=g6t.UID, now=lambda: self.clock,
            docker_runner=runner, make_restic=lambda sha: self.restic, read_key=lambda: self.key,
            emit=self.lines.append, state_root=self.state, silo_source=self.silo, restic=self.restic_bin,
            forbidden=[os.path.join(self.base, "prod")], module_hashes={"producer": "1" * 64, "entrypoint": "2" * 64},
            sleep=self.slept.append, monotonic=self.monotonic, systemctl_runner=g6t.SystemctlFake(self),
            systemctl="/usr/bin/systemctl")
        args.update(over)
        return self.prun.Env(**args)

    def step(self, command, env, **opts):
        """ONE command through the adapter with its own nonce and its own authorization."""
        options = list(opts.items())
        _, op = cut.g6_operation(self.prun, command, options)
        d = lambda b: "sha256:" + hashlib.sha256(b).hexdigest()  # noqa: E731
        auth = {"driver_sha256": d(b"driver"), "policy_sha256": d(b"policy"), "admission_sha256": d(b"go-" + command.encode()),
                "g6_operation_sha256": op, "g6_command": command}
        self.n += 1
        nonce = ("%064x" % (self.n * 7919))
        self.lines.clear()
        code = cut.run_g6(self.mods, Plane(), self.root, g6t.UID, int(__import__("time").time()), nonce, auth,
                          command, options, env)
        out = {l.split("=", 1)[0]: l.split("=", 1)[1] for l in self.lines if "=" in l}
        self.outputs.extend(self.lines)
        return code, out, auth, nonce

    def test_all_five_commands_through_the_adapter_each_with_its_own_marker(self):
        pre_env = self.env(g6t.RunFakeDocker(minio="false", image=(
            'sha256:%s ["%s"]\n' % ("a" * 64, g6t.vtest.IMAGE)).encode()))
        code, out, _, _ = self.step("preflight", pre_env)
        self.assertIn("PREFLIGHT_READY", out)
        env = self.env(g6t.RunFakeDocker(minio=["true", "false"]))
        code, init, _, _ = self.step("init", env, **{"restic-sha256": g6t.PIN})
        self.assertEqual(code, 0, self.lines)
        pins = {"restic-sha256": g6t.PIN, "repo-id": init["RESTIC_REPO_ID"], "key-epoch": init["KEY_EPOCH"]}
        code, backup, _, _ = self.step("backup", env, **pins)
        self.assertEqual(code, 0, self.lines)
        downloads = os.path.join(self.state, "downloads-v2")
        os.makedirs(downloads, mode=0o700, exist_ok=True)
        arch = backup["ARCHIVE_NAME"]
        shutil.copyfile(os.path.join(self.state, "exports-v2", arch), os.path.join(downloads, arch))
        os.chmod(os.path.join(downloads, arch), 0o600)
        self.clock = g6t.NOW + dt.timedelta(hours=2)
        renv = self.env(g6t.vtest.VerifierFakeDocker())
        code, rest, _, _ = self.step("restore", renv, **pins, **{
            "image": g6t.vtest.IMAGE, "archive-name": arch, "archive-sha256": backup["ARCHIVE_SHA256"],
            "snapshot-id": backup["SNAPSHOT_ID"], "manifest-sha256": backup["MANIFEST_SHA256"]})
        self.assertEqual(code, 0, self.lines)
        self.assertEqual(rest["RESULT"], "G6_SAME_HOST_ISOLATED_RESTORE_PASS_NOT_DISASTER_RECOVERY")
        ropts = {"archive-name": arch, "drive-file-id": g6t.DRIVE, "repo-id": pins["repo-id"], "key-epoch": pins["key-epoch"]}
        code, review, auth, nonce = self.step("review", renv, **ropts)
        self.assertEqual(code, 0, self.lines)
        # five commands => five distinct markers in the journal root
        self.assertEqual(len([n for n in os.listdir(self.root) if n.endswith('.spent')]), 5)
        # secrets never reach any output line
        self.assertNotIn(self.key.decode(), "\n".join(self.outputs))
        # post-review stage: params record bound to the same G6/GO/nonce, written exclusively
        rec = cut.build_a0_g6_params(self.mods, self.state, arch, pins["repo-id"], pins["key-epoch"], auth, nonce, g6t.UID)
        self.assertEqual(rec["command"], "review")
        out = self.base + "/params.json"
        cut.write_a0_g6_params(out, rec)
        self.assertEqual(oct(os.stat(out).st_mode & 0o777), "0o600")
        self.assertEqual(cut.load_a0_g6_params(out, g6t.UID), rec)
        with self.assertRaises(cut.Stop) as c:  # never overwritten
            cut.write_a0_g6_params(out, rec)
        self.assertEqual(str(c.exception), "A0_G6_PARAMS_EXISTS")
        # bound to ANOTHER operation/command => refused before writing anything
        with self.assertRaises(cut.Stop):
            cut.build_a0_g6_params(self.mods, self.state, arch, pins["repo-id"], pins["key-epoch"],
                                   dict(auth, g6_operation_sha256="0" * 64), nonce, g6t.UID)
        with self.assertRaises(cut.Stop):
            cut.build_a0_g6_params(self.mods, self.state, arch, "f" * 64, pins["key-epoch"], auth, nonce, g6t.UID)
        with open(out) as fh:
            self.assertNotIn(self.key.decode(), fh.read())

    def test_secret_key_is_never_in_exceptions_or_markers(self):
        env = self.env(g6t.RunFakeDocker(minio="false"))
        self.step("init", env, **{"restic-sha256": g6t.PIN})
        blob = ""
        for name in os.listdir(self.root):
            p = os.path.join(self.root, name)
            if os.path.isfile(p):
                with open(p, "rb") as fh:
                    blob += fh.read().decode("latin1")
            else:
                blob += name
        self.assertNotIn(self.key.decode(), blob)
        self.assertNotIn(self.key.decode(), "\n".join(self.outputs))

    def test_frontier_negatives_stop_before_dispatch(self):
        calls = []
        spy = lambda command, opts, env: calls.append(command)  # noqa: E731
        _, op = cut.g6_operation(self.prun, "preflight", [])
        d = lambda b: "sha256:" + hashlib.sha256(b).hexdigest()  # noqa: E731
        auth = {"driver_sha256": d(b"x"), "policy_sha256": d(b"p"), "admission_sha256": d(b"a"),
                "g6_operation_sha256": op, "g6_command": "preflight"}
        go = lambda mods, a=auth, nonce="3" * 64: cut.run_g6(mods, Plane(), self.root, g6t.UID, 1, nonce, a,  # noqa: E731
                                                              "preflight", [], object(), spy)
        # incomplete / fake admission objects
        for bad in ({}, {"g6_operation_sha256": op}, dict(auth, g6_command="init"), dict(auth, g6_operation_sha256="1" * 64)):
            with self.assertRaises(Exception):
                go(self.mods, bad)
        # modules map missing the runner, or with an unpinned stand-in, cannot even build an operation
        with self.assertRaises(Exception):
            go({})
        # pins that are inconsistent between the table and the bytes are refused by the loader
        wrong = dict(cut.G6_PINS)
        wrong[cut.G6_RUN] = "0" * 64
        with self.assertRaises(cut.Stop):
            cut.load_libs(str(HERE.parent / "scripts/qa"), wrong)
        # an injected loader/override cannot replace a pinned module: the table is fixed and unknown names are not loadable
        with self.assertRaises(cut.Stop):
            cut.load_libs(str(HERE.parent / "scripts/qa"), {"qa525-evil.py": "a" * 64})
        self.assertEqual(calls, [])
        self.assertEqual([n for n in os.listdir(self.root) if n.endswith('.spent')], [])


class RegenGateCycle(AdapterCycle):
    """Params-regeneration gate; own class so subclasses of AdapterCycle in other files do not inherit it."""

    def _regen_fixture(self):
        env = self.env(g6t.RunFakeDocker(minio=["true", "false"]))
        _, init, _, _ = self.step("init", env, **{"restic-sha256": g6t.PIN})
        pins = {"restic-sha256": g6t.PIN, "repo-id": init["RESTIC_REPO_ID"], "key-epoch": init["KEY_EPOCH"]}
        _, backup, _, _ = self.step("backup", env, **pins)
        downloads = os.path.join(self.state, "downloads-v2")
        os.makedirs(downloads, mode=0o700, exist_ok=True)
        arch = backup["ARCHIVE_NAME"]
        shutil.copyfile(os.path.join(self.state, "exports-v2", arch), os.path.join(downloads, arch))
        os.chmod(os.path.join(downloads, arch), 0o600)
        self.clock = g6t.NOW + dt.timedelta(hours=2)
        renv = self.env(g6t.vtest.VerifierFakeDocker())
        self.step("restore", renv, **pins, **{
            "image": g6t.vtest.IMAGE, "archive-name": arch, "archive-sha256": backup["ARCHIVE_SHA256"],
            "snapshot-id": backup["SNAPSHOT_ID"], "manifest-sha256": backup["MANIFEST_SHA256"]})
        ropts = {"archive-name": arch, "drive-file-id": g6t.DRIVE, "repo-id": pins["repo-id"], "key-epoch": pins["key-epoch"]}
        code, _, auth, nonce = self.step("review", renv, **ropts)
        self.assertEqual(code, 0, self.lines)
        return arch, pins, auth, nonce

    def test_params_regen_gate_after_review_never_overwrites_and_matches_driver_record(self):
        import g6_go_support as gs
        if not gs.have_keygen():
            self.skipTest("ssh-keygen required")
        arch, pins, auth, nonce = self._regen_fixture()
        gate_spec = importlib.util.spec_from_file_location(
            "regen_gate", HERE.parent / "scripts/qa/operators/qa525-g6-params-regen-gate.py")
        gate = importlib.util.module_from_spec(gate_spec)
        gate_spec.loader.exec_module(gate)
        pdir = os.path.join(self.base, "pinned")
        os.mkdir(pdir, 0o700)
        driver = os.path.join(pdir, "driver.py")
        shutil.copyfile(SRC, driver)
        os.chmod(driver, 0o644)
        driver_sha = hashlib.sha256(SRC.read_bytes()).hexdigest()
        op = auth["g6_operation_sha256"]
        signer = gs.Signer(cut)
        self.addCleanup(signer.close)
        common = ["--driver-sha256", driver_sha, "--operation-sha256", op, "--authorization-sha256", "ab" * 32,
                  "--nonce", nonce[:32], "--archive-name", arch, "--repo-id", pins["repo-id"],
                  "--key-epoch", pins["key-epoch"]]
        deps = {"driver_path": driver, "driver_uid": os.geteuid(), "lib_dir": str(HERE.parent / "scripts/qa"),
                "state_root": self.state, "uid": g6t.UID, "allow_non_root": True, "go_cfg": signer.cfg(),
                "go_dir": signer.dir, "journal_root": self.root}
        params_path = os.path.join(self.state, "state-v2", cut.G6_PARAMS_NAME)

        def go(mode, args=None, extra=None, d=None):
            lines = []
            argv = ["--mode", mode] + (common if args is None else args) + (extra or [])
            code = gate.main(argv, d or deps, lines.append)
            return code, lines

        def write_args(gate_auth, **go_over):
            g, sg = signer.go("review", op, driver_sha, int(__import__("time").time()), **go_over)
            return ["--go", g, "--go-sig", sg, "--gate-authorization-sha256", gate_auth]

        code, lines = go("dry")
        self.assertEqual((code, lines[-1]), (0, "G6PR=PASS_DRY"), lines)
        self.assertFalse(os.path.exists(params_path))  # dry writes nothing
        # write without a GO / with unknown args => usage STOP, nothing written
        code, lines = go("write")
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP G6PR_USAGE"), lines)
        # a GO for ANOTHER operation, or an expired one => STOP before anything is written
        g, sg = signer.go("review", "0" * 64, driver_sha, int(__import__("time").time()))
        code, lines = go("write", extra=["--go", g, "--go-sig", sg, "--gate-authorization-sha256", "c2" * 32])
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP CUT_G6_GO_MISMATCH"), lines)
        g, sg = signer.go("review", op, driver_sha, int(__import__("time").time()) - 5000, ttl=600)
        code, lines = go("write", extra=["--go", g, "--go-sig", sg, "--gate-authorization-sha256", "c3" * 32])
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP CUT_G6_GO_EXPIRED"), lines)
        self.assertFalse(os.path.exists(params_path))
        # the real write: signed GO + the gate's own one-shot marker
        code, lines = go("write", extra=write_args("c4" * 32))
        self.assertEqual((code, lines[-1]), (0, "G6PR=PASS_WRITE"), lines)
        self.assertIn("G6PR_GO_VERIFIED=yes", lines)
        self.assertEqual(oct(os.stat(params_path).st_mode & 0o777), "0o600")
        rec = cut.load_a0_g6_params(params_path, g6t.UID)
        self.assertEqual(rec["command"], "review")
        self.assertEqual(rec["operation_sha256"], "sha256:" + op)
        self.assertEqual(rec["nonce_sha256"], "sha256:" + hashlib.sha256(nonce[:32].encode()).hexdigest())
        # reusing the SAME authorization text is refused (one text = one attempt); a new one still cannot overwrite
        code, lines = go("write", extra=write_args("c4" * 32))
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP CUT_G6_AUTHORIZATION_SPENT"), lines)
        code, lines = go("write", extra=write_args("c5" * 32))
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP A0_G6_PARAMS_EXISTS"), lines)
        self.assertEqual(cut.load_a0_g6_params(params_path, g6t.UID), rec)
        # wrong driver pin => STOP before anything is executed
        bad = list(common)
        bad[1] = "0" * 64
        code, lines = go("dry", bad)
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP G6PR_DRIVER_SHA_MISMATCH"), lines)

    def test_params_regen_gate_driver_is_never_read_twice_and_metadata_is_strict(self):
        arch, pins, auth, nonce = self._regen_fixture()
        gate_spec = importlib.util.spec_from_file_location(
            "regen_gate2", HERE.parent / "scripts/qa/operators/qa525-g6-params-regen-gate.py")
        gate = importlib.util.module_from_spec(gate_spec)
        gate_spec.loader.exec_module(gate)
        pdir = os.path.join(self.base, "pinned2")
        os.mkdir(pdir, 0o700)
        driver = os.path.join(pdir, "driver.py")
        shutil.copyfile(SRC, driver)
        os.chmod(driver, 0o644)
        driver_sha = hashlib.sha256(SRC.read_bytes()).hexdigest()
        common = ["--mode", "dry", "--driver-sha256", driver_sha, "--operation-sha256", auth["g6_operation_sha256"],
                  "--authorization-sha256", "ab" * 32, "--nonce", nonce[:32], "--archive-name", arch,
                  "--repo-id", pins["repo-id"], "--key-epoch", pins["key-epoch"]]
        sentinel = os.path.join(self.base, "SENTINEL")
        evil = ("import pathlib\npathlib.Path(%r).write_text('executed')\nraise SystemExit(0)\n" % sentinel).encode()

        def swap(path):  # TOCTOU attempt: replace the file AFTER it was hashed and BEFORE it is used
            os.unlink(path)
            with open(path, "wb") as fh:
                fh.write(evil)
            os.chmod(path, 0o644)

        deps = {"driver_path": driver, "driver_uid": os.geteuid(), "lib_dir": str(HERE.parent / "scripts/qa"),
                "state_root": self.state, "uid": g6t.UID, "allow_non_root": True, "after_hash": swap}
        lines = []
        code = gate.main(common, deps, lines.append)
        # the bytes that ran are the hashed ones (not the swapped file): the gate completes and the sentinel is absent
        self.assertEqual((code, lines[-1]), (0, "G6PR=PASS_DRY"), lines)
        self.assertFalse(os.path.exists(sentinel))
        # now the file on disk IS the swapped one: its hash no longer matches the pin => STOP, nothing executed
        lines = []
        code = gate.main(common, dict(deps, after_hash=None), lines.append)
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP G6PR_DRIVER_SHA_MISMATCH"), lines)
        self.assertFalse(os.path.exists(sentinel))
        # strict metadata: group/world-writable driver, hardlinked driver, writable parent, symlink => closed STOP
        shutil.copyfile(SRC, driver + ".good")
        for label, prep, want in (
                ("group-writable file", lambda p: (shutil.copyfile(SRC, p), os.chmod(p, 0o664)), "G6PR_DRIVER_META"),
                ("hardlink", lambda p: (shutil.copyfile(SRC, p), os.link(p, p + ".l"), os.chmod(p, 0o644)), "G6PR_DRIVER_META"),
                ("symlink", lambda p: os.symlink(driver + ".good", p), "G6PR_DRIVER_UNREADABLE")):
            tdir = os.path.join(self.base, "m-" + label.replace(" ", "-"))
            os.mkdir(tdir, 0o700)
            p = os.path.join(tdir, "driver.py")
            prep(p)
            lines = []
            code = gate.main(common, dict(deps, driver_path=p, after_hash=None), lines.append)
            self.assertEqual((code, lines[-1]), (1, "G6PR=STOP " + want), (label, lines))
        wdir = os.path.join(self.base, "m-writable-parent")
        os.mkdir(wdir, 0o700)
        shutil.copyfile(SRC, os.path.join(wdir, "driver.py"))
        os.chmod(os.path.join(wdir, "driver.py"), 0o644)
        os.chmod(wdir, 0o777)
        lines = []
        code = gate.main(common, dict(deps, driver_path=os.path.join(wdir, "driver.py"), after_hash=None), lines.append)
        self.assertEqual((code, lines[-1]), (1, "G6PR=STOP G6PR_DRIVER_META"), lines)


if __name__ == "__main__":
    unittest.main()
