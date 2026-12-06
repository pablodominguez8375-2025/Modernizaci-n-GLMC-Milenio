#!/usr/bin/env python3
"""Verify an inactive QA525 auto-web Sponsor policy (no host effects)."""
import datetime as dt
import json
import os
import re
import subprocess
import tempfile

NAMESPACE = "qa525-autoweb-policy-v1@pmgm"
FIELDS = frozenset({
    "schema", "policy_id", "policy_generation", "host_id", "environment",
    "allowed_mode", "classifier_sha256", "allowed_workflow_ref",
    "allowed_base_image_digests", "build_args_sha256", "oci_shape_sha256",
    "base_diff_ids_sha256", "content_layer_count", "valid_from", "expires_at",
    "max_releases", "first_sequence", "last_sequence", "nonce", "seed",
})
DIGEST = re.compile(r"sha256:[0-9a-f]{64}\Z")
NONCE = re.compile(r"[A-Za-z0-9_-]{24,96}\Z")
WORKFLOW = re.compile(r"\.github/workflows/qa-release-envelope\.yml@refs/heads/dev\Z")


class Stop(Exception):
    """Closed public rejection code; never includes host output."""


def _pairs(pairs):
    out = {}
    for k, v in pairs:
        if k in out:
            raise Stop("POLICY_JSON_DUPLICATE_KEY")
        out[k] = v
    return out


def _no_float(_value):
    raise Stop("POLICY_JSON_NUMBER_INVALID")


def _parse_time(value):
    if type(value) is not str:
        raise Stop("POLICY_TIME_INVALID")
    try:
        parsed = dt.datetime.fromisoformat(value.replace("Z", "+00:00"))
    except ValueError:
        raise Stop("POLICY_TIME_INVALID") from None
    if parsed.tzinfo is None or parsed.utcoffset() != dt.timedelta(0):
        raise Stop("POLICY_TIME_INVALID")
    return parsed


def validate_policy(policy, *, now, previous_generation):
    if type(policy) is not dict or set(policy) != FIELDS:
        raise Stop("POLICY_FIELDS_INVALID")
    if (type(policy["schema"]) is not str or policy["schema"] != "pmgm-qa-autoweb-policy-v1"
            or type(policy["policy_id"]) is not str or not policy["policy_id"]
            or type(policy["host_id"]) is not str or not policy["host_id"]
            or policy["environment"] != "qa" or policy["allowed_mode"] != "auto-web"):
        raise Stop("POLICY_BINDING_INVALID")
    integer_fields = ("policy_generation", "content_layer_count", "max_releases", "first_sequence", "last_sequence")
    if any(type(policy[k]) is not int for k in integer_fields):
        raise Stop("POLICY_INTEGER_INVALID")
    if policy["policy_generation"] <= previous_generation or policy["policy_generation"] < 1:
        raise Stop("POLICY_GENERATION_NOT_MONOTONIC")
    if not 1 <= policy["max_releases"] <= 50:  # v1.4: cumulative releases, one per web-changing dev push
        raise Stop("POLICY_RELEASE_LIMIT_INVALID")
    if (policy["first_sequence"] < 1 or policy["last_sequence"] < policy["first_sequence"]
            or policy["last_sequence"] - policy["first_sequence"] + 1 > policy["max_releases"]):
        raise Stop("POLICY_SEQUENCE_RANGE_INVALID")
    if policy["content_layer_count"] != 2:
        raise Stop("POLICY_CONTENT_LAYERS_INVALID")
    seed = policy["seed"]
    seed_fields = {"installed", "sequence"}
    installed_fields = {"sha", "web_image_digest", "api_image_digest", "compose_bytes_sha256",
                        "identity_digest", "silo_image_digest"}
    if type(seed) is not dict or set(seed) != seed_fields or type(seed.get("sequence")) is not int:
        raise Stop("POLICY_SEED_INVALID")
    installed = seed["installed"]
    if type(installed) is not dict or set(installed) != installed_fields:
        raise Stop("POLICY_SEED_INVALID")
    sha = installed["sha"]
    if (type(sha) is not str or len(sha) != 40 or any(c not in "0123456789abcdef" for c in sha)
            or any(type(installed[k]) is not str or DIGEST.fullmatch(installed[k]) is None
                   for k in installed_fields - {"sha"})):
        raise Stop("POLICY_SEED_INVALID")
    if not policy["first_sequence"] - 1 <= seed["sequence"] < policy["last_sequence"]:
        raise Stop("POLICY_SEED_SEQUENCE_INVALID")
    for k in ("classifier_sha256", "build_args_sha256", "oci_shape_sha256", "base_diff_ids_sha256"):
        if type(policy[k]) is not str or DIGEST.fullmatch(policy[k]) is None:
            raise Stop("POLICY_DIGEST_INVALID")
    bases = policy["allowed_base_image_digests"]
    if type(bases) is not dict or set(bases) != {"build", "final"} or any(
            type(v) is not str or DIGEST.fullmatch(v) is None for v in bases.values()):
        raise Stop("POLICY_BASE_DIGESTS_INVALID")
    workflow = policy["allowed_workflow_ref"]
    if type(workflow) is not dict or set(workflow) != {"workflow", "source_repository_id"}:
        raise Stop("POLICY_WORKFLOW_INVALID")
    if (workflow["workflow"] != ".github/workflows/qa-release-envelope.yml@refs/heads/dev"
            or type(workflow["source_repository_id"]) is not int or workflow["source_repository_id"] < 1):
        raise Stop("POLICY_WORKFLOW_INVALID")
    if type(policy["nonce"]) is not str or NONCE.fullmatch(policy["nonce"]) is None:
        raise Stop("POLICY_NONCE_INVALID")
    start, end = _parse_time(policy["valid_from"]), _parse_time(policy["expires_at"])
    if end <= start or end - start > dt.timedelta(days=7):
        raise Stop("POLICY_LIFETIME_INVALID")
    if not start <= now < end:
        raise Stop("POLICY_NOT_CURRENT")
    return policy


def verify(policy_raw, signature, *, allowed_signers, signer, now, previous_generation,
           run=subprocess.run):
    """Verify SSHSIG bytes and validate them against trusted local pins.

    `allowed_signers` and `signer` are deployment pins, never fields from policy.
    The verifier is injectable for hermetic tests. This function does not persist
    policy_generation; its caller must compare and persist it under the root lock.
    For repeated ticks, the caller may reverify the identical policy digest by
    passing generation-1 as previous_generation. Any different/new policy must
    exceed the persisted generation; equal-generation changed bytes are invalid.
    """
    if type(policy_raw) is not bytes or type(signature) is not bytes:
        raise Stop("POLICY_INPUT_INVALID")
    try:
        policy = json.loads(policy_raw.decode("utf-8"), object_pairs_hook=_pairs,
                            parse_float=_no_float, parse_constant=_no_float)
    except Stop:
        raise
    except (UnicodeDecodeError, json.JSONDecodeError):
        raise Stop("POLICY_JSON_INVALID") from None
    # Require canonical bytes to prevent alternate signed representations.
    canonical = (json.dumps(policy, sort_keys=True, separators=(",", ":"),
                            ensure_ascii=True, allow_nan=False) + "\n").encode("ascii")
    if canonical != policy_raw:
        raise Stop("POLICY_CANONICAL_INVALID")
    try:
        with tempfile.TemporaryDirectory(prefix="qa525-policy-") as td:
            payload = os.path.join(td, "policy")
            sig = os.path.join(td, "signature")
            with open(payload, "xb") as f:
                f.write(policy_raw)
            with open(sig, "xb") as f:
                f.write(signature)
            result = run(["/usr/bin/ssh-keygen", "-Y", "verify", "-f", allowed_signers,
                          "-I", signer, "-n", NAMESPACE, "-s", sig],
                         input=policy_raw, stdout=subprocess.DEVNULL,
                         stderr=subprocess.DEVNULL, check=False, timeout=10)
    except Exception:
        raise Stop("POLICY_SIGNATURE_TOOL_FAILED") from None
    if getattr(result, "returncode", 1) != 0:
        raise Stop("POLICY_SIGNATURE_INVALID")
    return validate_policy(policy, now=now, previous_generation=previous_generation)


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_POLICY_LIBRARY_ONLY_NO_EXECUTION")
