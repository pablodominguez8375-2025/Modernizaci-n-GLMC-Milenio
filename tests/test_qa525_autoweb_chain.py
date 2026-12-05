"""Producer chain resolver (#1010 decision A): seed -> unbroken chain of this policy's releases -> next."""
import importlib.util
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("awchain", ROOT / "scripts/qa/qa525-autoweb-chain.py")
CH = importlib.util.module_from_spec(spec)
spec.loader.exec_module(CH)
D = lambda c: "sha256:" + c * 64  # noqa: E731
SEED = {"sha": "a" * 40, "web_image_digest": D("1"), "api_image_digest": D("2"), "compose_bytes_sha256": D("3"),
        "identity_digest": D("4"), "silo_image_digest": D("5")}
POLICY = {"seed": {"installed": dict(SEED), "sequence": 9}, "first_sequence": 10, "last_sequence": 12,
          "max_releases": 3}
P = "f" * 64


def rel(seq, installed, cand_sha, cand_web, policy=P):
    return {"policy_sha256": policy, "envelope": {"sequence": seq, "installed": dict(installed),
                                                  "candidate": {"sha": cand_sha, "web_image_digest": cand_web}}}


class Chain(unittest.TestCase):
    def test_first_release_starts_at_the_seed(self):
        self.assertEqual(CH.resolve(POLICY, [], P), {"installed": SEED, "sequence": 10})

    def test_chain_carries_api_compose_identity_silo_and_advances_web(self):
        r1 = rel(10, SEED, "b" * 40, D("6"))
        out = CH.resolve(POLICY, [r1, rel(5, SEED, "c" * 40, D("7"), policy="e" * 64)], P)  # other policy ignored
        self.assertEqual(out, {"installed": dict(SEED, sha="b" * 40, web_image_digest=D("6")), "sequence": 11})

    def test_broken_chain_or_exhausted_policy_publishes_nothing(self):
        with self.assertRaises(CH.Fail):
            CH.resolve(POLICY, [rel(11, SEED, "b" * 40, D("6"))], P)  # gap
        with self.assertRaises(CH.Fail):
            CH.resolve(POLICY, [rel(10, dict(SEED, sha="c" * 40), "b" * 40, D("6"))], P)  # wrong base
        i1 = dict(SEED, sha="b" * 40, web_image_digest=D("6"))
        i2 = dict(SEED, sha="c" * 40, web_image_digest=D("7"))
        full = [rel(10, SEED, "b" * 40, D("6")), rel(11, i1, "c" * 40, D("7")), rel(12, i2, "d" * 40, D("8"))]
        with self.assertRaises(CH.Fail) as c:
            CH.resolve(POLICY, full, P)
        self.assertEqual(str(c.exception), "CHAIN_POLICY_EXHAUSTED")

    def test_invalid_seed_refused(self):
        for bad in ({"installed": dict(SEED, sha="x"), "sequence": 9}, {"installed": SEED, "sequence": 12},
                    {"installed": SEED}):
            with self.assertRaises(CH.Fail):
                CH.resolve(dict(POLICY, seed=bad), [], P)


if __name__ == "__main__":
    unittest.main()
