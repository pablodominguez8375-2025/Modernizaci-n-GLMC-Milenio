import hashlib
import importlib.util
import io
import json
import os
import pathlib
import re
import tarfile
import tempfile
import unittest
from contextlib import redirect_stdout
from unittest import mock

OPS = pathlib.Path(__file__).resolve().parent.parent / "scripts/qa/operators"
spec = importlib.util.spec_from_file_location("kcu", OPS / "qa525-keycloak-update.py")
kcu = importlib.util.module_from_spec(spec)
spec.loader.exec_module(kcu)

SHA = "ab" * 20
CFG_DIGEST = "sha256:" + "c1" * 32
MAN_DIGEST = "sha256:" + "d2" * 32
PREV = "sha256:" + "29" * 32
CIDS = {"keycloak": "a" * 64, "postgres": "b" * 64, "api": "c" * 64}


class FakeHost:
    def __init__(self, tmp, mapper="custom", timer="inactive", start_ok=True, aud_ok=True, version="26.7.3"):
        self.tmp, self.timer, self.start_ok, self.aud_ok = tmp, timer, start_ok, aud_ok
        self.kc_image, self.kc_state, self.kc_db_version = PREV, "running", version
        self.mapper = mapper
        self.loaded, self.restored, self.dropped, self.ups = False, False, False, []
        self.files = [os.path.join(tmp, "compose.recovery.json"), os.path.join(tmp, "compose.theme.json")]
        for f in self.files:
            open(f, "w").write("{}")
        self.clock_t = 0
        self.host = kcu.Host(run=self._run, http=self._http, clock=lambda: self.clock_t, sleep=self._sleep,
                             free=lambda p: 50 << 30)

    def _sleep(self, s):
        self.clock_t += s

    def _doc(self, svc):
        env = {"keycloak": ["KC_DB_URL=jdbc:postgresql://postgres:5432/pmgm_keycloak", "KC_HTTP_RELATIVE_PATH=/identity",
                            "KC_BOOTSTRAP_ADMIN_PASSWORD=TOPSECRET"],
               "postgres": ["POSTGRES_USER=x"], "api": []}[svc]
        image = self.kc_image if svc == "keycloak" else "sha256:" + "ee" * 32
        state = self.kc_state if svc == "keycloak" else "running"
        return {"Id": CIDS[svc], "Image": image, "State": {"Status": state},
                "Config": {"Env": env, "Labels": {"com.docker.compose.project.config_files": ",".join(self.files),
                                                  "com.docker.compose.project.working_dir": self.tmp}},
                "NetworkSettings": {"Networks": {"lab": {"IPAddress": {"keycloak": "10.0.0.2", "postgres": "10.0.0.3",
                                                                        "api": "10.0.0.4"}[svc]}}}}

    def _http(self, ip, port, path):
        if ip == "10.0.0.2":
            ok = self.kc_state == "running" and (self.kc_image == PREV or self.start_ok)
            return (200 if ok and path == "/identity/realms/pmgm/.well-known/openid-configuration" else 0), b""
        return (200 if path == "/health/ready" else 0), b""

    def _run(self, argv, timeout, stdin=None, stdout=None):
        a = list(argv)
        if a[0] == kcu.SYSTEMCTL:
            return 0, (self.timer + "\n").encode()
        assert a[0] == kcu.DOCKER, a
        a = a[1:]
        if a[0] == "ps":
            svc = [x.rsplit("=", 1)[1] for x in a if x.startswith("label=com.docker.compose.service=")][0]
            return 0, (CIDS[svc] + "\n").encode()
        if a[0] == "inspect":
            svc = [k for k, v in CIDS.items() if v == a[-1]][0]
            return 0, json.dumps(self._doc(svc)).encode()
        if a[:2] == ["image", "inspect"]:
            ref = a[-1]
            if "org.opencontainers.image.version" in a[3]:
                return 0, {PREV: b"26.7.3\n", MAN_DIGEST: b"26.8.4\n"}.get(ref, b"\n")
            return (0, (MAN_DIGEST + "\n").encode()) if self.loaded else (1, b"")
        if a[0] == "load":
            self.loaded = True
            return 0, b""
        if a[0] == "stop":
            self.kc_state = "exited"
            return 0, b""
        if a[0] == "compose":
            ov = [x for x in a if x.startswith(kcu.STATE)]
            assert len(ov) == 1, a  # never stacks an older override
            img = re.search(r"image: (sha256:[0-9a-f]{64})", open(ov[0]).read()).group(1)
            self.ups.append(img)
            self.kc_image, self.kc_state = img, "running"
            if img == MAN_DIGEST and self.start_ok:
                self.kc_db_version = "26.8.4"
            return 0, b""
        if a[0] == "exec":
            body = a[1:]
            if body[0] == "-i":
                body = body[1:]
            cid, cmd = body[0], body[1:]
            if cid == CIDS["postgres"]:
                if cmd[0] == "pg_restore":
                    return 0, b"; TABLE DATA public realm\n"
                script = cmd[2]
                if "pg_dump" in script:
                    stdout.write(b"PGDMP" + b"x" * 4096)
                    return 0, b""
                if "pg_restore" in script:
                    self.restored = True
                    self.kc_db_version = "26.7.3"
                    return 0, b""
                q = stdin.decode()
                tag = b"SET\n" if q.startswith("SET ") else b""  # like psql -At: the SET command tag comes first
                if "DROP DATABASE" in q:
                    self.dropped = True
                    return 0, b""
                if "protocol_mapper" in q:
                    rows = (["access.token.claim=true", "included.custom.audience=pmgm-api"] if self.mapper == "custom"
                            else ["access.token.claim=true", "included.client.audience=pmgm-api"])
                    return 0, tag + ("\n".join(rows) + "\n").encode()
                if "migration_model" in q:
                    return 0, tag + (self.kc_db_version + "\n").encode()
                if "pg_database" in q:
                    return 0, tag + b"pmgm_kc_owner\n"
                raise AssertionError(q)
            if cid == CIDS["keycloak"]:
                if cmd[0] == "sh":
                    assert "TOPSECRET" not in " ".join(cmd)
                    return 0, b""
                if cmd[0] == "rm":
                    return 0, b""
                k = cmd[1:]
                if k[1] == "clients":
                    return 0, json.dumps([{"id": "w", "clientId": "pmgm-web"}]).encode()
                if k[1] == "users":
                    return 0, json.dumps([{"id": "u-secret"}]).encode()
                if k[1].endswith("generate-example-access-token"):
                    return 0, json.dumps({"aud": ["pmgm-api"] if self.aud_ok else "account"}).encode()
        raise AssertionError(argv)


def make_payload(base):
    src = os.path.join(base, "qa525-keycloak-" + SHA)
    os.makedirs(src)
    tar = os.path.join(src, "keycloak-image.tar.gz")
    with tarfile.open(tar, "w:gz") as tf:
        for name, obj in (("manifest.json", [{"Config": "blobs/sha256/" + CFG_DIGEST[7:],
                                              "RepoTags": ["pmgm-keycloak:qa-" + SHA]}]),
                          ("index.json", {"manifests": [{"digest": MAN_DIGEST}]})):
            raw = json.dumps(obj).encode()
            info = tarfile.TarInfo(name)
            info.size = len(raw)
            tf.addfile(info, io.BytesIO(raw))
    m = {"schema": kcu.SCHEMA, "sha": SHA, "keycloak_version": "26.8.4",
         "image": {"file": "keycloak-image.tar.gz", "sha256": hashlib.sha256(open(tar, "rb").read()).hexdigest(),
                   "image_id": CFG_DIGEST}}
    raw = json.dumps(m).encode()
    open(os.path.join(src, "manifest.json"), "wb").write(raw)
    return src, hashlib.sha256(raw).hexdigest()


class Case(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.tmp = t.name
        self.src, self.msha = make_payload(self.tmp)
        state, backups = os.path.join(self.tmp, "state"), os.path.join(self.tmp, "backups")
        for p in (mock.patch.object(kcu, "STATE", state), mock.patch.object(kcu, "BACKUPS", backups),
                  mock.patch.object(kcu, "SRC", re.compile(r".*qa525-keycloak-[0-9a-f]{40}\Z")),
                  mock.patch.object(kcu.os, "geteuid", return_value=0)):
            p.start()
            self.addCleanup(p.stop)

    def go(self, args, fake):
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = kcu.main(args, host=fake.host)
        return rc, buf.getvalue()

    def test_check_ok_is_read_only(self):
        f = FakeHost(self.tmp)
        rc, out = self.go(["--check", SHA, self.src, self.msha], f)
        self.assertEqual(rc, 0, out)
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=CHECK_OK current=26.7.3 target=26.8.4 kc_now=%s mapper=custom\n"
                         % PREV[7:19])
        self.assertEqual((f.loaded, f.ups, f.dropped), (False, [], False))

    def test_check_stops_when_mapper_not_switched(self):
        rc, out = self.go(["--check", SHA, self.src, self.msha], FakeHost(self.tmp, mapper="client"))
        self.assertEqual((rc, out), (1, "QA525_KEYCLOAK_UPDATE=STOP MAPPER_NOT_CUSTOM\n"))

    def test_check_stops_with_timer_active_or_bad_manifest(self):
        rc, out = self.go(["--check", SHA, self.src, self.msha], FakeHost(self.tmp, timer="active"))
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=STOP AUTOWEB_TIMER_ACTIVE\n")
        rc, out = self.go(["--check", SHA, self.src, "0" * 64], FakeHost(self.tmp))
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=STOP MANIFEST_HASH_MISMATCH\n")

    def test_run_pass(self):
        f = FakeHost(self.tmp)
        rc, out = self.go(["--run", SHA, self.src, self.msha], f)
        self.assertEqual(rc, 0, out)
        self.assertTrue(out.startswith("QA525_KEYCLOAK_UPDATE=PASS sha=%s version=26.8.4 image=%s token_aud_api=yes "
                                       "backup_sha256=" % (SHA[:12], MAN_DIGEST[7:19])), out)
        self.assertEqual(f.ups, [MAN_DIGEST])
        self.assertFalse(f.dropped)
        self.assertNotIn("u-secret", out)
        self.assertNotIn("TOPSECRET", out)
        st = json.load(open(os.path.join(kcu.STATE, SHA + ".json")))
        self.assertEqual((st["prev_image"], st["owner"], st["kdb"]), (PREV, "pmgm_kc_owner", "pmgm_keycloak"))
        dumps = os.listdir(kcu.BACKUPS)
        self.assertEqual(len(dumps), 1)
        self.assertEqual(oct(os.stat(os.path.join(kcu.BACKUPS, dumps[0])).st_mode & 0o777), "0o600")

    def test_second_run_of_same_sha_is_refused(self):
        self.go(["--run", SHA, self.src, self.msha], FakeHost(self.tmp))
        rc, out = self.go(["--run", SHA, self.src, self.msha], FakeHost(self.tmp))
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=STOP RUN_ALREADY_ATTEMPTED\n")

    def test_not_ready_rolls_back_db_and_image(self):
        f = FakeHost(self.tmp, start_ok=False)
        rc, out = self.go(["--run", SHA, self.src, self.msha], f)
        self.assertEqual((rc, out), (1, "QA525_KEYCLOAK_UPDATE=STOP KEYCLOAK_NOT_READY_ROLLED_BACK\n"))
        self.assertEqual(f.ups, [MAN_DIGEST, PREV])
        self.assertTrue(f.dropped and f.restored)
        self.assertEqual((f.kc_image, f.kc_db_version), (PREV, "26.7.3"))

    def test_token_without_api_audience_rolls_back(self):
        f = FakeHost(self.tmp, aud_ok=False)
        rc, out = self.go(["--run", SHA, self.src, self.msha], f)
        self.assertEqual((rc, out), (1, "QA525_KEYCLOAK_UPDATE=STOP TOKEN_AUD_API_NO_ROLLED_BACK\n"))
        self.assertEqual(f.kc_image, PREV)

    def test_manual_rollback_after_pass(self):
        f = FakeHost(self.tmp)
        self.go(["--run", SHA, self.src, self.msha], f)
        rc, out = self.go(["--rollback", SHA], f)
        self.assertEqual((rc, out), (0, "QA525_KEYCLOAK_UPDATE=ROLLED_BACK sha=%s version=26.7.3 image=%s\n"
                                     % (SHA[:12], PREV[7:19])))
        self.assertTrue(f.restored)
        self.assertEqual(f.kc_image, PREV)

    def test_retry_after_stop_before_state_file(self):
        f = FakeHost(self.tmp)
        os.makedirs(os.path.join(kcu.STATE, SHA))  # left by a STOP after the image load and before the state file
        rc, out = self.go(["--run", SHA, self.src, self.msha], f)
        self.assertEqual(rc, 0, out)

    def test_rollback_without_state(self):
        rc, out = self.go(["--rollback", SHA], FakeHost(self.tmp))
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=STOP NO_STATE_FOR_SHA\n")

    def test_already_at_target(self):
        f = FakeHost(self.tmp)
        f.kc_image = MAN_DIGEST
        rc, out = self.go(["--check", SHA, self.src, self.msha], f)
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=STOP ALREADY_AT_TARGET_VERSION\n")

    def test_args(self):
        rc, out = self.go(["--run", SHA], FakeHost(self.tmp))
        self.assertEqual(out, "QA525_KEYCLOAK_UPDATE=STOP ARGS_INVALID\n")


if __name__ == "__main__":
    unittest.main()
