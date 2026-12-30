#!/usr/bin/env python3
"""QA525 auto-web GitHub port for `qa525-autoweb-fetch.fetch(http=...)` (#1010 decision B, 7431944593).

  * `__call__(url, headers) -> {"status", "headers", "stream"}`: HTTPS to the allow-listed GitHub hosts only, NO
    redirect following (fetch re-validates each hop), bounded timeouts, no credentials (public repository).
  * `verify_sigstore_offline(bundle, subject_path, identity_workflow, source_repository_id) -> bool`: the PINNED `gh`
    binary (sha256 checked before every use) runs `gh attestation verify` against the bundle and the PINNED Sigstore
    trusted root, with no network, no token and a throw-away HOME; it must certify the subject digest, the signer
    workflow at refs/heads/dev and the source repository id from the Sponsor policy.  Anything else is False.
Inactive library: used only by `qa525-autoweb-tick.py` once installed.
"""
import hashlib
import http.client
import json
import os
import subprocess
import tempfile
import urllib.parse

HOSTS = frozenset({"api.github.com", "github.com", "objects.githubusercontent.com"})
REPO = "pablodominguez8375-2025/Modernizacion-GLMC-Centenario"


def _sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


class GitHubPort:
    def __init__(self, *, gh_path, gh_sha256, trusted_root, trusted_root_sha256, run=subprocess.run,
                 connect=http.client.HTTPSConnection, timeout=30):
        self.gh_path, self.gh_sha256 = gh_path, gh_sha256
        self.root, self.root_sha256 = trusted_root, trusted_root_sha256
        self.run, self.connect, self.timeout = run, connect, timeout

    def __call__(self, url, headers):
        parts = urllib.parse.urlsplit(url)
        if parts.scheme != "https" or parts.hostname not in HOSTS or parts.port not in (None, 443) or parts.username:
            raise ValueError("url not allowed")
        path = parts.path + ("?" + parts.query if parts.query else "")
        hdrs = {"User-Agent": "pmgm-qa525-autoweb", "Accept": "application/vnd.github+json",
                "X-GitHub-Api-Version": "2022-11-28"}
        hdrs.update({k: v for k, v in (headers or {}).items() if k in ("Range", "Accept")})
        conn = self.connect(parts.hostname, 443, timeout=self.timeout)
        conn.request("GET", path, headers=hdrs)
        resp = conn.getresponse()
        return {"status": resp.status, "headers": dict(resp.getheaders()), "stream": resp}

    def verify_sigstore_offline(self, *, bundle, subject_path, identity_workflow, source_repository_id):
        if type(bundle) is not bytes or type(source_repository_id) is not int:
            return False
        if _sha256(self.gh_path) != self.gh_sha256 or _sha256(self.root) != self.root_sha256:
            return False  # tool or trust root replaced since installation
        workflow_path, _, ref = identity_workflow.partition("@")
        if ref != "refs/heads/dev":
            return False
        with tempfile.TemporaryDirectory(prefix="qa525-sigstore-") as td:
            bpath = os.path.join(td, "bundle.json")
            with open(bpath, "xb") as fh:
                fh.write(bundle)
            argv = [self.gh_path, "attestation", "verify", subject_path, "--bundle", bpath, "--repo", REPO,
                    "--signer-workflow", REPO + "/" + workflow_path, "--source-ref", ref,
                    "--custom-trusted-root", self.root, "--format", "json"]
            env = {"HOME": td, "PATH": "/usr/bin:/bin", "GH_NO_UPDATE_NOTIFIER": "1", "GH_PROMPT_DISABLED": "1",
                   "LC_ALL": "C"}
            try:
                res = self.run(argv, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=env, timeout=60,
                               check=False)
            except Exception:  # noqa: BLE001
                return False
        if getattr(res, "returncode", 1) != 0:
            return False
        try:
            results = json.loads(res.stdout.decode("utf-8"))
        except (UnicodeError, ValueError, AttributeError):
            return False
        digest = _sha256(subject_path)
        for r in results if type(results) is list else []:
            try:
                cert = r["verificationResult"]["signature"]["certificate"]
                subjects = r["verificationResult"]["statement"]["subject"]
            except (KeyError, TypeError):
                continue
            if (str(cert.get("sourceRepositoryIdentifier")) == str(source_repository_id)
                    and cert.get("sourceRepositoryRef") == ref
                    and any(type(s) is dict and (s.get("digest") or {}).get("sha256") == digest for s in subjects)):
                return True
        return False


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_GITHUB_LIBRARY_ONLY")
