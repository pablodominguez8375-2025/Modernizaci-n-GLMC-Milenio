#!/usr/bin/env python3
"""QA525 auto-web PRODUCER GATE (runs in GitHub Actions, unprivileged job: contents:read, no id-token).

Decides, BEFORE anything is built, signed or published, whether the dev push is an auto-web release:
  1. the Sponsor policy published in the repo (`ops/qa525/autoweb/policy.json` + `.sig`) verifies with #1103's verifier
     against the Sponsor's public key taken from OUTSIDE the evaluated tree: the repository variable
     `QA525_AUTOWEB_SIGNER_PUBKEY` (settable only by a repo admin).  A push can replace policy and signature but never
     the trust anchor; any `allowed_signers` file in the checkout is ignored (#1105 review 7438710838).
     The host additionally verifies the policy against its own root-installed signer: the producer is never the
     only anchor;
  2. `installed`/`sequence` come from the last anchor (policy seed or a newer manual update) and the releases of this
     policy (qa525-autoweb-chain, contract v1.4: cumulative releases);
  3. the web tree (frontend/) changed since the newest release under that anchor (else NO_WEB_CHANGE: pushes that
     only touch docs/tests/scripts do not burn release numbers);
  4. the reviewed classifier on anchor..HEAD says `auto-web`.
Output (stdout, one JSON line) is consumed by the workflow:
  {"publish": false, "reason": "<CODE>"}                                      -> nothing else runs
  {"publish": true, "installed": {...}, "sequence": N, "policy_sha256": "<hex>"} -> unprivileged build continues
No policy in the repo yet (the normal state until the Sponsor signs one) is `publish:false POLICY_ABSENT`.
"""
import datetime as dt
import hashlib
import importlib.util
import json
import os
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
SIGNER = "sponsor@pmgm-qa525-autoweb"


def _load(name):
    spec = importlib.util.spec_from_file_location("awg_" + name.replace("-", "_"), HERE / (name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def _web_tree(repo, sha):
    import subprocess
    out = subprocess.run(["git", "-C", str(repo), "rev-parse", "--verify", "--quiet", sha + ":frontend"],
                         stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, check=False, timeout=60)
    if out.returncode != 0:
        raise ValueError("no tree")
    return out.stdout.strip()


def decide(repo, candidate_sha, previous, *, now, signer_pubkey, workdir, verify=None, lineage=None, classify=None,
           rebases=(), web_tree=None):
    pdir = Path(repo) / "ops" / "qa525" / "autoweb"
    paths = [pdir / "policy.json", pdir / "policy.json.sig"]
    if not all(p.is_file() for p in paths):
        return {"publish": False, "reason": "POLICY_ABSENT"}
    key = (signer_pubkey or "").strip()
    if not re.fullmatch(r"ssh-ed25519 [A-Za-z0-9+/]{68}(?: [!-~]{0,64})?", key):
        return {"publish": False, "reason": "POLICY_SIGNER_UNSET"}
    anchor = Path(workdir) / "allowed_signers"  # outside the checkout; built from the repo variable only
    anchor.write_text('%s namespaces="qa525-autoweb-policy-v1@pmgm" %s\n' % (SIGNER, " ".join(key.split()[:2])))
    raw, sig = paths[0].read_bytes(), paths[1].read_bytes()
    pv = _load("qa525-vnext-autoweb-policy-verify")
    try:
        policy = (verify or pv.verify)(raw, sig, allowed_signers=str(anchor), signer=SIGNER, now=now,
                                       previous_generation=0)
    except Exception as exc:  # noqa: BLE001 - closed code only
        return {"publish": False, "reason": str(exc) if isinstance(exc, pv.Stop) else "POLICY_INVALID"}
    psha = hashlib.sha256(raw).hexdigest()
    chain = _load("qa525-autoweb-chain")
    try:
        nxt = chain.resolve(policy, previous, psha, rebases)
    except chain.Fail as exc:
        return {"publish": False, "reason": str(exc)}
    if nxt["installed"]["sha"] == candidate_sha:
        return {"publish": False, "reason": "CANDIDATE_IS_INSTALLED"}
    try:
        tree = web_tree or _web_tree
        unchanged = tree(repo, nxt["since"]) == tree(repo, candidate_sha)
    except Exception:  # noqa: BLE001 - never publish on doubt
        return {"publish": False, "reason": "LINEAGE_UNAVAILABLE"}
    if unchanged:
        return {"publish": False, "reason": "NO_WEB_CHANGE"}
    if lineage is None or classify is None:
        ci = _load("qa525-vnext-release-envelope-ci")
        lineage, classify = ci.lineage, ci.CLASSIFIER.classify
    try:
        lin = lineage(repo, nxt["installed"]["sha"], candidate_sha)
    except Exception:  # noqa: BLE001 - installed not an ancestor / not fetched: never publish
        return {"publish": False, "reason": "LINEAGE_UNAVAILABLE"}
    if lin["merge_base"] != nxt["installed"]["sha"] or lin["ahead_by"] < 1:
        return {"publish": False, "reason": "LINEAGE_NOT_FAST_FORWARD"}
    verdict = classify(lin["changed_files"], complete=lin["changed_files_complete"],
                       total=lin["total_changed_files"])
    if verdict["result"] != "auto-web":
        return {"publish": False, "reason": "CLASSIFIER_MANUAL"}
    return {"publish": True, "installed": nxt["installed"], "sequence": nxt["sequence"], "policy_sha256": psha}


def main(argv):
    """gate.py REPO CANDIDATE_SHA PREVIOUS_JSON WORKDIR [REBASES_JSON]; env QA525_AUTOWEB_SIGNER_PUBKEY = repo var."""
    try:
        repo, cand, prev_path, workdir = argv[:4]
        if len(argv) not in (4, 5):
            raise ValueError("args")
        with open(prev_path, "rb") as fh:
            previous = json.loads(fh.read())
        rebases = []
        if len(argv) == 5:
            with open(argv[4], "rb") as fh:
                rebases = json.loads(fh.read())
        if os.path.realpath(workdir).startswith(os.path.realpath(repo) + os.sep):
            raise ValueError("workdir inside the evaluated tree")
        out = decide(repo, cand, previous, now=dt.datetime.now(dt.timezone.utc),
                     signer_pubkey=os.environ.get("QA525_AUTOWEB_SIGNER_PUBKEY"), workdir=workdir, rebases=rebases)
    except Exception:  # noqa: BLE001
        out = {"publish": False, "reason": "GATE_INPUT_INVALID"}
    sys.stdout.write(json.dumps(out, sort_keys=True, separators=(",", ":")) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
