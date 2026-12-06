"""AUTOWEB-INSTALL-V1 in a throw-away rootfs: preflight read-only, apply writes only new paths and never enables the
timer, config pins every installed module + gh + trusted root, failure moves aside, rollback, generated == builder."""
import base64
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import tarfile
import tempfile
import types
import unittest
from contextlib import redirect_stdout

OPS = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa/operators"


def load(name, file):
    s = importlib.util.spec_from_file_location(name, OPS / file)
    m = importlib.util.module_from_spec(s)
    s.loader.exec_module(m)
    return m


KEY = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAI" + "B" * 43 + " sponsor@phone\n"


class Install(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.root = t.name
        os.environ.update(PMGM_AWI_TEST="1", PMGM_AWI_TEST_ROOTFS=self.root)
        self.addCleanup(lambda: [os.environ.pop(k, None) for k in ("PMGM_AWI_TEST", "PMGM_AWI_TEST_ROOTFS")])
        self.ui = load("awi_%d" % id(self), "qa525-autoweb-install.py")
        for d in ("/opt/centenario/qa-api-refresh", "/opt/centenario/qa-auto-lite", "/run/lock", "/etc/pmgm",
                  "/etc/systemd/system", "/root"):
            os.makedirs(self.root + d, exist_ok=True)
        for lock in self.ui.LOCKS:
            open(self.root + lock, "w").close()
        lay = {"schema": "x", "project": "centenario-qa-lab2", "project_dir": "/opt/centenario/qa", "env_file": None,
               "network": "net", "override_dir": "/x", "public_version_url": "https://x/qa-version.json",
               "services": {"api": "api", "web": "web"}, "ports": {"api": 8080, "web": 80},
               "config_files_by_service": {"api": [{"path": "/a", "sha256": "0" * 64}],
                                           "web": [{"path": "/w", "sha256": "1" * 64}]}}
        path = self.root + self.ui.CUT_LAYOUT
        with open(path, "w") as fh:
            json.dump(lay, fh)
        os.chmod(path, 0o600)
        gh = b"\x7fELF fake gh"
        buf = io.BytesIO()
        with tarfile.open(fileobj=buf, mode="w:gz") as tar:
            info = tarfile.TarInfo(self.ui.GH_MEMBER)
            info.size, info.mode = len(gh), 0o755
            tar.addfile(info, io.BytesIO(gh))
        self.tgz = os.path.join(self.root, "gh.tgz")
        open(self.tgz, "wb").write(buf.getvalue())
        self.ui.GH_TGZ_SHA256 = hashlib.sha256(buf.getvalue()).hexdigest()
        self.key = os.path.join(self.root, "sponsor.pub")
        open(self.key, "w").write(KEY)
        self.docker_calls = []

    def run_fake(self, argv, **kw):
        self.docker_calls.append(argv)
        assert argv[1] == "ps" and "-aq" in argv, argv
        return types.SimpleNamespace(returncode=0, stdout=("%064x\n" % len(self.docker_calls)).encode())

    def main(self, *a):
        out = io.StringIO()
        with redirect_stdout(out):
            rc = self.ui.main(list(a), run=self.run_fake)
        return rc, out.getvalue()

    def bind(self):
        return self.main("preflight")[1].split("bind=")[1].split()[0]

    def test_preflight_apply_rollback(self):
        rc, out = self.main("preflight")
        self.assertEqual(rc, 0, out)
        self.assertEqual(len(self.docker_calls), 4)  # api, web, identity(keycloak), silo(minio): read-only ps
        bind = self.bind()
        rc, out = self.main("apply", bind, self.tgz, self.key)
        self.assertEqual(rc, 0, out)
        self.assertIn("timer=DISABLED", out)
        cfg_raw = open(self.root + self.ui.CONFIG, "rb").read()
        cfg = json.loads(cfg_raw)
        self.assertEqual(oct(os.stat(self.root + self.ui.CONFIG).st_mode & 0o777), "0o600")
        self.assertIn(hashlib.sha256(cfg_raw).hexdigest(), open(self.root + self.ui.CONFIG_CONF).read())
        for name, sha in cfg["module_sha256"].items():
            self.assertEqual(hashlib.sha256(open(self.root + self.ui.BASE + "/" + name, "rb").read()).hexdigest(), sha)
        self.assertEqual(cfg["layout"]["services"], {"api": "api", "web": "web", "identity": "keycloak",
                                                     "silo": "minio"})
        self.assertEqual(set(cfg["layout"]["config_files_by_service"]), {"web"})
        self.assertEqual(cfg["transport"], {"kind": "inbox", "dir": self.ui.INBOX})
        self.assertEqual(oct(os.stat(self.root + self.ui.INBOX).st_mode & 0o777), "0o700")
        self.assertEqual(oct(os.stat(self.root + self.ui.BASE + "/bin/gh").st_mode & 0o777), "0o755")
        signers = open(self.root + self.ui.SIGNERS).read()
        self.assertTrue(signers.startswith('sponsor@pmgm-qa525-autoweb namespaces="qa525-autoweb-policy-v1@pmgm" '
                                           "ssh-ed25519 "))
        # the tick module installed is the one whose constants match what the installer wrote
        tick = (self.root + self.ui.BASE + "/qa525-autoweb-tick.py")
        src = open(tick).read()
        self.assertIn('CONFIG = "%s"' % self.ui.CONFIG, src)
        unit = open(self.root + self.ui.UNIT_DIR + "/pmgm-qa525-autoweb.service").read()
        self.assertIn(self.ui.CONFIG_CONF, unit)
        self.assertIn(self.ui.BASE + "/qa525-autoweb-tick.py", unit)
        self.assertEqual(self.main("apply", bind, self.tgz, self.key)[1], "AWI_STOP TARGET_EXISTS\n")
        rc, out = self.main("rollback", bind)
        self.assertEqual(rc, 0, out)
        self.assertFalse(os.path.exists(self.root + self.ui.BASE))

    def test_upgrade_replaces_changed_modules_and_keeps_state(self):
        bind = self.bind()
        self.assertEqual(self.main("apply", bind, self.tgz, self.key)[0], 0)
        self.assertEqual(self.main("upgrade", bind)[1].split()[0], "AWI_UPGRADE_OK")  # idempotent: nothing changed
        self.assertIn("changed=0", self.main("upgrade", bind)[1])
        name = "qa525-vnext-release-classifier.py"
        new = self.ui.blob(name) + b"# v-next\n"
        self.ui.BLOBS[name] = (hashlib.sha256(new).hexdigest(), len(new), (base64.b64encode(new).decode(),))
        rc, out = self.main("upgrade", bind)
        self.assertEqual(rc, 0, out)
        self.assertIn("changed=3", out)  # module + config + config.conf
        cfg_raw = open(self.root + self.ui.CONFIG, "rb").read()
        self.assertEqual(json.loads(cfg_raw)["module_sha256"][name], hashlib.sha256(new).hexdigest())
        self.assertIn(hashlib.sha256(cfg_raw).hexdigest(), open(self.root + self.ui.CONFIG_CONF).read())
        self.assertEqual(open(self.root + self.ui.BASE + "/" + name, "rb").read(), new)
        kept = [f for f in os.listdir(self.root + self.ui.BASE) if f.startswith(name + ".superseded-")]
        self.assertEqual(len(kept), 1)
        for d in self.ui.STATE_DIRS + (self.ui.INBOX, self.ui.SIGNERS):
            self.assertTrue(os.path.lexists(self.root + d), d)

    def test_upgrade_requires_install(self):
        self.assertEqual(self.main("upgrade", self.bind())[1], "AWI_STOP NOT_INSTALLED\n")

    def test_bad_inputs_write_nothing(self):
        bind = self.bind()
        open(self.key, "w").write("ssh-rsa AAAA\n")
        rc, out = self.main("apply", bind, self.tgz, self.key)
        self.assertEqual(out, "AWI_STOP PUBKEY_INVALID\n")
        self.assertFalse(os.path.exists(self.root + self.ui.BASE))
        open(self.key, "w").write(KEY)
        self.ui.GH_TGZ_SHA256 = "0" * 64
        self.assertEqual(self.main("apply", bind, self.tgz, self.key)[1], "AWI_STOP GH_TARBALL_HASH_MISMATCH\n")
        self.assertEqual(self.main("apply", "1:2", self.tgz, self.key)[1], "AWI_STOP BIND_MISMATCH\n")
        self.assertFalse(os.path.exists(self.root + self.ui.BASE))

    def test_failure_mid_apply_moves_aside(self):
        bind = self.bind()
        real = self.ui._write_new

        def boom(path, data, mode, created):
            if path == self.ui.CONFIG:
                raise OSError("disk full")
            return real(path, data, mode, created)
        self.ui._write_new = boom
        rc, out = self.main("apply", bind, self.tgz, self.key)
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("AWI_STOP APPLY_FAILED_IO_MOVED_"), out)
        self.assertFalse(os.path.exists(self.root + self.ui.BASE))

    def test_container_or_lock_missing_stops_preflight(self):
        os.unlink(self.root + self.ui.LOCKS[0])
        self.assertEqual(self.main("preflight")[1], "AWI_STOP LOCK_FILE_MISSING\n")


class Generated(unittest.TestCase):
    def test_generated_installer_equals_builder_output(self):
        bld = load("awib", "qa525-autoweb-install-build.py")
        out = bld.build((OPS / "qa525-autoweb-install.template.py").read_text())
        self.assertEqual((OPS / "qa525-autoweb-install.py").read_text(), out)

    def test_installer_ships_exactly_what_the_tick_loads(self):
        bld = load("awib2", "qa525-autoweb-install-build.py")
        spec = importlib.util.spec_from_file_location("awtick_i", OPS.parent / "qa525-autoweb-tick.py")
        tick = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(tick)
        self.assertEqual(set(tick.MODULES) | set(tick.CHATGPT_MODULES) | {"qa525-autoweb-tick.py"}, set(bld.MODULES))


if __name__ == "__main__":
    unittest.main()
