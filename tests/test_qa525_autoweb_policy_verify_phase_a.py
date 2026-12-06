import datetime as dt
import importlib.util
import json
import pathlib
import subprocess
import unittest

PATH = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa/qa525-vnext-autoweb-policy-verify.py"
SPEC = importlib.util.spec_from_file_location("qa525_autoweb_policy_verify_phase_a", PATH)
policy = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(policy)


def fixture():
    return {
        "schema": "pmgm-qa-autoweb-policy-v1", "policy_id": "phase-a-test",
        "policy_generation": 2, "host_id": "glmdch", "environment": "qa",
        "allowed_mode": "auto-web", "classifier_sha256": "sha256:" + "a" * 64,
        "allowed_workflow_ref": {"workflow": ".github/workflows/qa-release-envelope.yml@refs/heads/dev",
                                  "source_repository_id": 123456},
        "allowed_base_image_digests": {"build": "sha256:" + "b" * 64,
                                        "final": "sha256:" + "c" * 64},
        "build_args_sha256": "sha256:" + "d" * 64,
        "oci_shape_sha256": "sha256:" + "e" * 64,
        "base_diff_ids_sha256": "sha256:" + "f" * 64, "content_layer_count": 2,
        "valid_from": "2026-12-01T00:00:00Z", "expires_at": "2026-12-07T00:00:00Z",
        "max_releases": 5, "first_sequence": 1, "last_sequence": 5,
        "nonce": "A" * 24,
        "seed": {"installed": {"sha": "0" * 40, "web_image_digest": "sha256:" + "1" * 64,
                              "api_image_digest": "sha256:" + "2" * 64,
                              "compose_bytes_sha256": "sha256:" + "3" * 64,
                              "identity_digest": "sha256:" + "4" * 64,
                              "silo_image_digest": "sha256:" + "5" * 64}, "sequence": 0},
    }


class Qa525AutowebPolicyVerifyPhaseATests(unittest.TestCase):
    def verify(self, obj, *, previous=1, rc=0):
        raw = (json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=True) + "\n").encode()
        called = []
        def runner(args, **kwargs):
            called.append((args, kwargs))
            return subprocess.CompletedProcess(args, rc)
        result = policy.verify(raw, b"sshsig", allowed_signers="/trusted/allowed_signers",
            signer="sponsor", now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc),
            previous_generation=previous, run=runner)
        self.assertEqual(len(called), 1)
        self.assertIn(policy.NAMESPACE, called[0][0])
        return result

    def test_qa525_autoweb_policy_phase_a_accepts_signed_current_generation(self):
        self.assertEqual(self.verify(fixture())["policy_generation"], 2)

    def test_qa525_autoweb_policy_phase_a_rejects_signature_failure(self):
        obj = fixture()
        raw = (json.dumps(obj, sort_keys=True, separators=(",", ":")) + "\n").encode()
        with self.assertRaisesRegex(policy.Stop, "POLICY_SIGNATURE_INVALID"):
            policy.verify(raw, b"bad", allowed_signers="/trusted/allowed_signers", signer="sponsor",
              now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=1,
              run=lambda args, **kwargs: subprocess.CompletedProcess(args, 1))

    def test_qa525_autoweb_policy_phase_a_rejects_generation_replay(self):
        with self.assertRaisesRegex(policy.Stop, "POLICY_GENERATION_NOT_MONOTONIC"):
            self.verify(fixture(), previous=2)

    def test_qa525_autoweb_policy_phase_a_caps_expiry_and_release_count(self):
        bad = fixture(); bad["expires_at"] = "2026-12-10T00:00:00Z"
        with self.assertRaisesRegex(policy.Stop, "POLICY_LIFETIME_INVALID"):
            policy.validate_policy(bad, now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=1)
        bad = fixture(); bad["max_releases"] = 51
        with self.assertRaisesRegex(policy.Stop, "POLICY_RELEASE_LIMIT_INVALID"):
            policy.validate_policy(bad, now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=1)

    def test_qa525_autoweb_policy_phase_a_validates_signed_seed_and_sequence(self):
        obj = fixture()
        self.assertEqual(policy.validate_policy(obj, now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc),
            previous_generation=1)["seed"]["sequence"], 0)
        bad = fixture(); bad["seed"]["installed"]["identity_digest"] = "not-a-digest"
        with self.assertRaisesRegex(policy.Stop, "POLICY_SEED_INVALID"):
            policy.validate_policy(bad, now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=1)
        bad = fixture(); bad["seed"]["sequence"] = True
        with self.assertRaisesRegex(policy.Stop, "POLICY_SEED_INVALID"):
            policy.validate_policy(bad, now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=1)
        bad = fixture(); bad["seed"]["sequence"] = bad["last_sequence"]
        with self.assertRaisesRegex(policy.Stop, "POLICY_SEED_SEQUENCE_INVALID"):
            policy.validate_policy(bad, now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=1)

    def test_qa525_autoweb_policy_phase_a_rejects_duplicate_json_keys(self):
        raw = b'{"schema":"a","schema":"b"}\n'
        with self.assertRaisesRegex(policy.Stop, "POLICY_JSON_DUPLICATE_KEY"):
            policy.verify(raw, b"sig", allowed_signers="/trusted/allowed_signers", signer="sponsor",
              now=dt.datetime(2026, 12, 5, tzinfo=dt.timezone.utc), previous_generation=0,
              run=lambda args, **kwargs: subprocess.CompletedProcess(args, 0))


if __name__ == "__main__":
    unittest.main()
