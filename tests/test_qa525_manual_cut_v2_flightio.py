"""Hermetic tests for cut driver v2, commit D1a: pinned host layout + real flight IO (closed argv, fake runner)."""
import hashlib
import importlib.util
import json
import pathlib
import unittest

HERE = pathlib.Path(__file__).resolve().parent
sp = importlib.util.spec_from_file_location("cutv2d", HERE.parent / "scripts/qa/operators/qa525-manual-cut-e5c40d3a-v2.py")
cut = importlib.util.module_from_spec(sp)
sp.loader.exec_module(cut)
D = cut.DOCKER
CID = "a" * 64
NEWCID = "b" * 64
IMG = {"api": "sha256:" + "1" * 64, "web": "sha256:" + "2" * 64}


def layout_raw(**over):
    lay = {"schema": cut.LAYOUT_SCHEMA, "project": "centenario-qa-lab2", "project_dir": "/opt/centenario/qa",
           "config_files_by_service": {
               "api": [{"path": "/opt/centenario/qa/compose.yml", "sha256": hashlib.sha256(b"base").hexdigest()},
                       {"path": "/opt/centenario/qa/api-o.yml", "sha256": hashlib.sha256(b"api-o").hexdigest()}],
               "web": [{"path": "/opt/centenario/qa/compose.yml", "sha256": hashlib.sha256(b"base").hexdigest()},
                       {"path": "/opt/centenario/qa/web-o.yml", "sha256": hashlib.sha256(b"web-o").hexdigest()}]},
           "env_file": None, "services": {"api": "api", "web": "web"}, "network": "centenario-qa-lab2_pmgm_srv01_internal",
           "ports": {"api": 8080, "web": 80}, "public_version_url": "https://qa.example.test/qa-version.json",
           "override_dir": "/var/lib/pmgm-qa525-manual-cut-e5c40d3a"}
    lay.update(over)
    return (json.dumps(lay, sort_keys=True, separators=(",", ":")) + "\n").encode()


class Layout(unittest.TestCase):
    def test_valid_layout_loads_and_pin_must_match(self):
        raw = layout_raw()
        lay = cut.load_layout(raw, hashlib.sha256(raw).hexdigest())
        self.assertEqual(lay["project"], "centenario-qa-lab2")
        with self.assertRaises(cut.Stop):
            cut.load_layout(raw, "0" * 64)

    def test_invalid_layouts_stop(self):
        bad = [layout_raw(project="a b"), layout_raw(project_dir="rel/path"), layout_raw(config_files_by_service={"api": [], "web": []}),
               layout_raw(config_files_by_service={"api": [{"path": "/a/../b", "sha256": "0" * 64}], "web": [{"path": "/a/b", "sha256": "0" * 64}]}),
               layout_raw(config_files_by_service={"api": [{"path": "/a/b", "sha256": "0" * 64}]}),
               layout_raw(config_files_by_service={"api": [{"path": "/a/b", "sha256": "0" * 64}] * 2, "web": [{"path": "/a/b", "sha256": "0" * 64}]}),
               layout_raw(config_files_by_service={"api": [{"path": "/a/b", "sha256": "0" * 64}] * 9, "web": [{"path": "/a/b", "sha256": "0" * 64}]}),
               layout_raw(services={"api": "api"}), layout_raw(ports={"api": 0, "web": 80}),
               layout_raw(public_version_url="http://x/y"), layout_raw(env_file="env"), layout_raw(extra=1),
               layout_raw(override_dir="/a//b"), b"{}", layout_raw().rstrip(b"\n"), layout_raw().replace(b":", b": ", 1)]
        for raw in bad:
            with self.assertRaises(cut.Stop, msg=raw[:60]):
                cut.load_layout(raw, hashlib.sha256(raw).hexdigest())


class Flight(unittest.TestCase):
    def setUp(self):
        raw = layout_raw()
        self.lay = cut.load_layout(raw, hashlib.sha256(raw).hexdigest())
        self.spec = {"images": IMG}
        self.calls, self.overrides = [], []
        self.files = {"/opt/centenario/qa/compose.yml": b"base", "/opt/centenario/qa/api-o.yml": b"api-o",
                      "/opt/centenario/qa/web-o.yml": b"web-o"}
        self.ps = {"api": CID + "\n", "web": CID + "\n"}
        self.rc_up = 0

    def runner(self, argv, timeout):
        self.calls.append(tuple(argv))
        a = tuple(argv)
        assert a[0] == D
        if a[1] == "ps":
            svc = [x for x in a if x.startswith("label=com.docker.compose.service=")][0].split("=")[-1]
            return 0, self.ps[svc].encode()
        if a[1] == "inspect":
            return 0, json.dumps({"cid": a[-1], "image": IMG["api"], "state": "running", "restarting": False,
                                  "restarts": 0, "ip": "10.1.1.2"}).encode()
        if a[1] == "compose":
            return self.rc_up, b""
        return 99, b""

    def io(self, **kw):
        d = dict(runner=self.runner, read_file=lambda p: self.files[p],
                 write_override=lambda svc, img: self.overrides.append((svc, img)) or "/var/o-%s.yml" % svc,
                 http=lambda ip, port, path: (200, b"ok"), fetch_public=lambda url: "f" * 40)
        d.update(kw)
        return cut.HostFlightIO(self.lay, self.spec, **d)

    def test_inspect_returns_the_port_dict(self):
        st = self.io().inspect("api")
        self.assertEqual(st["cid"], CID)
        self.assertEqual(set(st), {"cid", "image", "state", "restarting", "restarts", "ip"})

    def test_ambiguous_or_missing_container_stops(self):
        for out in ("", CID + "\n" + NEWCID + "\n", "zz\n"):
            self.ps["api"] = out
            with self.assertRaises(cut.Stop):
                self.io().inspect("api")

    def test_compose_up_is_image_only_single_service_no_pull_no_build(self):
        self.assertTrue(self.io().compose_up("web"))
        argv = [c for c in self.calls if c[1] == "compose"][0]
        self.assertEqual(self.overrides, [("web", IMG["web"])])
        for flag in ("--no-deps", "--no-build", "--force-recreate"):
            self.assertIn(flag, argv)
        self.assertEqual(argv[argv.index("--pull") + 1], "never")
        self.assertEqual(argv[-1], "web")
        files = [argv[i + 1] for i, x in enumerate(argv) if x == "-f"]
        self.assertEqual(files, ["/opt/centenario/qa/compose.yml", "/opt/centenario/qa/web-o.yml", "/var/o-web.yml"])
        self.assertNotIn("/opt/centenario/qa/api-o.yml", argv)
        self.assertNotIn("down", argv)
        self.assertNotIn("rm", argv)

    def test_compose_file_hash_mismatch_stops_before_any_compose_call(self):
        self.files["/opt/centenario/qa/compose.yml"] = b"tampered"
        with self.assertRaises(cut.Stop):
            self.io().compose_up("api")
        self.assertEqual([c for c in self.calls if c[1] == "compose"], [])
        self.assertEqual(self.overrides, [])

    def test_each_service_uses_its_own_list_and_only_its_own_pins_matter(self):
        self.assertTrue(self.io().compose_up("api"))
        argv = [c for c in self.calls if c[1] == "compose"][-1]
        self.assertEqual([argv[i + 1] for i, x in enumerate(argv) if x == "-f"],
                         ["/opt/centenario/qa/compose.yml", "/opt/centenario/qa/api-o.yml", "/var/o-api.yml"])
        self.files["/opt/centenario/qa/web-o.yml"] = b"tampered"  # web file does not block recreating api
        self.assertTrue(self.io().compose_up("api"))
        with self.assertRaises(cut.Stop):
            self.io().compose_up("web")

    def test_failed_compose_returns_false_not_exception(self):
        self.rc_up = 1
        self.assertFalse(self.io().compose_up("api"))

    def test_http_only_to_pinned_ports_and_public_version_is_string(self):
        io = self.io()
        self.assertEqual(io.http("10.1.1.2", 8080, "/health/ready")[0], 200)
        for port, path in ((22, "/x"), (8080, "x")):
            with self.assertRaises(cut.Stop):
                io.http("10.1.1.2", port, path)
        self.assertEqual(io.public_version(), "f" * 40)
        self.assertEqual(self.io(fetch_public=lambda u: None).public_version(), "")

    def test_make_flight_accepts_the_real_io_shape(self):
        flight = cut.make_flight(self.io(), {"images": IMG}, "e" * 40, lambda: 0.0, lambda n: None)
        self.assertTrue(callable(flight))

    def test_container_lookup_includes_stopped_containers(self):
        """The write quiesce stops the API: `docker ps -q` (running only) would make the flight STOP before recreating it."""
        self.io().inspect("api")
        ps_calls = [c for c in self.calls if c[1] == "ps"]
        self.assertTrue(ps_calls)
        for call in ps_calls:
            self.assertIn("-aq", call)
            self.assertNotIn("-q", call)

    def test_default_public_fetch_takes_the_url_argument(self):
        """_fetch_public is a staticmethod: it must use its `url` parameter, never `self` (NameError in production)."""
        import inspect
        src = inspect.getsource(cut.HostFlightIO._fetch_public)
        self.assertNotIn("self.", src)
        self.assertIn("opener.open(url", src)


if __name__ == "__main__":
    unittest.main()
