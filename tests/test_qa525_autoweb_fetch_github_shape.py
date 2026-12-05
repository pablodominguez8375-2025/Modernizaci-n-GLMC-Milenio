"""fetch() end to end against a fake GitHub with the REAL response shapes (commits/dev, releases/tags, asset
download via redirect, attestations list whose `bundle` is a JSON OBJECT).  Found by Claude on 2026-12-05: the first
version expected a base64 `bundle` at the top level and could never verify a real attestation."""
import datetime as dt
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import tarfile
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("awfetch_shape", ROOT / "scripts/qa/qa525-autoweb-fetch.py")
F = importlib.util.module_from_spec(spec)
spec.loader.exec_module(F)
SHA = "b" * 40
NOW = dt.datetime(2026, 12, 5, 12, tzinfo=dt.timezone.utc)
POLICY = {"allowed_workflow_ref": {"workflow": F.WORKFLOW, "source_repository_id": 123},
          "valid_from": "2026-12-05T00:00:00Z", "expires_at": "2026-12-08T00:00:00Z"}


def asset_bytes():
    buf = io.BytesIO()
    with tarfile.open(fileobj=buf, mode="w:") as tar:
        for name in sorted(F.EXPECTED):
            data = b'{"x":1}' if name.endswith(".json") else b"IMAGE"
            info = tarfile.TarInfo(name)
            info.size, info.mode = len(data), 0o600
            tar.addfile(info, io.BytesIO(data))
    return buf.getvalue()


class FakeGitHub:
    def __init__(self, verify_ok=True, attestations=None):
        self.asset = asset_bytes()
        self.digest = hashlib.sha256(self.asset).hexdigest()
        self.verify_ok, self.calls = verify_ok, []
        self.attestations = attestations if attestations is not None else [
            {"bundle": {"mediaType": "application/vnd.dev.sigstore.bundle.v0.3+json", "dsseEnvelope": {}},
             "repository_id": 123}]

    def __call__(self, url, headers):
        self.calls.append(url)
        api = "https://api.github.com/repos/" + F.REPO
        if url == api + "/commits/dev":
            return self.ok({"sha": SHA})
        if url == api + "/releases/tags/qa-autoweb-" + SHA:
            return self.ok({"assets": [{"name": "qa-autoweb-%s.tar" % SHA, "digest": "sha256:" + self.digest,
                                        "size": len(self.asset),
                                        "browser_download_url": "https://github.com/%s/releases/download/x.tar"
                                                                % F.REPO}]})
        if url.startswith("https://github.com/"):
            return {"status": 302, "headers": {"Location": "https://objects.githubusercontent.com/blob"},
                    "stream": io.BytesIO(b"")}
        if url == "https://objects.githubusercontent.com/blob":
            return {"status": 200, "headers": {}, "stream": io.BytesIO(self.asset)}
        if url == api + "/attestations/sha256:" + self.digest:
            return self.ok({"attestations": self.attestations})
        return {"status": 404, "headers": {}, "stream": io.BytesIO(b"{}")}

    @staticmethod
    def ok(doc):
        return {"status": 200, "headers": {}, "stream": io.BytesIO(json.dumps(doc).encode())}

    def verify_sigstore_offline(self, *, bundle, subject_path, identity_workflow, source_repository_id):
        doc = json.loads(bundle)
        assert doc["mediaType"].startswith("application/vnd.dev.sigstore.bundle")
        assert (identity_workflow, source_repository_id) == (F.WORKFLOW, 123)
        assert hashlib.sha256(pathlib.Path(subject_path).read_bytes()).hexdigest() == self.digest
        return self.verify_ok


class GitHubShape(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.cache = os.path.join(t.name, "c")
        os.mkdir(self.cache, 0o700)

    def test_real_shapes_end_to_end(self):
        gh = FakeGitHub()
        out = F.fetch(POLICY, self.cache, http=gh, now=NOW)
        self.assertEqual((out["attestation_ok"], out["candidate_sha"]), (True, SHA))
        self.assertEqual(out["envelope_raw"], b'{"x":1}')
        self.assertEqual(pathlib.Path(out["image_tar"]).read_bytes(), b"IMAGE")

    def test_unverified_or_malformed_attestations_reject(self):
        for gh in (FakeGitHub(verify_ok=False), FakeGitHub(attestations=[]),
                   FakeGitHub(attestations=[{"bundle": "QUJD"}])):
            with self.assertRaises(F.Stop) as c:
                F.fetch(POLICY, self.cache, http=gh, now=NOW)
            self.assertEqual(str(c.exception), "FETCH_ATTESTATION_INVALID")


if __name__ == "__main__":
    unittest.main()
