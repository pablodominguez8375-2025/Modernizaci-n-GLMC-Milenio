"""Cross-component contract: capture -> extra builder -> manifest builder -> file installer -> driver loaders, all hermetic.
Proves the pieces agree on names, hashes and formats BEFORE any of them runs on a host."""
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


cap = load("ch_cap", "qa525-cut-v2-capture-ro.py")
bd = load("ch_bd", "qa525-cut-v2-build-data.py")
inst = load("ch_inst", "qa525-cut-v2-install-files.py")
drv = load("ch_drv", "qa525-manual-cut-e5c40d3a-v2.py")
CID = {"api": "a" * 64, "web": "b" * 64}


def out_of(fn, *a, **k):
    buf = io.StringIO()
    with redirect_stdout(buf):
        rc = fn(*a, **k)
    return rc, buf.getvalue()


class Chain(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.d = os.path.realpath(t.name)
        for sub in ("stage", "dst"):
            os.mkdir(self.d + "/" + sub, 0o700 if sub == "stage" else 0o755)
        self.dest = {n: "%s/dst/%s" % (self.d, n) for n in inst.DEST}

    def capture(self):
        labels = {"com.docker.compose.project": "centenario-qa-lab2",
                  "com.docker.compose.project.working_dir": "/opt/centenario/qa",
                  "com.docker.compose.project.config_files": "/opt/centenario/qa/compose.yml",
                  "com.docker.compose.project.environment_file": "/opt/centenario/qa/.env"}
        net = "centenario-qa-lab2_pmgm_srv01_internal"

        def run(argv):
            if argv[1] == "ps":
                svc = [x for x in argv if x.startswith("label=com.docker.compose.service=")][0].split("=")[-1]
                return 0, (CID[svc] + "\n").encode()
            svc = "api" if argv[-1] == CID["api"] else "web"
            return 0, ("%s|true|%s" % (json.dumps(dict(labels, **{"com.docker.compose.service": svc})), json.dumps({net: {}}))).encode()
        argv = []
        for k, v in (("project", "centenario-qa-lab2"), ("api-service", "api"), ("web-service", "web"), ("network", net),
                     ("api-port", "8080"), ("web-port", "80"), ("public-version-url", "https://qa.example.test/qa-version.json"),
                     ("override-dir", "/var/lib/pmgm-qa525-manual-cut-e5c40d3a"), ("out", self.d + "/stage/layout.json")):
            argv += ["--" + k, v]
        rc, out = out_of(cap.main, argv, {"run": run, "sha_file": lambda p: hashlib.sha256(p.encode()).hexdigest(),
                                          "exists": lambda p: True, "allow_nonroot": True})
        self.assertEqual(rc, 0, out)
        return pathlib.Path(self.d + "/stage/layout.json").read_bytes()

    def test_full_chain_agrees_on_hashes_and_formats(self):
        layout = self.capture()
        layout_sha = hashlib.sha256(layout).hexdigest()
        # the driver accepts the capture output against the hash the extra file will pin
        self.assertEqual(drv.load_layout(layout, layout_sha)["project"], "centenario-qa-lab2")
        # extra file pins that layout hash; builder output passes the driver's own loader
        H = lambda c: c * 64  # noqa: E731
        extra_in = {"schema": drv.EXTRA_SCHEMA, "layout_sha256": layout_sha, "uat_spec_sha256": H("b"),
                    "evidence_pins": {n: "sha256:" + H("c") for n in drv.EVIDENCE_NAMES},
                    "evidence_paths": {n: "/root/ev/%s.json" % n for n in drv.EVIDENCE_NAMES},
                    "g6_expected": {"archive_sha256": "sha256:" + H("d"), "offhost_sha256": "sha256:" + H("e"),
                                    "restic_repo_id": H("f"), "key_epoch": "1" * 32}, "archive_epoch": 1796000000}
        pathlib.Path(self.d + "/extra_in.json").write_text(json.dumps(extra_in))
        self.assertEqual(out_of(bd.main, ["extra", self.d + "/extra_in.json", self.d + "/stage/plan.extra"])[0], 0)
        extra_raw = pathlib.Path(self.d + "/stage/plan.extra").read_bytes()
        extra = drv.load_extra(extra_raw, hashlib.sha256(extra_raw).hexdigest())
        self.assertEqual(extra["layout_sha256"], layout_sha)
        # stage the remaining pinned files, build the manifest, install, and re-read through the same pins
        for n in inst.DEST:
            p = pathlib.Path(self.d, "stage", n)
            if not p.exists():
                p.write_bytes(("content-" + n).encode())
            os.chmod(p, 0o600)
        # `layout.json` was written by the capture with the installer's destination name: names must agree
        self.assertIn("layout.json", inst.DEST)
        self.assertEqual(out_of(bd.main, ["manifest", self.d + "/stage", self.d + "/stage/manifest.json"])[0], 0)
        msha = hashlib.sha256(pathlib.Path(self.d + "/stage/manifest.json").read_bytes()).hexdigest()
        rc, out = out_of(inst.main, ["--stage", self.d + "/stage", "--manifest-sha256", msha], os.geteuid(), self.dest)
        self.assertEqual((rc, out), (0, "INSTALL_PASS 9\n"))
        installed = pathlib.Path(self.dest["layout.json"]).read_bytes()
        self.assertEqual(hashlib.sha256(installed).hexdigest(), extra["layout_sha256"])
        self.assertEqual(drv.load_layout(installed, extra["layout_sha256"])["ports"], {"api": 8080, "web": 80})

    def test_installer_destinations_match_the_drivers_pinned_paths(self):
        pairs = {"plan": drv.CUT_PLAN_PATH, "plan.pins": drv.CUT_PLAN_PATH + ".pins", "plan.extra": drv.CUT_EXTRA_PATH,
                 "grants.sh": drv.CUT_GRANTS_SCRIPT_PATH, "postgate.sql": drv.CUT_GATE_SQL_PATH,
                 "migrator.env": drv.CUT_MIGRATOR_ENV, "grants.env": drv.CUT_GRANTS_ENV, "layout.json": drv.CUT_LAYOUT_PATH,
                 "uat-spec.json": drv.CUT_UAT_SPEC_PATH}
        self.assertEqual(set(pairs), set(inst.DEST))
        # the credential is minted last by its own script, never staged: its mint target must be the driver's A0_UAT path
        mint = (pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/qa525-uat-credential-mint.py").read_text()
        self.assertIn('TARGET = "%s"' % drv.A0_UAT, mint)
        for name, path in pairs.items():
            self.assertEqual(inst.DEST[name], path, name)


if __name__ == "__main__":
    unittest.main()
