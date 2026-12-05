"""Inbox transport (glmdch has no egress; the Sponsor's phone relays): the REVIEWED fetch runs unchanged over the
inbox, including resume (Range) and offline attestation; a missing/partial inbox is a no-op; tampering rejects."""
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]


def load(name, rel):
    spec = importlib.util.spec_from_file_location(name, ROOT / rel)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


F = load("awi_fetch", "scripts/qa/qa525-autoweb-fetch.py")
I = load("awi_inbox", "scripts/qa/qa525-autoweb-inbox.py")
S = load("awi_shape", "tests/test_qa525_autoweb_fetch_github_shape.py")
SHA = S.SHA


class Verifier:
    def __init__(self, ok=True):
        self.ok, self.calls = ok, 0

    def verify_sigstore_offline(self, *, bundle, subject_path, identity_workflow, source_repository_id):
        self.calls += 1
        return self.ok


class Inbox(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.cache = os.path.join(t.name, "cache")
        os.mkdir(self.cache, 0o700)
        self.inbox = os.path.join(t.name, "inbox")
        os.mkdir(self.inbox, 0o700)
        self.asset = S.asset_bytes()
        self.digest = hashlib.sha256(self.asset).hexdigest()

    def relay(self, sha=SHA, asset=None, current=True):
        """What qa525-autoweb-relay.sh leaves on the host: raw API bytes + the asset, CURRENT written last."""
        d = os.path.join(self.inbox, sha)
        os.makedirs(d, exist_ok=True)
        url = "https://github.com/%s/releases/download/qa-autoweb-%s/qa-autoweb-%s.tar" % (I.REPO, sha, sha)
        files = {"commits-dev.json": {"sha": sha},
                 "release.json": {"tag_name": "qa-autoweb-" + sha, "assets": [
                     {"name": "qa-autoweb-%s.tar" % sha, "digest": "sha256:" + self.digest, "size": len(self.asset),
                      "browser_download_url": url}]},
                 "attestations.json": {"attestations": [{"bundle": {"mediaType": "x"}, "repository_id": 123}]}}
        for name, doc in files.items():
            pathlib.Path(d, name).write_text(json.dumps(doc))
        pathlib.Path(d, "asset.tar").write_bytes(asset if asset is not None else self.asset)
        if current:
            pathlib.Path(self.inbox, "CURRENT").write_text(sha + "\n")

    def fetch(self, verifier=None):
        port = I.InboxPort(self.inbox, verifier or Verifier())
        return F.fetch(S.POLICY, self.cache, http=port, now=S.NOW)

    def test_reviewed_fetch_runs_unchanged_over_the_inbox(self):
        self.relay()
        v = Verifier()
        out = self.fetch(v)
        self.assertEqual((out["attestation_ok"], out["candidate_sha"], v.calls), (True, SHA, 1))
        self.assertEqual(pathlib.Path(out["image_tar"]).read_bytes(), b"IMAGE")

    def test_empty_or_unfinished_inbox_is_not_yet(self):
        with self.assertRaises(F.Stop) as c:
            self.fetch()
        self.assertEqual(str(c.exception), "FETCH_HEAD_UNAVAILABLE")  # tick maps it to no-op
        self.relay(current=False)
        with self.assertRaises(F.Stop):
            self.fetch()

    def test_tampered_asset_or_attestation_rejects(self):
        self.relay(asset=self.asset[:-1] + b"X")
        with self.assertRaises(F.Stop) as c:
            self.fetch()
        self.assertEqual(str(c.exception), "FETCH_DIGEST_MISMATCH")
        self.relay()
        os.unlink(os.path.join(self.cache, "." + self.digest + ".part")) if os.path.exists(
            os.path.join(self.cache, "." + self.digest + ".part")) else None
        with self.assertRaises(F.Stop) as c:
            self.fetch(Verifier(ok=False))
        self.assertEqual(str(c.exception), "FETCH_ATTESTATION_INVALID")

    def test_resume_uses_range(self):
        self.relay()
        part = os.path.join(self.cache, "." + self.digest + ".part")
        with open(part, "wb") as fh:
            fh.write(self.asset[:100])
        os.chmod(part, 0o600)
        self.assertTrue(self.fetch()["attestation_ok"])

    def test_symlinked_entries_are_ignored(self):
        self.relay()
        os.unlink(os.path.join(self.inbox, "CURRENT"))
        os.symlink(os.path.join(self.inbox, SHA, "commits-dev.json"), os.path.join(self.inbox, "CURRENT"))
        port = I.InboxPort(self.inbox, Verifier())
        self.assertEqual(port(I.API + "/commits/dev", {})["status"], 404)



class RelayScript(unittest.TestCase):
    def test_relay_is_valid_bash_one_ssh_session_no_sudo_no_token(self):
        import subprocess
        path = ROOT / "ops/qa525/autoweb/qa525-autoweb-relay.sh"
        subprocess.run(["bash", "-n", str(path)], check=True)
        text = path.read_text()
        code = "\n".join(l for l in text.splitlines() if not l.lstrip().startswith("#"))
        self.assertEqual(code.count("ssh -p"), 1)
        for word in ("sudo", "GH_TOKEN", "GITHUB_TOKEN", "Authorization", "scp "):
            self.assertNotIn(word, code)
        self.assertIn('[ "$GOT" = "$DIGEST" ]', code)  # digest checked on the phone too (host re-checks)
        self.assertLess(code.index("tar -C $INBOX/.incoming-"), code.rindex("CURRENT.tmp"))  # CURRENT last


if __name__ == "__main__":
    unittest.main()
