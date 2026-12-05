"""Bridge: ingest validates the Sponsor upload structurally; InboxPort answers only the four GitHub URLs from local
files (no sockets) and delegates Sigstore verification to the pinned-gh port."""
import importlib.util
import io
import os
import tarfile
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("awbr", ROOT / "scripts/qa/qa525-autoweb-bridge.py")
B = importlib.util.module_from_spec(spec)
spec.loader.exec_module(B)
SHA = "a" * 40
DIG = "b" * 64
R = B.REPO


def make_tar(path, members):
    with tarfile.open(path, "w") as t:
        for name, data in members.items():
            info = tarfile.TarInfo(name)
            info.size = len(data)
            t.addfile(info, io.BytesIO(data))


GOOD = {"head.json": b"H", "release.json": b"R", "attestations.json": b"A", "asset.tar": b"0123456789"}


class Bridge(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.d = Path(t.name)
        self.parent = self.d / "bridge"
        self.parent.mkdir(mode=0o700)
        self.inbox = str(self.parent / "inbox")
        self.uid = os.geteuid()
        self.up = str(self.d / "up.tar")

    def ingest(self, members):
        make_tar(self.up, members)
        return B.ingest(self.up, self.inbox, uid=self.uid)

    def code(self, fn):
        with self.assertRaises(B.Stop) as cm:
            fn()
        return str(cm.exception)

    def test_ingest_ok_and_replace(self):
        self.assertTrue(self.ingest(GOOD))
        self.assertEqual((Path(self.inbox) / "asset.tar").read_bytes(), b"0123456789")
        self.ingest(dict(GOOD, **{"head.json": b"H2"}))
        self.assertEqual((Path(self.inbox) / "head.json").read_bytes(), b"H2")
        self.assertFalse(os.path.exists(self.inbox + ".old"))

    def test_ingest_rejects_extra_missing_or_nonfile(self):
        self.assertEqual(self.code(lambda: self.ingest(dict(GOOD, extra=b"x"))), "BRIDGE_UPLOAD_CONTENTS_INVALID")
        self.assertEqual(self.code(lambda: self.ingest({"head.json": b"H"})), "BRIDGE_UPLOAD_CONTENTS_INVALID")
        self.assertEqual(self.code(lambda: self.ingest(dict(GOOD, **{"head.json": b"x" * ((1 << 20) + 1)}))),
                         "BRIDGE_UPLOAD_MEMBER_INVALID")
        self.assertFalse(os.path.exists(self.inbox))
        self.assertFalse(os.path.exists(str(self.parent / ".inbox-new")))

    def test_ingest_rejects_path_names_and_unsafe_parent(self):
        self.assertEqual(self.code(lambda: self.ingest({"../head.json": b"H", "release.json": b"R",
                         "attestations.json": b"A", "asset.tar": b"x"})), "BRIDGE_UPLOAD_CONTENTS_INVALID")
        self.parent.chmod(0o755)
        self.assertEqual(self.code(lambda: self.ingest(GOOD)), "BRIDGE_INBOX_UNSAFE")

    def test_ingest_rejects_garbage(self):
        Path(self.up).write_bytes(b"not a tar" * 100)
        self.assertEqual(self.code(lambda: B.ingest(self.up, self.inbox, uid=self.uid)), "BRIDGE_UPLOAD_INVALID")

    def port(self):
        self.ingest(GOOD)
        v = type("V", (), {"verify_sigstore_offline": lambda s, **k: k["bundle"] == b"ok"})()
        return B.InboxPort(self.inbox, v, uid=self.uid), v

    def test_routes(self):
        p, _ = self.port()
        for url, body in ((f"https://api.github.com/repos/{R}/commits/dev", b"H"),
                          (f"https://api.github.com/repos/{R}/releases/tags/qa-autoweb-{SHA}", b"R"),
                          (f"https://api.github.com/repos/{R}/attestations/sha256:{DIG}", b"A"),
                          (f"https://github.com/{R}/releases/download/qa-autoweb-{SHA}/qa-autoweb-{SHA}.tar",
                           b"0123456789")):
            r = p(url, {})
            self.assertEqual((r["status"], r["stream"].read()), (200, body))

    def test_foreign_urls_refused(self):
        p, _ = self.port()
        for url in ("http://api.github.com/repos/%s/commits/dev" % R, "https://evil.example/x",
                    f"https://api.github.com/repos/other/repo/commits/dev",
                    f"https://api.github.com/repos/{R}/commits/dev?x=1",
                    f"https://api.github.com/repos/{R}/releases/tags/qa-autoweb-zz"):
            with self.assertRaises(ValueError):
                p(url, {})

    def test_range_resume(self):
        p, _ = self.port()
        url = f"https://github.com/{R}/releases/download/qa-autoweb-{SHA}/qa-autoweb-{SHA}.tar"
        r = p(url, {"Range": "bytes=4-"})
        self.assertEqual((r["status"], r["headers"]["Content-Range"], r["stream"].read()),
                         (206, "bytes 4-9/10", b"456789"))
        self.assertEqual(p(url, {"Range": "bytes=10-"})["status"], 416)

    def test_missing_file_is_404_and_unsafe_inbox_stops(self):
        p, _ = self.port()
        os.unlink(os.path.join(self.inbox, "head.json"))
        self.assertEqual(p(f"https://api.github.com/repos/{R}/commits/dev", {})["status"], 404)
        os.chmod(os.path.join(self.inbox, "release.json"), 0o644)
        with self.assertRaises(B.Stop):
            p(f"https://api.github.com/repos/{R}/releases/tags/qa-autoweb-{SHA}", {})

    def test_verifier_delegated(self):
        p, _ = self.port()
        self.assertTrue(p.verify_sigstore_offline(bundle=b"ok"))
        self.assertFalse(p.verify_sigstore_offline(bundle=b"no"))


if __name__ == "__main__":
    unittest.main()
