"""qa525-manual-update.py over a simulated docker/HTTP (no host): PASS order backup -> migrations -> grants -> API ->
WEB; migration failure leaves the app untouched; an unhealthy WEB rolls back once; the migrator secret never appears in
argv; the embedded grants SQL equals scripts/grant-pilot-db2.sh; one run per sha."""
import hashlib
import importlib.util
import io
import json
import os
import sys
import tarfile
import tempfile
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("qa525_manual_update", ROOT / "scripts/qa/operators/qa525-manual-update.py")
M = importlib.util.module_from_spec(spec)
spec.loader.exec_module(M)

SHA = "a" * 40
OLD = "e5c40d3af861045ea6ae19356d7cd6054924a4d9"
IMG = {"api": "sha256:" + "1" * 64, "web": "sha256:" + "2" * 64}       # config digests (published)
MAN = {"api": "sha256:" + "6" * 64, "web": "sha256:" + "7" * 64}       # OCI manifest digests (containerd store ids)


def archive(svc, config=None, tag=None):
    buf = io.BytesIO()
    with tarfile.open(fileobj=buf, mode="w:gz") as tf:
        for name, doc in (("manifest.json", [{"Config": "blobs/sha256/" + (config or IMG[svc])[7:],
                                               "RepoTags": [tag or "pmgm-%s:manual-%s" % (svc, SHA)]}]),
                          ("index.json", {"manifests": [{"digest": MAN[svc]}]})):
            data = json.dumps(doc).encode()
            info = tarfile.TarInfo(name)
            info.size = len(data)
            tf.addfile(info, io.BytesIO(data))
    return buf.getvalue()
OLD_IMG = {"api": "sha256:" + "3" * 64, "web": "sha256:" + "4" * 64, "db": "sha256:" + "5" * 64,
           "kc": "sha256:" + "8" * 64}
CIDS = {"api": "a1" * 32, "web": "b2" * 32, "db": "c3" * 32, "kc": "d4" * 32}


def theme_tar(text):
    buf = io.BytesIO()
    with tarfile.open(fileobj=buf, mode="w:gz") as tf:
        for name, data in (("glmch/login/theme.properties", b"parent=keycloak\n"),
                           ("glmch/login/messages/messages_es.properties", text.encode())):
            info = tarfile.TarInfo(name)
            info.size = len(data)
            tf.addfile(info, io.BytesIO(data))
    return buf.getvalue()
SECRET = "s3cret-migrator"


class World:
    def __init__(self, tmp, migrate_rc=0, web_ok=True, store="containerd", migrate_hangs=False):
        self.tmp, self.migrate_rc, self.web_ok, self.store = tmp, migrate_rc, web_ok, store
        self.migrate_hangs, self.removed, self.migrate_kw = migrate_hangs, [], None
        self.images = dict(OLD_IMG)
        self.loaded, self.calls, self.envs, self.stdins = set(), [], [], []
        self.files = [os.path.join(tmp, "compose.json")]
        Path(self.files[0]).write_text("{}")
        self.served = OLD
        self.t = 0
        self.theme_dir, self.restarts = os.path.join(tmp, "opt", "theme", "glmch"), 0
        os.makedirs(os.path.join(self.theme_dir, "login", "messages"), exist_ok=True)
        Path(self.theme_dir, "login", "theme.properties").write_text("parent=keycloak\n")
        Path(self.theme_dir, "login", "messages", "messages_es.properties").write_text("old")

    def run(self, argv, timeout, stdin=None, stdout=None, env=None, **kw):
        self.calls.append(argv)
        self.envs.append(env)
        a = list(argv)
        if a[0] == M.SYSTEMCTL:
            return 3, b"inactive\n"
        a = a[1:]
        if a[0] == "ps" and "label=com.docker.compose.oneoff=True" in a:
            return 0, (("e" * 64 + "\n") if self.migrate_hangs else "").encode()
        if a[:2] == ["rm", "-f"]:
            self.removed.append(a[-1])
            return 0, b""
        if a[0] == "ps":
            svc = [k for k, v in M.SERVICES.items() if "label=com.docker.compose.service=" + v in a][0]
            return 0, (CIDS[svc] + "\n").encode()
        if a[0] == "inspect":
            svc = [k for k, v in CIDS.items() if v == a[-1]][0]
            doc = {"Id": a[-1], "Image": self.images[svc], "State": {"Status": "running"}, "RestartCount": 0,
                   "Config": {"Env": ["ConnectionStrings__MainDatabase=Host=postgres;Database=pmgm;Username=pmgm_runtime;"
                                      "Password=rt"] if svc == "api" else [],
                              "Labels": {"com.docker.compose.project.config_files": ",".join(self.files),
                                         "com.docker.compose.project.working_dir": self.tmp,
                                         "com.docker.compose.project.environment_file": ""}},
                   "NetworkSettings": {"Networks": {"net": {"IPAddress": "10.0.0.%d" % (len(svc))}}},
                   "Mounts": [{"Source": self.theme_dir, "Destination": M.THEME_DEST}] if svc == "kc" else []}
            return 0, json.dumps(doc).encode()
        if a[0] == "restart":
            self.restarts += 1
            return 0, b""
        if a[0] == "load":
            self.loaded.add(a[-1])
            return 0, b""
        if a[:2] == ["image", "inspect"]:
            svc = "api" if "pmgm-api:" in a[-1] else "web"
            return 0, ((MAN if self.store == "containerd" else IMG)[svc] + "\n").encode()
        if a[0] == "exec":
            cmd = " ".join(a)
            self.stdins.append(stdin)
            if "select 1" in cmd:
                return 0, b"1\n"
            if "pg_dump" in cmd:
                stdout.write(b"PGDMP" + b"x" * 4096)
                return 0, b""
            if "pg_restore" in cmd:
                return 0, b"; TABLE DATA core members\n"
            if "psql" in cmd:
                return 0, b""
        if a[0] == "compose":
            if "run" in a:
                self.migrate_kw = dict(kw, stdout=stdout)
                if self.migrate_hangs:
                    raise M.subprocess.TimeoutExpired(argv, timeout)
                stdout.write(b"migrator says hi\n")
                return self.migrate_rc, b""
            svc = a[-1]
            override = a[a.index("up") - 1]
            image = Path(override).read_text().split("image: ")[1].strip()
            key = "api" if svc == "api" else "web"
            self.images[key] = image
            if key == "web":
                self.served = SHA if (image in (IMG["web"], MAN["web"]) and self.web_ok) else OLD if image == OLD_IMG["web"] else ""
            return 0, b""
        raise AssertionError(argv)

    def http(self, ip, port, path):
        if path == "/qa-version.json":
            return 200, json.dumps({"source_sha": self.served}).encode()
        if path == "/health/web":
            return (200, b"") if self.served else (502, b"")
        return 200, b""

    def clock(self):
        self.t += 100
        return self.t


class ManualUpdateTests(unittest.TestCase):
    def manifest_v2(self, text):
        data = theme_tar(text)
        Path(self.src, "keycloak-theme.tar.gz").write_bytes(data)
        man = json.loads(Path(self.src, "manifest.json").read_text())
        man.update(schema=M.SCHEMA_V2, theme={"file": "keycloak-theme.tar.gz", "sha256": hashlib.sha256(data).hexdigest()})
        raw = (json.dumps(man, sort_keys=True, separators=(",", ":")) + "\n").encode()
        Path(self.src, "manifest.json").write_bytes(raw)
        self.msha = hashlib.sha256(raw).hexdigest()

    def test_theme_changed_is_swapped_and_keycloak_restarted(self):
        self.manifest_v2("rut-login")
        w = World(self.td.name)
        with mock.patch.object(M, "THEME_HOST_PREFIX", self.td.name):
            r = self.go(w)
        self.assertEqual((r["result"], r["theme"], w.restarts), ("PASS", "UPDATED", 1))
        self.assertEqual(Path(w.theme_dir, "login", "messages", "messages_es.properties").read_text(), "rut-login")
        self.assertTrue([d for d in os.listdir(os.path.dirname(w.theme_dir)) if ".superseded-" in d])

    def test_theme_unchanged_does_not_restart_keycloak(self):
        self.manifest_v2("old")
        w = World(self.td.name)
        with mock.patch.object(M, "THEME_HOST_PREFIX", self.td.name):
            r = self.go(w)
        self.assertEqual((r["theme"], w.restarts), ("UNCHANGED", 0))

    def test_theme_archive_with_traversal_is_refused(self):
        buf = io.BytesIO()
        with tarfile.open(fileobj=buf, mode="w:gz") as tf:
            info = tarfile.TarInfo("glmch/../../etc/x")
            info.size = 1
            tf.addfile(info, io.BytesIO(b"x"))
        path = os.path.join(self.td.name, "t.tgz")
        Path(path).write_bytes(buf.getvalue())
        with self.assertRaises(M.Stop):
            M._extract_theme(path, os.path.join(self.td.name, "out"))

    def setUp(self):
        self.td = tempfile.TemporaryDirectory()
        tmp = self.td.name
        self.src = os.path.join(tmp, "src")
        os.mkdir(self.src)
        man = {"schema": M.SCHEMA, "sha": SHA}
        for svc in ("api", "web"):
            data = archive(svc)
            Path(self.src, svc + "-image.tar.gz").write_bytes(data)
            man[svc] = {"file": svc + "-image.tar.gz", "sha256": hashlib.sha256(data).hexdigest(), "image_id": IMG[svc]}
        raw = (json.dumps(man, sort_keys=True, separators=(",", ":")) + "\n").encode()
        Path(self.src, "manifest.json").write_bytes(raw)
        self.msha = hashlib.sha256(raw).hexdigest()
        self.secrets = os.path.join(tmp, "srv01.env")
        Path(self.secrets).write_text("OTHER=x\n%s='%s'\n" % (M.MIGRATOR_KEY, SECRET))
        os.chmod(self.secrets, 0o600)
        self.patches = [mock.patch.object(M, "STATE", os.path.join(tmp, "state")),
                        mock.patch.object(M, "BACKUPS", os.path.join(tmp, "backups")),
                        mock.patch.object(M.os, "lstat", self._lstat)]
        for p in self.patches:
            p.start()

    def tearDown(self):
        for p in self.patches:
            p.stop()
        self.td.cleanup()

    @staticmethod
    def _lstat(path, _real=os.lstat):
        st = _real(path)
        return os.stat_result((st.st_mode, st.st_ino, st.st_dev, st.st_nlink, 0, 0, st.st_size,
                               st.st_atime, st.st_mtime, st.st_ctime))

    def host(self, world):
        return M.Host(run=world.run, http=world.http, clock=world.clock, sleep=lambda s: None)

    def go(self, world):
        return M.run(self.host(world), SHA, self.src, self.msha, secrets_env=self.secrets)

    def test_pass_order_and_secret_never_in_argv(self):
        w = World(self.td.name)
        r = self.go(w)
        self.assertEqual(r["result"], "PASS")
        self.assertEqual((w.images["api"], w.images["web"]), (MAN["api"], MAN["web"]))
        kinds = []
        for a in w.calls:
            s = " ".join(a)
            for k in ("pg_dump", "pg_restore", " run ", "SET ROLE", "psql -U", "up -d"):
                if k in s and k not in kinds[-1:]:
                    kinds.append(k)
        self.assertLess(kinds.index("pg_dump"), kinds.index(" run "))
        self.assertTrue(all(SECRET not in " ".join(a) for a in w.calls))
        migr = [e for a, e in zip(w.calls, w.envs) if " run " in " ".join(a)][0]
        self.assertIn("Username=pmgm_migrator", migr["ConnectionStrings__MainDatabase"])
        self.assertIn("Password=" + SECRET, migr["ConnectionStrings__MainDatabase"])
        grants = [s for s in w.stdins if s and s.startswith(b"SET ROLE pmgm_migrator;")]
        self.assertEqual(len(grants), 1)

    def test_migration_failure_leaves_app_unchanged(self):
        w = World(self.td.name, migrate_rc=1)
        with self.assertRaises(M.Stop) as e:
            self.go(w)
        self.assertEqual(e.exception.args[0], "MIGRATIONS_FAILED_APP_UNCHANGED")
        self.assertEqual((w.images["api"], w.images["web"]), (OLD_IMG["api"], OLD_IMG["web"]))

    def test_migration_timeout_removes_oneoff_and_leaves_app_unchanged(self):
        w = World(self.td.name, migrate_hangs=True)
        with self.assertRaises(M.Stop) as e:
            self.go(w)
        self.assertEqual(e.exception.args[0], "MIGRATIONS_TIMEOUT_APP_UNCHANGED")
        self.assertEqual(w.removed, ["e" * 64])
        self.assertEqual((w.images["api"], w.images["web"]), (OLD_IMG["api"], OLD_IMG["web"]))
        self.assertFalse(any("up" in a for a in w.calls if "compose" in a))

    def test_migrator_output_goes_to_root_only_log(self):
        w = World(self.td.name)
        self.go(w)
        self.assertTrue(w.migrate_kw.get("merge_stderr"))
        log = os.path.join(M.STATE, "%s.%s" % (SHA, M.RUN_ID), "migrator.log")
        self.assertEqual(Path(log).read_bytes(), b"migrator says hi\n")
        self.assertEqual(os.stat(log).st_mode & 0o777, 0o600)

    def test_children_never_inherit_the_terminal_stdin(self):
        code = "import sys; print(len(sys.stdin.read()))"
        rc, out = M.Host._subprocess([sys.executable, "-I", "-c", code], 30)
        self.assertEqual((rc, out.strip()), (0, b"0"))
        rc, out = M.Host._subprocess([sys.executable, "-I", "-c", code], 30, stdin=b"abc")
        self.assertEqual((rc, out.strip()), (0, b"3"))

    def test_unhealthy_web_rolls_back_once(self):
        w = World(self.td.name, web_ok=False)
        with self.assertRaises(M.Stop) as e:
            self.go(w)
        self.assertEqual(e.exception.args[0], "WEB_UNHEALTHY_ROLLED_BACK")
        self.assertEqual(w.images["web"], OLD_IMG["web"])
        self.assertEqual(w.images["api"], MAN["api"])

    def test_classic_store_config_digest_also_accepted(self):
        w = World(self.td.name, store="classic")
        self.assertEqual(self.go(w)["result"], "PASS")
        self.assertEqual((w.images["api"], w.images["web"]), (IMG["api"], IMG["web"]))

    def test_archive_of_another_image_is_refused(self):
        path = os.path.join(self.td.name, "x.tar.gz")
        Path(path).write_bytes(archive("api", config="sha256:" + "9" * 64))
        with self.assertRaises(M.Stop):
            M.image_refs(path, IMG["api"], "pmgm-api:manual-" + SHA)
        Path(path).write_bytes(archive("api", tag="evil:latest"))
        with self.assertRaises(M.Stop):
            M.image_refs(path, IMG["api"], "pmgm-api:manual-" + SHA)

    def test_one_run_per_sha(self):
        self.go(World(self.td.name))
        with self.assertRaises(M.Stop) as e:
            self.go(World(self.td.name))
        self.assertEqual(e.exception.args[0], "ALREADY_RUN_FOR_THIS_SHA")

    def test_manifest_hash_mismatch_stops_before_anything(self):
        w = World(self.td.name)
        with self.assertRaises(M.Stop):
            M.run(self.host(w), SHA, self.src, "0" * 64, secrets_env=self.secrets)
        self.assertEqual(w.calls, [])

    def test_check_is_read_only(self):
        w = World(self.td.name)
        f = M.check(self.host(w), SHA, self.src, self.msha, secrets_env=self.secrets)
        self.assertEqual(f["current"], OLD)
        mutating = ("load", "compose", "pg_dump", "run")
        self.assertFalse([a for a in w.calls if any(m in a for m in mutating)])
        self.assertFalse(os.path.exists(os.path.join(self.td.name, "state")))

    def test_grants_sql_is_the_repo_script(self):
        self.assertEqual(M.GRANTS_SQL, M.grants_sql((ROOT / "scripts/grant-pilot-db2.sh").read_text()))

    def test_args(self):
        with self.assertRaises(M.Stop):
            M.parse_args(["--run", SHA, "/tmp/x", self.msha])
        self.assertEqual(M.parse_args(["--check", SHA, "/home/soporte/qa525-manual-" + SHA, self.msha])[0], "--check")

    def test_connection_string_rewrite(self):
        out = M.with_credentials("Host=postgres;Port=5432;Database=pmgm;Username=pmgm_runtime;Password=x", "m", "p")
        self.assertEqual(out, "Host=postgres;Port=5432;Database=pmgm;Username=m;Password=p")


if __name__ == "__main__":
    unittest.main()
