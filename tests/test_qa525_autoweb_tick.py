"""Entrypoint + store of the auto-web tick: closed args, pinned config and modules, missing ChatGPT components STOP,
store state machine (intent makes the state sticky until finish), locks busy -> no-op."""
import hashlib
import importlib.util
import io
import json
import os
import tempfile
import types
import unittest
from contextlib import redirect_stdout
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("awtick", ROOT / "scripts/qa/qa525-autoweb-tick.py")
TK = importlib.util.module_from_spec(spec)
spec.loader.exec_module(TK)
RID = "sha256:" + "ab" * 32


class StoreTests(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.dir = os.path.join(t.name, "s")
        os.mkdir(self.dir, 0o700)
        self.s = TK.Store(self.dir, uid=os.geteuid(), clock=lambda: 1000.0)

    def test_fresh_store_is_idle_and_intent_is_sticky_until_finish(self):
        self.assertEqual((self.s.state(), self.s.last_applied_sequence()), ("IDLE", None))
        self.s.write_intent(RID, 12)
        self.assertEqual((self.s.state(), self.s.last_applied_sequence()), ("BLOCKED", 12))  # crash here = sticky
        with self.assertRaises(FileExistsError):
            self.s.write_intent(RID, 12)  # one slot per release, ever
        self.s.mark("VERIFYING")
        self.s.finish("IDLE", {"code": "ACTIVE"})
        self.assertEqual((self.s.state(), self.s.last_applied_sequence()), ("IDLE", 12))
        names = sorted(os.listdir(self.dir))
        self.assertTrue(any(n.startswith("receipt-") for n in names))
        self.assertTrue(all(os.stat(os.path.join(self.dir, n)).st_mode & 0o777 == 0o600 for n in names))

    def test_corrupt_state_is_blocked_and_unsafe_dir_refused(self):
        with open(os.path.join(self.dir, "state.json"), "w") as fh:
            fh.write('{"state": "WHATEVER"}')
        os.chmod(os.path.join(self.dir, "state.json"), 0o600)
        self.assertEqual(self.s.state(), "BLOCKED")
        os.chmod(self.dir, 0o755)
        with self.assertRaises(TK.Stop):
            TK.Store(self.dir, uid=os.geteuid())

    def test_stale_tmp_of_a_crashed_tick_does_not_wedge(self):
        with open(os.path.join(self.dir, "state.json.new"), "w") as fh:
            fh.write("half")
        self.s.mark("VERIFYING")
        self.assertEqual(self.s.state(), "IDLE")


class LocksTests(unittest.TestCase):
    def test_busy_lock_raises_engine_lockbusy(self):
        with tempfile.NamedTemporaryFile() as f:
            busy = type("LockBusy", (Exception,), {})
            with TK.Locks([f.name], busy):
                with self.assertRaises(busy):
                    TK.Locks([f.name], busy).__enter__()
            with TK.Locks([f.name], busy):
                pass
        with self.assertRaises(TK.Stop):
            TK.Locks(["/nonexistent/lock"], busy).__enter__()


class MainTests(unittest.TestCase):
    def cfg(self, **over):
        c = {"schema": "pmgm-qa525-autoweb-config-v1", "layout": {}, "lock_paths": [],
             "module_sha256": {}, "policy": {"path": "/p", "sig_path": "/p.sig", "allowed_signers": "/a",
                                              "signer": "sponsor"},
             "github": {"gh_path": "/g", "gh_sha256": "0" * 64, "trusted_root": "/r", "trusted_root_sha256": "0" * 64}}
        c.update(over)
        return json.dumps(c).encode()

    def run_main(self, argv, deps):
        out = io.StringIO()
        with redirect_stdout(out):
            rc = TK.main(argv, deps)
        return rc, out.getvalue()

    def test_closed_args_and_config_pin(self):
        raw = self.cfg()
        self.assertEqual(self.run_main(["--tick"], {})[1], "QA525_AUTOWEB=STOP AUTOWEB_ARGS_INVALID\n")
        rc, out = self.run_main(["--tick", "--config-sha256", "0" * 64], {"config_raw": raw})
        self.assertEqual(out, "QA525_AUTOWEB=STOP AUTOWEB_CONFIG_HASH_MISMATCH\n")
        bad = self.cfg(extra=1)
        rc, out = self.run_main(["--tick", "--config-sha256", hashlib.sha256(bad).hexdigest()], {"config_raw": bad})
        self.assertEqual(out, "QA525_AUTOWEB=STOP AUTOWEB_CONFIG_INVALID\n")

    def test_ingest_mode_uses_real_bridge_and_installs_inbox(self):
        raw = self.cfg()
        h = hashlib.sha256(raw).hexdigest()
        with tempfile.TemporaryDirectory() as t:
            state = os.path.join(t, "s")
            os.mkdir(state, 0o700)
            up = os.path.join(t, "up.tar")
            import tarfile
            with tarfile.open(up, "w") as tf:
                for n in ("head.json", "release.json", "attestations.json", "asset.tar"):
                    i = tarfile.TarInfo(n)
                    i.size = 2
                    tf.addfile(i, io.BytesIO(b"{}"))
            load = lambda name, sha: TK._load_pinned(name, hashlib.sha256(
                open(os.path.join(TK.HERE, name), "rb").read()).hexdigest())
            rc, out = self.run_main(["--ingest", up, "--config-sha256", h],
                                    {"config_raw": raw, "load_pinned": load, "state_dir": state,
                                     "uid": os.geteuid()})
            self.assertEqual((rc, out), (0, "QA525_AUTOWEB=INGESTED inbox\n"))
            self.assertTrue(os.path.isfile(os.path.join(state, "inbox", "asset.tar")))
            rc, out = self.run_main(["--ingest", "--config-sha256", h], {"config_raw": raw})
            self.assertEqual(out, "QA525_AUTOWEB=STOP AUTOWEB_ARGS_INVALID\n")

    def test_missing_chatgpt_component_stops(self):
        raw = self.cfg()

        def load(name, sha):
            if name in TK.CHATGPT_MODULES:
                raise TK.Stop("AUTOWEB_COMPONENT_MISSING")
            return types.SimpleNamespace()
        rc, out = self.run_main(["--tick", "--config-sha256", hashlib.sha256(raw).hexdigest()],
                                {"config_raw": raw, "load_pinned": load})
        self.assertEqual((rc, out), (1, "QA525_AUTOWEB=STOP AUTOWEB_COMPONENT_MISSING\n"))

    def test_real_loader_refuses_wrong_hash(self):
        with self.assertRaises(TK.Stop) as c:
            TK._load_pinned("qa525-autoweb-engine.py", "0" * 64)
        self.assertEqual(str(c.exception), "AUTOWEB_COMPONENT_HASH_MISMATCH")
        with self.assertRaises(TK.Stop):
            TK._load_pinned("qa525-autoweb-fetch-does-not-exist.py", "0" * 64)



class GlueTests(unittest.TestCase):
    """Glue to ChatGPT's #1103 interfaces (policy verify / fetch)."""

    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        d = os.path.join(t.name, "s")
        os.mkdir(d, 0o700)
        self.store = TK.Store(d, uid=os.geteuid())
        self.files = {"/p": b'{"g":1}', "/p.sig": b"sig"}
        self.calls = []
        test = self

        class Policy:
            Stop = Exception

            @staticmethod
            def verify(raw, sig, *, allowed_signers, signer, now, previous_generation):
                test.calls.append(previous_generation)
                gen = json.loads(raw)["g"]
                if gen <= previous_generation:
                    raise Exception("POLICY_GENERATION_NOT_MONOTONIC")
                return {"policy_generation": gen}
        self.cfg = json.loads(MainTests().cfg())
        self.load = TK.make_policy_loader(self.cfg, Policy, self.store, None, read=lambda p: self.files[p])

    def test_same_policy_re_verifies_every_tick_new_one_must_be_newer(self):
        self.assertEqual(self.load()["policy_generation"], 1)
        self.assertEqual(self.load()["policy_generation"], 1)  # same bytes accepted again
        self.assertEqual(self.calls, [0, 0])
        self.files["/p"] = b'{"g":1, "x":2}'  # different policy with the same generation -> refused
        with self.assertRaises(Exception):
            self.load()
        self.files["/p"] = b'{"g":2}'
        self.assertEqual(self.load()["policy_generation"], 2)
        self.files["/p"] = b'{"g":1}'  # rollback to an older policy -> refused
        with self.assertRaises(Exception):
            self.load()

    def test_fetch_codes_map_to_no_op_or_reject(self):
        host = types.SimpleNamespace(NetworkDown=type("NetworkDown", (Exception,), {}),
                                     Reject=type("Reject", (Exception,), {"__init__": lambda s, c: setattr(s, "code", c)}))

        class F:
            class Stop(Exception):
                pass
            code = "FETCH_RELEASE_UNAVAILABLE"

            @classmethod
            def fetch(cls, policy, cache, *, http, now):
                raise cls.Stop(cls.code)
        fetch = TK.make_fetcher(F, "/c", None, None, host)
        with self.assertRaises(host.NetworkDown):
            fetch({})
        for code, want in (("FETCH_ATTESTATION_INVALID", "FETCH_ATTESTATION_INVALID"),
                           ("FETCH_OFFLINE_VERIFIER_UNAVAILABLE", "FETCH_OFFLINE_VERIFIER_UNAVAILABLE"),
                           ("secret /root/x", "FETCH_INVALID")):
            F.code = code
            with self.assertRaises(host.Reject) as c:
                fetch({})
            self.assertEqual(c.exception.code, want)


if __name__ == "__main__":
    unittest.main()
