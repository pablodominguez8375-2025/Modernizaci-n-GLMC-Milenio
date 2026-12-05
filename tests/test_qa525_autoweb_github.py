"""GitHub port: allow-listed HTTPS only, no redirects followed; Sigstore offline verify only with the pinned gh +
trusted root, no network/token, and only if the JSON result certifies digest, dev ref and repository id."""
import hashlib
import importlib.util
import json
import os
import tempfile
import types
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("awgh", ROOT / "scripts/qa/qa525-autoweb-github.py")
G = importlib.util.module_from_spec(spec)
spec.loader.exec_module(G)
WF = ".github/workflows/qa-release-envelope.yml@refs/heads/dev"


class Port(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.d = Path(t.name)
        for n, b in (("gh", b"GH"), ("root.jsonl", b"ROOT"), ("subject.tar", b"TAR")):
            (self.d / n).write_bytes(b)
        self.sha = lambda b: hashlib.sha256(b).hexdigest()
        self.seen = {}

    def port(self, result, rc=0):
        def run(argv, **kw):
            self.seen.update(argv=argv, env=kw["env"])
            return types.SimpleNamespace(returncode=rc, stdout=json.dumps(result).encode())
        return G.GitHubPort(gh_path=str(self.d / "gh"), gh_sha256=self.sha(b"GH"),
                            trusted_root=str(self.d / "root.jsonl"), trusted_root_sha256=self.sha(b"ROOT"), run=run)

    def good(self, repo_id="123", ref="refs/heads/dev", digest=None):
        return [{"verificationResult": {
            "signature": {"certificate": {"sourceRepositoryIdentifier": repo_id, "sourceRepositoryRef": ref}},
            "statement": {"subject": [{"digest": {"sha256": digest or self.sha(b"TAR")}}]}}}]

    def verify(self, port, **kw):
        args = dict(bundle=b"{}", subject_path=str(self.d / "subject.tar"), identity_workflow=WF,
                    source_repository_id=123)
        args.update(kw)
        return port.verify_sigstore_offline(**args)

    def test_verified_only_when_digest_ref_and_repo_id_match(self):
        self.assertTrue(self.verify(self.port(self.good())))
        argv, env = self.seen["argv"], self.seen["env"]
        self.assertIn("--custom-trusted-root", argv)
        self.assertIn("--source-ref", argv)
        self.assertNotIn("GH_TOKEN", env)
        self.assertNotIn("GITHUB_TOKEN", env)
        for bad in (self.good(repo_id="999"), self.good(ref="refs/heads/main"), self.good(digest="0" * 64), []):
            self.assertFalse(self.verify(self.port(bad)))
        self.assertFalse(self.verify(self.port(self.good(), rc=1)))
        self.assertFalse(self.verify(self.port(self.good()), identity_workflow=WF.replace("dev", "main")))

    def test_replaced_gh_or_trust_root_is_refused(self):
        port = self.port(self.good())
        (self.d / "gh").write_bytes(b"EVIL")
        self.assertFalse(self.verify(port))

    def test_http_allow_list(self):
        port = self.port([])
        for url in ("http://api.github.com/x", "https://evil.example/x", "https://api.github.com:8443/x",
                    "https://u@api.github.com/x"):
            with self.assertRaises(ValueError):
                port(url, {})


if __name__ == "__main__":
    unittest.main()
