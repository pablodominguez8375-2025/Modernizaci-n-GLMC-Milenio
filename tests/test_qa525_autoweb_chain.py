"""Producer chain resolver, contract v1.4: cumulative releases from the last anchor (signed seed or manual update)."""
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
          "max_releases": 3, "valid_from": "2026-12-06T16:00:00Z"}
P = "f" * 64


def rel(seq, installed, cand_sha, cand_web, policy=P):
    return {"policy_sha256": policy, "envelope": {"sequence": seq, "installed": dict(installed),
                                                  "candidate": {"sha": cand_sha, "web_image_digest": cand_web}}}


def rebase(at, sha, api, web):
    return {"at": at, "rebase": {"sha": sha, "api_image_digest": api, "web_image_digest": web}}


class Chain(unittest.TestCase):
    def test_first_release_starts_at_the_seed(self):
        self.assertEqual(CH.resolve(POLICY, [], P), {"installed": SEED, "sequence": 10, "since": "a" * 40})

    def test_releases_are_cumulative_from_the_anchor(self):
        r1 = rel(10, SEED, "b" * 40, D("6"))
        out = CH.resolve(POLICY, [r1, rel(5, SEED, "c" * 40, D("7"), policy="e" * 64)], P)  # other policy ignored
        self.assertEqual(out, {"installed": SEED, "sequence": 11, "since": "b" * 40})

    def test_never_relayed_release_leaves_a_gap(self):
        self.assertEqual(CH.resolve(POLICY, [rel(11, SEED, "b" * 40, D("6"))], P)["sequence"], 12)

    def test_manual_update_after_valid_from_moves_the_anchor_without_a_new_signature(self):
        r1 = rel(10, SEED, "b" * 40, D("6"))
        rb = rebase("2026-12-06T18:00:00Z", "c" * 40, D("8"), D("9"))
        out = CH.resolve(POLICY, [r1], P, [rb, rebase("2026-12-05T23:00:00Z", "9" * 40, D("a"), D("b"))])
        self.assertEqual(out["installed"], dict(SEED, sha="c" * 40, api_image_digest=D("8"), web_image_digest=D("9")))
        self.assertEqual((out["sequence"], out["since"]), (11, "c" * 40))  # r1 was under the old anchor
        with self.assertRaises(CH.Fail):
            CH.resolve(POLICY, [], P, [{"at": "2026-12-06T18:00:00Z", "rebase": {"sha": "c" * 40}}])

    def test_exhausted_policy_or_bad_release_publishes_nothing(self):
        full = [rel(10, SEED, "b" * 40, D("6")), rel(11, SEED, "c" * 40, D("7")), rel(12, SEED, "d" * 40, D("8"))]
        with self.assertRaises(CH.Fail) as c:
            CH.resolve(POLICY, full, P)
        self.assertEqual(str(c.exception), "CHAIN_POLICY_EXHAUSTED")
        with self.assertRaises(CH.Fail):
            CH.resolve(POLICY, [rel(9, SEED, "b" * 40, D("6"))], P)  # not above the seed sequence
        with self.assertRaises(CH.Fail):
            CH.resolve(POLICY, [rel(10, dict(SEED, sha="x"), "b" * 40, D("6"))], P)

    def test_invalid_seed_refused(self):
        for bad in ({"installed": dict(SEED, sha="x"), "sequence": 9}, {"installed": SEED, "sequence": 12},
                    {"installed": SEED}):
            with self.assertRaises(CH.Fail):
                CH.resolve(dict(POLICY, seed=bad), [], P)


if __name__ == "__main__":
    unittest.main()
