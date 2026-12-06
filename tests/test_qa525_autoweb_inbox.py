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
        for word in ("sudo", "GH_TOKEN", "GITHUB_TOKEN", "Authorization", "scp ", "rm -rf $INBOX", 'rm -rf "$OUT"'):
            self.assertNotIn(word, code)
        self.assertIn('[ "$GOT" = "$DIGEST" ]', code)  # digest checked on the phone too (host re-checks)
        self.assertIn("StrictHostKeyChecking=yes", code)
        self.assertLess(code.index("mv -T"), code.rindex("/CURRENT\""))  # CURRENT last



class RelayRun(unittest.TestCase):
    """Runs the REAL relay with fake curl/ssh (the ssh fake executes the remote script locally, stdin included)."""

    def setUp(self):
        import shutil
        import subprocess
        self.sp = subprocess
        if shutil.which("bash") is None or shutil.which("sha256sum") is None:
            self.skipTest("bash/sha256sum missing")
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.t = pathlib.Path(t.name)
        self.home, self.bin, self.inbox, self.fx = (self.t / n for n in ("home", "bin", "inbox", "fx"))
        for d in (self.home / ".ssh", self.bin, self.inbox, self.fx, self.home / "storage" / "downloads"):
            d.mkdir(parents=True)
        self.asset = S.asset_bytes()
        self.digest = hashlib.sha256(self.asset).hexdigest()
        url = "https://github.com/%s/releases/download/qa-autoweb-%s/qa-autoweb-%s.tar" % (I.REPO, SHA, SHA)
        (self.fx / "commits").write_text(json.dumps({"sha": SHA}))
        (self.fx / "releases").write_text(json.dumps([{"tag_name": "qa-manual-" + "e" * 40},
                                                      {"tag_name": "qa-autoweb-" + SHA}, {"tag_name": "qa-autoweb-" + "d" * 40}]))
        (self.fx / "release").write_text(json.dumps({"assets": [{"browser_download_url": url,
                                                                  "digest": "sha256:" + self.digest}]}))
        (self.fx / "att").write_text(json.dumps({"attestations": []}))
        (self.fx / "asset").write_bytes(self.asset)
        (self.bin / "curl").write_text("""#!/bin/bash
out=""; url=""
while [ $# -gt 0 ]; do case "$1" in -o) out="$2"; shift 2;; -H|--max-time) shift 2;; -*) shift;; *) url="$1"; shift;; esac; done
case "$url" in
  */commits/*) cp "$FX/commits" "$out";;
  */releases\?per_page=30) cp "$FX/releases" "$out";;
  */releases/tags/*) cp "$FX/release" "$out";;
  */attestations/*) cp "$FX/att" "$out";;
  https://github.com/*) cp "$FX/asset" "$out";;
  *) exit 22;;
esac
""")
        (self.bin / "ssh").write_text('#!/bin/bash\nfor last; do :; done\necho "$@" > "$FX/ssh-args"\nexec bash -c "$last"\n')
        for f in ("curl", "ssh"):
            os.chmod(self.bin / f, 0o755)
        (self.home / ".ssh" / "pmgm-glmdch-known_hosts").write_text("[x]:22107 ssh-ed25519 AAAA\n")

    def relay(self, *args):
        env = {"PATH": "%s:/usr/bin:/bin" % self.bin, "HOME": str(self.home), "FX": str(self.fx),
               "PMGM_RELAY_TEST_INBOX": str(self.inbox)}
        res = self.sp.run(["bash", str(ROOT / "ops/qa525/autoweb/qa525-autoweb-relay.sh")] + list(args),
                          env=env, stdout=self.sp.PIPE, stderr=self.sp.STDOUT, text=True)
        return res.returncode, res.stdout.strip().splitlines()[-1]

    def test_upload_then_idempotent_retry_never_deletes(self):
        rc, out = self.relay("soporte@h", "22107")
        self.assertEqual(rc, 0, out)
        self.assertTrue(out.startswith("QA525_RELAY=UPLOADED"))
        self.assertEqual((self.inbox / "CURRENT").read_text(), SHA + "\n")
        self.assertEqual((self.inbox / SHA / "asset.tar").read_bytes(), self.asset)
        self.assertIn("StrictHostKeyChecking=yes", (self.fx / "ssh-args").read_text())
        ino = os.stat(self.inbox / SHA / "asset.tar").st_ino
        rc, out = self.relay("soporte@h", "22107")  # retry: existing payload kept, not replaced
        self.assertEqual(rc, 0, out)
        self.assertEqual(os.stat(self.inbox / SHA / "asset.tar").st_ino, ino)
        self.assertEqual(sorted(p.name for p in self.inbox.iterdir()), ["CURRENT", SHA])  # no temp leftovers

    def test_existing_tampered_payload_stops_and_keeps_current(self):
        (self.inbox / SHA).mkdir()
        (self.inbox / SHA / "asset.tar").write_bytes(b"tampered")
        (self.inbox / "CURRENT").write_text("a" * 40 + "\n")
        rc, out = self.relay("soporte@h", "22107")
        self.assertEqual((rc, out), (1, "QA525_RELAY=STOP UPLOAD"))
        self.assertEqual((self.inbox / "CURRENT").read_text(), "a" * 40 + "\n")
        self.assertEqual((self.inbox / SHA / "asset.tar").read_bytes(), b"tampered")  # never deleted

    def test_nothing_published_is_nothing(self):
        (self.fx / "releases").write_text(json.dumps([{"tag_name": "qa-manual-" + "e" * 40}]))
        rc, out = self.relay("soporte@h", "22107")
        self.assertEqual(rc, 0)
        self.assertTrue(out.startswith("QA525_RELAY=NOTHING"), out)
        self.assertFalse((self.fx / "ssh-args").exists())

    def test_unpinned_host_key_refuses(self):
        os.unlink(self.home / ".ssh" / "pmgm-glmdch-known_hosts")
        rc, out = self.relay("soporte@h", "22107")
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("QA525_RELAY=STOP HOSTKEY_NOT_PINNED"), out)
        self.assertFalse((self.fx / "ssh-args").exists())

    def test_local_mode_is_no_clobber(self):
        rc, out = self.relay("--local")
        self.assertEqual(rc, 0, out)
        rc, out = self.relay("--local")
        self.assertEqual(rc, 1)
        self.assertTrue(out.startswith("QA525_RELAY=STOP LOCAL_EXISTS"), out)


if __name__ == "__main__":
    unittest.main()
