import hashlib, importlib.util, io, json, os, pathlib, tempfile, unittest
from contextlib import redirect_stdout

OPS = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa/operators"
spec = importlib.util.spec_from_file_location("prep", OPS / "qa525-cut-v2-prepare.py")
prep = importlib.util.module_from_spec(spec)
spec.loader.exec_module(prep)
drv_spec = importlib.util.spec_from_file_location("drvp", OPS / "qa525-manual-cut-e5c40d3a-v2.py")
drv = importlib.util.module_from_spec(drv_spec)
drv_spec.loader.exec_module(drv)
LIB = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa"
cp_spec = importlib.util.spec_from_file_location("cpp", LIB / "qa525-vnext-schema-cut-plan.py")
cp = importlib.util.module_from_spec(cp_spec)
cp_spec.loader.exec_module(cp)
H = lambda c: c * 64  # noqa: E731
SRC = drv.SOURCE_SHA
HIST = ["20260101%06d_M%d" % (i, i) for i in range(99)] + [cp.PREVIOUS]
HIST.sort()


class Prepare(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.d = os.path.realpath(t.name)
        prep.UID = os.getuid()
        self.addCleanup(setattr, prep, "UID", 0)
        self.w = lambda n, raw, mode=0o600: (pathlib.Path(self.d, n).write_bytes(raw), os.chmod(self.d + "/" + n, mode))
        for n, raw in (("layout", b'{"x":1}\n'), ("grants", b"echo g\n"), ("gate", b"select 1;\n")):
            self.w(n, raw)
        rec = {"pins": {"review": "sha256:" + H("a"), "receipt": "sha256:" + H("b"), "restore": "sha256:" + H("c")},
               "offhost_sha256": "sha256:" + H("d"), "restic_repo_id": H("e"), "key_epoch": "1" * 32}
        self.w("params", json.dumps(rec).encode())
        self.w("env", b"X=1\nPMGM_QA_MIGRATOR_DB_PASSWORD=secretPass-123\n")
        os.mkdir(self.d + "/state")
        self.ev = {}
        for n, c in (("admission", "9"), ("approval", "8"), ("review", "a"), ("receipt", "b"), ("restore", "c")):
            raw = c.encode()
            self.w("state/" + n, raw)
            self.ev[n] = self.d + "/state/" + n
        # evidence bytes must hash to the params pins for review/receipt/restore: rewrite params from the real bytes
        rec["pins"] = {n: prep.dg(pathlib.Path(self.ev[n]).read_bytes()) for n in ("review", "receipt", "restore")}
        self.w("params", json.dumps(rec).encode())
        self.cid = "f" * 64
        self.real_run = prep.run

        def fake(argv, timeout=60):
            if argv[1] == "image":
                return argv[-1] + "\n"
            if argv[1] == "ps":
                return self.cid + "\n"
            return "\n".join(HIST) + "\n"
        self.fake = fake
        prep.run = fake
        self.addCleanup(setattr, prep, "run", self.real_run)

    def args(self, mode, stage=None):
        a = ["--mode", mode, "--project", "centenario-qa-lab2", "--pg-container", "pg", "--source-sha", SRC,
             "--app-archive-sha256", "sha256:" + H("1"), "--api-image-id", "sha256:" + H("2"), "--web-image-id", "sha256:" + H("3"),
             "--migrator-image-id", "sha256:" + H("4"), "--layout-src", self.d + "/layout",
             "--layout-sha256", hashlib.sha256(b'{"x":1}\n').hexdigest(), "--params-src", self.d + "/params",
             "--params-sha256", hashlib.sha256(pathlib.Path(self.d + "/params").read_bytes()).hexdigest(),
             "--grants-src", self.d + "/grants", "--grants-sha256", hashlib.sha256(b"echo g\n").hexdigest(),
             "--gate-src", self.d + "/gate", "--gate-sha256", hashlib.sha256(b"select 1;\n").hexdigest(), "--env-source", self.d + "/env",
             "--state-dir", self.d + "/state"]
        if mode == "write":
            a += ["--stage-dir", stage, "--archive-epoch", "1796000000", "--archive-sha256", "sha256:" + H("5")]
            for n, p in self.ev.items():
                a += ["--evidence", n + "=" + p]
        return a

    def go(self, a):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = prep.main(a)
        return rc, buf.getvalue()

    def test_inventory_lists_state_names_and_no_secret(self):
        rc, out = self.go(self.args("inventory"))
        self.assertEqual(rc, 0)
        self.assertIn("PREP_INVENTORY_PASS images_by_id=true", out)
        self.assertIn("STATE_FILE admission 1 600 ", out)
        self.assertNotIn("secretPass", out)

    def test_dry_writes_nothing_and_write_creates_files_accepted_by_the_reviewed_validators(self):
        rc, out = self.go(self.args("dry"))
        self.assertEqual(rc, 0)
        self.assertTrue(out.startswith("PREP_DRY_PASS"))
        self.assertFalse(os.path.exists(self.d + "/stage"))
        rc, out = self.go(self.args("write", self.d + "/stage"))
        self.assertEqual((rc, out.startswith("PREP_WRITE_PASS")), (0, True))
        st = pathlib.Path(self.d + "/stage")
        self.assertEqual(sorted(p.name for p in st.iterdir()),
                         sorted(["plan", "plan.pins", "plan.extra", "grants.sh", "postgate.sql", "migrator.env", "grants.env",
                                 "layout.json", "uat-spec.json"]))
        self.assertTrue(all(os.stat(p).st_mode & 0o7777 == 0o600 for p in st.iterdir()))
        self.assertNotIn("secretPass", out)
        plan_raw, pins = (st / "plan").read_bytes(), json.loads((st / "plan.pins").read_bytes())
        self.assertEqual(set(pins), set(drv._PLAN_PIN_KEYS))
        cp.check_plan(plan_raw, pins)  # the REVIEWED validator accepts the plan against its pins
        extra = (st / "plan.extra").read_bytes()
        drv.load_extra(extra, hashlib.sha256(extra).hexdigest())
        uat = (st / "uat-spec.json").read_bytes()
        drv.load_uat_spec(uat, hashlib.sha256(uat).hexdigest())
        self.assertIn(b"secretPass-123", (st / "migrator.env").read_bytes())
        self.assertEqual((st / "grants.env").read_bytes(), b"PGPASSWORD=secretPass-123\n")
        self.assertEqual(self.go(self.args("write", self.d + "/stage"))[1], "PREP_STOP PREP_STAGE_EXISTS_OR_UNWRITABLE\n")

    def test_stops(self):
        cases = {}
        prep.run = lambda argv, timeout=60: (argv[-1] + "\n") if argv[1] == "image" else ("a" * 64 + "\n" + "b" * 64 + "\n")
        cases["PREP_API_CONTAINER_NOT_UNIQUE"] = self.go(self.args("dry"))[1]
        prep.run = lambda argv, timeout=60: "sha256:" + H("0") + "\n" if argv[1] == "image" else self.cid + "\n"
        cases["PREP_IMAGE_ID_MISMATCH"] = self.go(self.args("dry"))[1]
        self.assertEqual({k: v for k, v in cases.items()}, {k: "PREP_STOP %s\n" % k for k in cases})
        prep.run = self.fake
        a = self.args("dry")
        a[a.index("--layout-sha256") + 1] = H("0")
        self.assertEqual(self.go(a)[1], "PREP_STOP PREP_SOURCE_HASH_MISMATCH\n")
        os.chmod(self.d + "/grants", 0o666)
        self.assertEqual(self.go(self.args("dry"))[1], "PREP_STOP PREP_FILE_UNSAFE\n")
        os.chmod(self.d + "/grants", 0o600)
        self.w("env", b"PMGM_QA_MIGRATOR_DB_PASSWORD=bad;pass\n")
        self.assertEqual(self.go(self.args("write", self.d + "/s2"))[1], "PREP_STOP PREP_PASSWORD_FORM_UNSUPPORTED\n")
        self.w("state/review", b"tampered")
        self.assertEqual(self.go(self.args("write", self.d + "/s3"))[1], "PREP_STOP PREP_EVIDENCE_PIN_DISAGREES_WITH_PARAMS\n")


if __name__ == "__main__":
    unittest.main()
