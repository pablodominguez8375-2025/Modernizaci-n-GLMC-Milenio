"""Producer gate: nothing is built/signed/published unless the signed policy verifies, the chain resolves and the
classifier says auto-web on installed..HEAD (fast-forward)."""
import datetime as dt
import importlib.util
import os
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("awgate", ROOT / "scripts/qa/qa525-autoweb-gate.py")
G = importlib.util.module_from_spec(spec)
spec.loader.exec_module(G)
D = lambda c: "sha256:" + c * 64  # noqa: E731
SEED = {"sha": "a" * 40, "web_image_digest": D("1"), "api_image_digest": D("2"), "compose_bytes_sha256": D("3"),
        "identity_digest": D("4"), "silo_image_digest": D("5")}
POLICY = {"seed": {"installed": SEED, "sequence": 9}, "first_sequence": 10, "last_sequence": 12, "max_releases": 3,
          "policy_generation": 1, "valid_from": "2026-12-04T00:00:00Z"}
NOW = dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc)


class Gate(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.repo = t.name
        self.pdir = Path(t.name, "ops", "qa525", "autoweb")
        self.pdir.mkdir(parents=True)

    def policy_files(self):
        for name in ("policy.json", "policy.json.sig"):
            (self.pdir / name).write_bytes(b"x")

    def lin(self, merge_base="a" * 40, ahead=2):
        return lambda repo, a, b: {"merge_base": merge_base, "ahead_by": ahead, "changed_files": [],
                                   "changed_files_complete": True, "total_changed_files": 0}

    KEY = "ssh-ed25519 " + "A" * 68 + " sponsor"

    def decide(self, verify=None, lineage=None, result="auto-web", previous=(), key=KEY, rebases=(), tree=None):
        anchor = tempfile.mkdtemp()
        self.addCleanup(__import__("shutil").rmtree, anchor)
        return G.decide(self.repo, "b" * 40, list(previous), now=NOW, verify=verify or (lambda *a, **k: POLICY),
                        lineage=lineage or self.lin(), classify=lambda f, complete, total: {"result": result},
                        signer_pubkey=key, workdir=anchor, rebases=list(rebases),
                        web_tree=tree or (lambda repo, sha: "tree-" + sha))

    def test_no_policy_yet_publishes_nothing(self):
        self.assertEqual(self.decide(), {"publish": False, "reason": "POLICY_ABSENT"})

    def test_auto_web_publishes_with_chain_values(self):
        self.policy_files()
        out = self.decide()
        self.assertEqual((out["publish"], out["sequence"], out["installed"]), (True, 10, SEED))
        self.assertRegex(out["policy_sha256"], r"^[0-9a-f]{64}$")

    def test_every_doubt_publishes_nothing(self):
        self.policy_files()

        def bad(*a, **k):
            raise ValueError("x")
        self.assertEqual(self.decide(verify=bad)["reason"], "POLICY_INVALID")
        self.assertEqual(self.decide(result="manual")["reason"], "CLASSIFIER_MANUAL")
        self.assertEqual(self.decide(lineage=self.lin(merge_base="c" * 40))["reason"], "LINEAGE_NOT_FAST_FORWARD")

        def boom(*a):
            raise RuntimeError()
        self.assertEqual(self.decide(lineage=boom)["reason"], "LINEAGE_UNAVAILABLE")
        bad_prev = [{"policy_sha256": __import__("hashlib").sha256(b"x").hexdigest(),
                     "envelope": {"sequence": 11, "installed": SEED, "candidate": {}}}]
        self.assertEqual(self.decide(previous=bad_prev)["reason"], "CHAIN_PREVIOUS_INVALID")
        self.assertEqual(self.decide(tree=lambda repo, sha: "same")["reason"], "NO_WEB_CHANGE")

    def test_manual_update_moves_the_anchor(self):
        self.policy_files()
        reb = {"at": "2026-12-05T00:00:00Z", "rebase": {"sha": "c" * 40, "api_image_digest": D("8"),
                                                        "web_image_digest": D("9")}}
        seen = {}

        def lin(repo, a, b):
            seen["base"] = a
            return {"merge_base": a, "ahead_by": 1, "changed_files": [], "changed_files_complete": True,
                    "total_changed_files": 0}
        out = self.decide(lineage=lin, rebases=[reb])
        self.assertEqual((out["publish"], out["installed"]["sha"], seen["base"]), (True, "c" * 40, "c" * 40))


    def test_trust_anchor_comes_only_from_the_repo_variable(self):
        """#1105 7438710838: a push replacing policy + signature + an allowed_signers file must not open the gate."""
        self.policy_files()
        (self.pdir / "allowed_signers").write_text('sponsor@pmgm-qa525-autoweb ssh-ed25519 ATTACKER\n')
        seen = {}

        def verify(raw, sig, *, allowed_signers, **k):
            seen["path"] = allowed_signers
            seen["text"] = Path(allowed_signers).read_text()
            return POLICY
        self.assertEqual(self.decide(key="")["reason"], "POLICY_SIGNER_UNSET")
        self.assertEqual(self.decide(key="ssh-rsa AAAA x")["reason"], "POLICY_SIGNER_UNSET")
        self.assertTrue(self.decide(verify=verify)["publish"])
        self.assertFalse(seen["path"].startswith(self.repo))
        self.assertNotIn("ATTACKER", seen["text"])
        self.assertIn("A" * 68, seen["text"])

    def test_main_refuses_a_workdir_inside_the_checkout(self):
        prev = Path(self.repo, "prev.json")
        prev.write_text("[]")
        out = __import__("io").StringIO()
        with __import__("contextlib").redirect_stdout(out):
            G.main([self.repo, "b" * 40, str(prev), str(self.pdir)])
        self.assertIn("GATE_INPUT_INVALID", out.getvalue())


if __name__ == "__main__":
    unittest.main()
