"""Hermetic tests for the READ-ONLY layout capture: fake docker runner, temp dir; output must satisfy the driver's load_layout."""
import hashlib
import importlib.util
import json
import os
import pathlib
import tempfile
import unittest

HERE = pathlib.Path(__file__).resolve().parent
OPS = HERE.parent / "scripts/qa/operators"
cap_spec = importlib.util.spec_from_file_location("cap", OPS / "qa525-cut-v2-capture-ro.py")
cap = importlib.util.module_from_spec(cap_spec)
cap_spec.loader.exec_module(cap)
drv_spec = importlib.util.spec_from_file_location("drv", OPS / "qa525-manual-cut-e5c40d3a-v2.py")
drv = importlib.util.module_from_spec(drv_spec)
drv_spec.loader.exec_module(drv)
D = cap.DOCKER
CID = {"api": "a" * 64, "web": "b" * 64}


class Capture(unittest.TestCase):
    def setUp(self):
        self.t = tempfile.TemporaryDirectory()
        self.addCleanup(self.t.cleanup)
        self.out = os.path.join(os.path.realpath(self.t.name), "layout.json")
        self.labels = {"com.docker.compose.project": "centenario-qa-lab2",
                       "com.docker.compose.project.working_dir": "/opt/centenario/qa",
                       "com.docker.compose.project.config_files": "/opt/centenario/qa/compose.yml,/opt/centenario/qa/o.yml",
                       "com.docker.compose.project.environment_file": "/opt/centenario/qa/.env"}
        self.web_files = "/opt/centenario/qa/compose.yml,/opt/centenario/qa/web-o.yml"
        self.nets = {"centenario-qa-lab2_pmgm_srv01_internal": {}}
        self.running = True
        self.calls = []
        self.argv = []
        for k, v in (("project", "centenario-qa-lab2"), ("api-service", "api"), ("web-service", "web"),
                     ("network", "centenario-qa-lab2_pmgm_srv01_internal"), ("api-port", "8080"), ("web-port", "80"),
                     ("public-version-url", "https://qa.example.test/qa-version.json"),
                     ("override-dir", "/var/lib/pmgm-qa525-manual-cut-e5c40d3a"), ("out", self.out)):
            self.argv += ["--" + k, v]

    def run_fn(self, argv):
        self.calls.append(tuple(argv))
        a = tuple(argv)
        assert a[0] == D and a[1] in ("ps", "inspect")  # read-only verbs only
        if a[1] == "ps":
            svc = [x for x in a if x.startswith("label=com.docker.compose.service=")][0].split("=")[-1]
            return 0, (CID[svc] + "\n").encode()
        svc = "api" if a[-1] == CID["api"] else "web"
        labels = dict(self.labels, **{"com.docker.compose.service": svc})
        if svc == "web":
            labels["com.docker.compose.project.config_files"] = self.web_files
        return 0, ("%s|%s|%s" % (json.dumps(labels), json.dumps(self.running), json.dumps(self.nets))).encode()

    def go(self, argv=None, **over):
        deps = {"run": self.run_fn, "sha_file": lambda p: hashlib.sha256(p.encode()).hexdigest(),
                "exists": lambda p: True, "allow_nonroot": True}
        deps.update(over)
        import io
        from contextlib import redirect_stdout
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = cap.main(self.argv if argv is None else argv, deps)
        return rc, buf.getvalue()

    def test_pass_writes_one_canonical_record_the_driver_accepts(self):
        rc, out = self.go()
        raw = open(self.out, "rb").read()
        self.assertEqual((rc, out), (0, "CAPTURE_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest()))
        self.assertEqual(oct(os.stat(self.out).st_mode & 0o777), "0o600")
        lay = drv.load_layout(raw, hashlib.sha256(raw).hexdigest())
        self.assertEqual([f["path"] for f in lay["config_files_by_service"]["api"]],
                         ["/opt/centenario/qa/compose.yml", "/opt/centenario/qa/o.yml"])
        self.assertEqual([f["path"] for f in lay["config_files_by_service"]["web"]],
                         ["/opt/centenario/qa/compose.yml", "/opt/centenario/qa/web-o.yml"])  # lists MAY differ per service
        self.assertEqual(lay["schema"], "qa525-cut-host-layout-v2")
        self.assertTrue(all(c[1] in ("ps", "inspect") for c in self.calls))

    def test_every_defect_is_a_fixed_stop_with_no_output_file(self):
        cases = {}
        self.running = False
        cases["CAPTURE_INSPECT_INVALID"] = self.go()
        self.running = True
        self.nets = {"other": {}}
        cases["CAPTURE_INSPECT_INVALID#2"] = self.go()
        self.nets = {"centenario-qa-lab2_pmgm_srv01_internal": {}}
        self.labels["com.docker.compose.project.config_files"] = "rel/path.yml"
        cases["CAPTURE_LABEL_VALUE_INVALID"] = self.go()
        self.labels["com.docker.compose.project.config_files"] = "/opt/centenario/qa/compose.yml"
        self.web_files = "rel/web.yml"
        cases["CAPTURE_LABEL_VALUE_INVALID#web"] = self.go()
        self.web_files = "/a/x.yml,/a/x.yml"
        cases["CAPTURE_LABEL_VALUE_INVALID#dup"] = self.go()
        self.web_files = ",".join("/a/f%d.yml" % i for i in range(9))
        cases["CAPTURE_LABEL_VALUE_INVALID#nine"] = self.go()
        self.web_files = "/opt/centenario/qa/compose.yml"
        cases["CAPTURE_ENV_FILE_MISSING"] = self.go(exists=lambda p: False)
        for code, (rc, out) in cases.items():
            self.assertEqual(rc, 1, code)
            self.assertTrue(out.startswith("CAPTURE_STOP CAPTURE_"), code)
        self.assertFalse(os.path.exists(self.out))

    def test_args_must_be_exact_and_out_must_not_exist(self):
        for argv in ([], self.argv[:-2], self.argv + ["--x", "y"], self.argv[2:4] + self.argv[0:2] + self.argv[4:]):
            self.assertEqual(self.go(argv)[1], "CAPTURE_STOP CAPTURE_ARGS_INVALID\n")
        bad = list(self.argv)
        bad[bad.index("--api-port") + 1] = "99999"
        self.assertEqual(self.go(bad)[1], "CAPTURE_STOP CAPTURE_ARGS_INVALID\n")
        self.assertEqual(self.go()[0], 0)
        self.assertEqual(self.go()[1], "CAPTURE_STOP CAPTURE_OUT_EXISTS_OR_UNWRITABLE\n")

    def test_ambiguous_container_and_api_web_disagreement_stop(self):
        orig = self.run_fn

        def two(argv):
            if argv[1] == "ps":
                return 0, (CID["api"] + "\n" + CID["web"] + "\n").encode()
            return orig(argv)
        self.assertEqual(self.go(run=two)[1], "CAPTURE_STOP CAPTURE_CONTAINER_AMBIGUOUS\n")

        def disagree(argv):
            rc, out = orig(argv)
            if argv[1] == "inspect" and argv[-1] == CID["web"]:
                out = out.replace(b"/opt/centenario/qa/.env", b"/opt/centenario/qa/other.env")
            return rc, out
        self.assertEqual(self.go(run=disagree)[1], "CAPTURE_STOP CAPTURE_API_WEB_DISAGREE\n")

        def other_dir(argv):
            rc, out = orig(argv)
            if argv[1] == "inspect" and argv[-1] == CID["web"]:
                out = out.replace(b"/opt/centenario/qa\"", b"/opt/centenario/other\"")
            return rc, out
        self.assertEqual(self.go(run=other_dir)[1], "CAPTURE_STOP CAPTURE_API_WEB_DISAGREE\n")

    def test_root_is_required_by_default(self):
        self.assertEqual(cap.main(self.argv, {"euid": 12345, "run": self.run_fn}), 1)

    def test_env_file_content_is_never_opened(self):
        opened = []
        real = os.open
        os.open = lambda p, *a, **k: opened.append(p) or real(p, *a, **k)
        try:
            self.go()
        finally:
            os.open = real
        self.assertNotIn("/opt/centenario/qa/.env", opened)


if __name__ == "__main__":
    unittest.main()
