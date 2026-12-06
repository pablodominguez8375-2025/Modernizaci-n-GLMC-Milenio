#!/usr/bin/env python3
"""QA525 auto-web producer chain resolver (#1010).  PURE: no network, no git, no signing.

Contract v1.4 (Sponsor 2026-12-06, "re-semilla automática"): releases are CUMULATIVE from the last ANCHOR.
  * anchor = the Sponsor-signed policy `seed` (measured read-only on the host before signing), or a newer manual
    update: a `qa-manual-<sha>` release published after the policy's `valid_from` whose body carries
    `qa525_rebase={"sha","api_image_digest","web_image_digest"}` (host-form image ids).  A manual update never changes
    compose, identity or silo, so those are carried from the seed.  The Sponsor's "Autorizo" of each manual update is
    what moves the anchor: no new signature is needed.
  * installed (in the envelope) = the anchor; the classifier judges anchor..candidate.  The host accepts it when it is
    on the anchor or on a release it applied under that anchor (subset argument: anchor..X web-only and
    anchor..candidate web-only imply X..candidate web-only).
  * sequence = 1 + the highest sequence published under THIS policy (or the seed's), within [first, last] and
    max_releases; releases never relayed leave gaps (the host only rejects replays).
Anything inconsistent => Fail (the workflow then publishes nothing).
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


def _when(text):
    if type(text) is not str or not re.fullmatch(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z", text):
        raise Fail("CHAIN_TIME_INVALID")
    return text  # fixed-width UTC Z strings order lexicographically


def resolve(policy, previous, policy_sha256, rebases=()):
    """policy: verified policy dict with `seed`; previous: [{"policy_sha256", "envelope", ["at"]}] for the published
    `qa-autoweb-*` releases; rebases: [{"at": <UTC Z>, "rebase": {"sha","api_image_digest","web_image_digest"}}] from
    the `qa-manual-*` release bodies.  Returns {"installed", "sequence", "since"} where `since` is the sha whose web
    tree the candidate must differ from (newest release candidate under the anchor, else the anchor)."""
    seed = policy.get("seed") if type(policy) is dict else None
    if type(seed) is not dict or set(seed) != {"installed", "sequence"} or type(seed["sequence"]) is not int:
        raise Fail("CHAIN_SEED_INVALID")
    anchor = _installed(seed["installed"])
    first, last, cap = policy["first_sequence"], policy["last_sequence"], policy["max_releases"]
    if not first - 1 <= seed["sequence"] < last:
        raise Fail("CHAIN_SEED_SEQUENCE_OUTSIDE_POLICY")
    anchor_at = _when(policy.get("valid_from"))
    for item in sorted(rebases, key=lambda r: _when(r.get("at") if type(r) is dict else None)):
        reb = item.get("rebase")
        if type(reb) is not dict or set(reb) != {"sha", "api_image_digest", "web_image_digest"}:
            raise Fail("CHAIN_REBASE_INVALID")
        if item["at"] <= anchor_at:
            continue  # manual updates older than the policy are already inside its signed seed
        anchor, anchor_at = _installed(dict(anchor, **reb)), item["at"]
    mine = []
    for item in previous:
        if type(item) is not dict or type(item.get("envelope")) is not dict:
            raise Fail("CHAIN_PREVIOUS_INVALID")
        if item.get("policy_sha256") == policy_sha256:
            mine.append(item)
    top, since = seed["sequence"], anchor["sha"]
    for item in sorted(mine, key=lambda i: i["envelope"].get("sequence") if type(i["envelope"].get("sequence")) is
                       int else -1):
        env = item["envelope"]
        if type(env.get("sequence")) is not int or env["sequence"] <= top:
            raise Fail("CHAIN_BROKEN")
        cand = env.get("candidate") or {}
        if not SHA40.fullmatch(cand.get("sha", "") if type(cand.get("sha")) is str else ""):
            raise Fail("CHAIN_PREVIOUS_INVALID")
        top = env["sequence"]
        if _installed(env.get("installed")) == anchor:
            since = cand["sha"]
    nxt = top + 1
    if not first <= nxt <= last or len(mine) + 1 > cap:
        raise Fail("CHAIN_POLICY_EXHAUSTED")  # the Sponsor renews the policy; nothing is published
    return {"installed": anchor, "sequence": nxt, "since": since}


def main(argv):
    """`chain.py POLICY_JSON POLICY_SHA256 [PREVIOUS_JSON]` -> prints {"installed":...,"sequence":N,"since":sha}."""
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
