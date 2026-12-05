"""Real engine + REAL host adapter over a simulated docker/HTTP (no host): auto-web PASS recreates only WEB with the
image-only override, a failed health rolls back once to the measured baseline, the API is never recreated, argv are
closed, and lessons of 2026-12-04 hold (ps -aq, version from the container IP, never DNS)."""
import copy
import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def _load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


T = _load("awh_fixtures", ROOT / "tests" / "test_qa525_vnext_release_envelope.py")
ENGINE = _load("awh_engine", ROOT / "scripts/qa/qa525-autoweb-engine.py")
H = _load("awh_host", ROOT / "scripts/qa/qa525-autoweb-host.py")
D = T.D
LAYOUT = {"project": "centenario-qa-lab2", "project_dir": "/opt/centenario/qa", "env_file": "/etc/pmgm/srv01.env",
          "network": "net", "services": {"api": "api", "web": "web"}, "ports": {"api": 8080, "web": 80},
          "config_files_by_service": {"web": [{"path": "/opt/centenario/qa/docker-compose.yml",
                                               "sha256": __import__("hashlib").sha256(b"compose").hexdigest()}]}}
COMPOSE_SHA = "sha256:" + __import__("hashlib").sha256(b"compose").hexdigest()
INSTALLED = dict(T.INSTALLED, compose_bytes_sha256=COMPOSE_SHA)  # what the simulated host really measures


def make(files=None):
    return T.make(files or T.UI, installed=INSTALLED)


class World:
    """Simulated docker + HTTP.  `web_ok` decides whether a recreated WEB comes up healthy."""

    def __init__(self, web_ok=True, rollback_ok=True):
        self.c = {"api": {"cid": "1" * 64, "image": T.INSTALLED["api_image_digest"], "sha": None},
                  "web": {"cid": "2" * 64, "image": T.INSTALLED["web_image_digest"], "sha": T.INST}}
        self.web_ok, self.rollback_ok, self.argv, self.n = web_ok, rollback_ok, [], 3
        self.images = {}
        self.override = None

    def run(self, argv, timeout):
        self.argv.append(argv)
        a = list(argv)
        assert a[0] == H.DOCKER
        if a[1] == "ps":
            svc = next(x for x in a if x.startswith("label=com.docker.compose.service=")).split("=", 2)[2]
            assert "-aq" in a
            return 0, (self.c[svc]["cid"] + "\n").encode()
        if a[1] == "inspect":
            cid = a[-1]
            svc = next(s for s, c in self.c.items() if c["cid"] == cid)
            c = self.c[svc]
            st = {"cid": cid, "image": c["image"], "state": "running", "restarting": False, "restarts": 0,
                  "ip": "10.0.0.%d" % (2 if svc == "api" else 3)}
            return 0, json.dumps(st).encode()
        if a[1] == "load":
            self.images[T.D("8")] = T.image_config()
            return 0, b""
        if a[1:3] == ["image", "inspect"]:
            return (0, json.dumps(self.images[a[-1]]).encode()) if a[-1] in self.images else (1, b"")
        if a[1] == "compose":
            assert a[-1] == "web" and "--no-deps" in a and "--pull" in a and "never" in a, a
            image = self.override
            ok = self.web_ok if image == T.D("8") else self.rollback_ok
            self.n += 1
            self.c["web"] = {"cid": ("%x" % self.n) * 64, "image": image,
                             "sha": (T.CAND if image == T.D("8") else T.INST) if ok else None}
            return 0, b""
        raise AssertionError(a)

    def http(self, ip, port, path):
        svc = "api" if ip.endswith(".2") else "web"
        if svc == "api":
            assert (port, path) == (8080, "/health/ready")
            return 200, b""
        sha = self.c["web"]["sha"]
        if sha is None:
            return 502, b""
        if path == "/health/web":
            return 200, b"ok"
        assert path == "/qa-version.json"
        return 200, json.dumps({"environment": "QA_SYNTHETIC", "source_sha": sha}).encode()

    def write_override(self, service, image):
        assert service == "web"
        self.override = image
        return "/var/lib/pmgm-qa525-autoweb/override-web.yml"


class Store:
    def __init__(self, state="IDLE"):
        self.s, self.intents, self.marks, self.receipts = state, [], [], []

    def state(self):
        return self.s

    def last_applied_sequence(self):
        return 11

    def write_intent(self, release_id, seq):
        self.intents.append((release_id, seq))

    def mark(self, phase):
        self.marks.append(phase)

    def finish(self, state, receipt):
        self.s = state
        self.receipts.append(receipt)


class Plane:
    def __enter__(self):
        return self

    def __exit__(self, *a):
        return False


def policy():
    p = {k: T.EXPECT[k] for k in T.EXPECT if k not in ("installed", "last_applied_sequence")}
    return p


class Clock:
    def __init__(self):
        self.t = 0.0

    def __call__(self):
        return self.t

    def sleep(self, s):
        self.t += s


def build(world, store, raw=None):
    clock = Clock()
    return H.Host(layout=LAYOUT, pins={"policy_fields": tuple(policy())}, store=store, plane_factory=Plane,
                  policy_loader=policy,
                  fetcher=lambda p: {"envelope_raw": raw or make(), "image_tar": "/cache/web.tar",
                                     "attestation_ok": True},
                  measure_identity=lambda: {"identity_digest": T.INSTALLED["identity_digest"],
                                            "silo_image_digest": T.INSTALLED["silo_image_digest"]},
                  runner=world.run, http=world.http, read_file=lambda p: b"compose",
                  write_override=world.write_override, clock=clock, sleep=clock.sleep)


class EndToEnd(unittest.TestCase):
    def tick(self, world, store=None, raw=None):
        store = store or Store()
        out = ENGINE.tick(build(world, store, raw), T.NOW, envelope_module=T.E, classifier_module=T.C)
        return out, store

    def test_auto_web_pass_recreates_only_web_with_target_image(self):
        w = World()
        out, store = self.tick(w)
        self.assertEqual((out["outcome"], out["code"], out["spent"]), ("auto-web", "ACTIVE", True), out)
        self.assertEqual(w.c["web"]["image"], T.D("8"))
        self.assertEqual(w.c["api"]["cid"], "1" * 64)  # API never recreated
        composes = [a for a in w.argv if a[1] == "compose"]
        self.assertEqual(len(composes), 1)
        self.assertEqual(store.intents, [(json.loads(make())["release_id"], 12)])
        self.assertEqual(store.receipts[-1]["code"], "ACTIVE")

    def test_unhealthy_web_rolls_back_once_to_measured_baseline(self):
        w = World(web_ok=False)
        out, store = self.tick(w)
        self.assertEqual((out["outcome"], out["code"], out["state"]), ("BLOCKED", "ROLLED_BACK_ONCE", "BLOCKED"))
        self.assertEqual(w.c["web"]["image"], T.INSTALLED["web_image_digest"])
        self.assertEqual(len([a for a in w.argv if a[1] == "compose"]), 2)
        self.assertEqual(store.marks, ["VERIFYING", "ROLLING_BACK"])

    def test_failed_rollback_is_critical(self):
        out, _ = self.tick(World(web_ok=False, rollback_ok=False))
        self.assertEqual((out["code"], out["critical"]), ("ROLLBACK_FAILED", True))

    def test_manual_release_touches_nothing(self):
        w = World()
        out, store = self.tick(w, raw=make([T.F("backend/src/Migrations/20261114_X.cs")]))
        self.assertEqual((out["outcome"], out["next_action"]), ("manual", "PENDING_SPONSOR"))
        self.assertFalse([a for a in w.argv if a[1] in ("compose", "load")])
        self.assertEqual(store.intents, [])

    def test_installed_measurement_comes_from_the_host_not_the_envelope(self):
        w = World()
        w.c["web"]["sha"] = "c" * 40  # host serves something else than the envelope's `installed`
        out, store = self.tick(w)
        self.assertEqual(out["outcome"], "reject")
        self.assertFalse([a for a in w.argv if a[1] == "compose"])

    def test_api_drift_before_apply_is_reject_without_spending(self):
        w = World()
        host = build(w, Store())
        real_inspect = host.d.inspect
        calls = {"n": 0}

        def inspect(svc):
            st = real_inspect(svc)
            if svc == "api":
                calls["n"] += 1
                if calls["n"] > 1:
                    st = dict(st, restarts=5)
            return st
        host.d.inspect = inspect
        out = ENGINE.tick(host, T.NOW, envelope_module=T.E, classifier_module=T.C)
        self.assertEqual((out["outcome"], out["code"], out["spent"]), ("reject", "INVARIANT_DRIFT_PRE", False))

    def test_web_only_port_single_use(self):
        d = H.Docker(LAYOUT, World().run, None, lambda p: b"compose", lambda s, i: "/x")
        port = H.WebOnly(d, D("8"), D("1"))
        with self.assertRaises(H.Stop):
            port.rollback()
        port.apply()
        with self.assertRaises(H.Stop):
            port.apply()
        port.rollback()
        with self.assertRaises(H.Stop):
            port.rollback()
        with self.assertRaises(H.Stop):
            H.WebOnly(d, D("8"), D("8"))

    def test_compose_pin_mismatch_stops_before_recreate(self):
        w = World()
        d = H.Docker(LAYOUT, w.run, w.http, lambda p: b"tampered", w.write_override)
        with self.assertRaises(H.Stop):
            d.up_web(D("8"))
        self.assertFalse([a for a in w.argv if a[1] == "compose"])


if __name__ == "__main__":
    unittest.main()
