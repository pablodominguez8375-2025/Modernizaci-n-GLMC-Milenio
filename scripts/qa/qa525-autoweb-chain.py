#!/usr/bin/env python3
"""QA525 auto-web producer chain resolver (#1010 7431944593, decision A).  PURE: no network, no git, no signing.

The CI producer must never guess the host state.  It derives the envelope's `installed` and `sequence` from:
  * the Sponsor-signed policy published in the repo (ops/qa525/autoweb/policy.json; its signature is verified by the
    workflow before calling this), whose `seed` was measured read-only on the host before signing;
  * the auto-web releases ALREADY published under this same policy (tag `qa-autoweb-<sha>`, their envelopes).
Rule: installed = candidate state of the newest release of this policy (web image digest + sha of that candidate,
api/compose/identity/silo carried from the seed: auto-web never changes them), or the seed if none; sequence = its
sequence + 1, inside [first_sequence, last_sequence] and within max_releases.  Anything inconsistent => Fail (the
workflow then publishes nothing).  A manual change on the host makes the host reject the next envelope as
INSTALLED_DRIFT; the remedy is a new policy with a new seed.
"""
import json
import re
import sys

SHA40 = re.compile(r"[0-9a-f]{40}\Z")
DIGEST = re.compile(r"sha256:[0-9a-f]{64}\Z")
INSTALLED = ("sha", "web_image_digest", "api_image_digest", "compose_bytes_sha256", "identity_digest",
             "silo_image_digest")


class Fail(Exception):
    pass


def _installed(value):
    if type(value) is not dict or set(value) != set(INSTALLED):
        raise Fail("CHAIN_INSTALLED_INVALID")
    if not SHA40.fullmatch(value["sha"] if type(value["sha"]) is str else ""):
        raise Fail("CHAIN_INSTALLED_INVALID")
    if any(type(value[k]) is not str or not DIGEST.fullmatch(value[k]) for k in INSTALLED[1:]):
        raise Fail("CHAIN_INSTALLED_INVALID")
    return dict(value)


def resolve(policy, previous, policy_sha256):
    """policy: verified policy dict with `seed`; previous: [{"policy_sha256": <release body stamp>, "envelope": {...}}]
    for the published `qa-autoweb-*` releases (any order).  Only releases stamped with THIS policy form the chain
    (the envelope schema is unchanged; the workflow writes `policy_sha256=<hex>` in the release body)."""
    seed = policy.get("seed") if type(policy) is dict else None
    if type(seed) is not dict or set(seed) != {"installed", "sequence"} or type(seed["sequence"]) is not int:
        raise Fail("CHAIN_SEED_INVALID")
    base = _installed(seed["installed"])
    first, last, cap = policy["first_sequence"], policy["last_sequence"], policy["max_releases"]
    if not first - 1 <= seed["sequence"] < last:
        raise Fail("CHAIN_SEED_SEQUENCE_OUTSIDE_POLICY")
    mine = []
    for item in previous:
        if type(item) is not dict or type(item.get("envelope")) is not dict:
            raise Fail("CHAIN_PREVIOUS_INVALID")
        if item.get("policy_sha256") == policy_sha256:
            mine.append(item["envelope"])
    mine.sort(key=lambda e: e["sequence"])
    installed, sequence = base, seed["sequence"]
    for env in mine:  # must be an unbroken chain starting at the seed
        if env["sequence"] != sequence + 1 or _installed(env["installed"]) != installed:
            raise Fail("CHAIN_BROKEN")
        cand = env["candidate"]
        if not SHA40.fullmatch(cand.get("sha", "")) or not DIGEST.fullmatch(cand.get("web_image_digest", "")):
            raise Fail("CHAIN_PREVIOUS_INVALID")
        installed = dict(installed, sha=cand["sha"], web_image_digest=cand["web_image_digest"])
        sequence = env["sequence"]
    nxt = sequence + 1
    if not first <= nxt <= last or len(mine) + 1 > cap:
        raise Fail("CHAIN_POLICY_EXHAUSTED")  # the Sponsor renews the policy; nothing is published
    return {"installed": installed, "sequence": nxt}


def main(argv):
    """`chain.py POLICY_JSON POLICY_SHA256 [PREVIOUS_JSON]` -> prints {"installed":...,"sequence":N}.
    PREVIOUS_JSON = list of {"policy_sha256", "envelope"} collected by the workflow from the published releases."""
    try:
        if len(argv) < 2 or not re.fullmatch(r"[0-9a-f]{64}", argv[1]):
            raise Fail("CHAIN_ARGS_INVALID")
        with open(argv[0], "rb") as fh:
            policy = json.loads(fh.read())
        if len(argv) > 3:
            raise Fail("CHAIN_ARGS_INVALID")
        envs = []
        if len(argv) == 3:
            with open(argv[2], "rb") as fh:
                envs = json.loads(fh.read())
        out = resolve(policy, envs, argv[1])
    except (Fail, OSError, ValueError, KeyError, TypeError) as exc:
        sys.stderr.write("CHAIN_STOP %s\n" % (exc if isinstance(exc, Fail) else "CHAIN_INPUT_INVALID"))
        return 1
    sys.stdout.write(json.dumps(out, sort_keys=True, separators=(",", ":")) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
