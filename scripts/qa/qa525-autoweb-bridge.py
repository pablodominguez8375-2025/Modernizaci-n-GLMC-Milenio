#!/usr/bin/env python3
"""QA525 auto-web BRIDGE (#1010): serve the fetch library from a LOCAL inbox when the QA host has no internet.

`glmdch` cannot reach GitHub (Sponsor RO check 2026-12-05).  The Sponsor's phone downloads the four public documents
of the candidate release and uploads ONE tar by SSH; the host ingests it and `qa525-autoweb-fetch.fetch` runs unchanged
against `InboxPort`, which answers the same four GitHub URLs from local files.  The inbox is UNTRUSTED data, exactly
like a network response: `fetch` still checks the asset size and sha256 against the release metadata, verifies the
Sigstore attestation OFFLINE against the pinned identity/trusted root and the Sponsor-signed policy.  Nothing here
decides anything about trust.

  ingest(tar_path, inbox_dir)  structural validation (exactly 4 regular members, name/size limits) then an atomic swap
  InboxPort(inbox_dir, verifier)  `(url, headers) -> {"status", "headers", "stream"}`; `verify_sigstore_offline`
                                   delegates to `verifier` (the pinned-gh port).  No sockets are ever opened.
Inactive library: used only by `qa525-autoweb-tick.py` once installed.
"""
import io
import os
import re
import stat
import tarfile
import urllib.parse

REPO = "pablodominguez8375-2025/Modernizaci-n-GLMC-Milenio"
LIMITS = {"head.json": 1 << 20, "release.json": 2 << 20, "attestations.json": 4 << 20, "asset.tar": 2 << 30}
SHA = re.compile(r"[0-9a-f]{40}\Z")
DIGEST = re.compile(r"[0-9a-f]{64}\Z")


class Stop(Exception):
    """Closed public code; never host text."""


def _safe_dir(path, uid):
    try:
        st = os.lstat(path)
    except OSError:
        raise Stop("BRIDGE_INBOX_UNAVAILABLE") from None
    if not stat.S_ISDIR(st.st_mode) or st.st_uid != uid or stat.S_IMODE(st.st_mode) != 0o700:
        raise Stop("BRIDGE_INBOX_UNSAFE")


def ingest(tar_path, inbox_dir, *, uid=0):
    """Validate the Sponsor upload and install it as the new inbox.  The parent of `inbox_dir` must be root 0700."""
    parent = os.path.dirname(inbox_dir)
    _safe_dir(parent, uid)
    try:
        fd = os.open(tar_path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        raise Stop("BRIDGE_UPLOAD_UNAVAILABLE") from None
    tmp = os.path.join(parent, ".inbox-new")
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_size > sum(LIMITS.values()):
            raise Stop("BRIDGE_UPLOAD_UNSAFE")
        with os.fdopen(fd, "rb", closefd=False) as source, tarfile.open(fileobj=source, mode="r:") as archive:
            members = archive.getmembers()
            if len(members) != len(LIMITS) or {m.name for m in members} != set(LIMITS):
                raise Stop("BRIDGE_UPLOAD_CONTENTS_INVALID")
            if os.path.lexists(tmp):
                raise Stop("BRIDGE_STAGING_PRESENT")
            os.mkdir(tmp, 0o700)
            for m in members:
                if m.issym() or m.islnk() or not m.isfile() or m.size < 0 or m.size > LIMITS[m.name]:
                    raise Stop("BRIDGE_UPLOAD_MEMBER_INVALID")
                src = archive.extractfile(m)
                out = os.open(os.path.join(tmp, m.name), os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, 0o600)
                with os.fdopen(out, "wb") as target:
                    left = m.size
                    while left:
                        chunk = src.read(min(1 << 20, left))
                        if not chunk:
                            raise Stop("BRIDGE_UPLOAD_MEMBER_INVALID")
                        target.write(chunk)
                        left -= len(chunk)
                    target.flush()
                    os.fsync(target.fileno())
        old = inbox_dir + ".old"
        if os.path.lexists(old):
            raise Stop("BRIDGE_STAGING_PRESENT")
        if os.path.lexists(inbox_dir):
            os.rename(inbox_dir, old)
        os.rename(tmp, inbox_dir)
        dfd = os.open(parent, os.O_RDONLY | os.O_DIRECTORY)
        try:
            os.fsync(dfd)
        finally:
            os.close(dfd)
        if os.path.lexists(old):
            for name in os.listdir(old):
                os.unlink(os.path.join(old, name))
            os.rmdir(old)
    except Stop:
        _cleanup(tmp)
        raise
    except (OSError, tarfile.TarError, EOFError):
        _cleanup(tmp)
        raise Stop("BRIDGE_UPLOAD_INVALID") from None
    finally:
        try:
            os.close(fd)
        except OSError:
            pass
    return True


def _cleanup(path):
    try:
        for name in os.listdir(path):
            os.unlink(os.path.join(path, name))
        os.rmdir(path)
    except OSError:
        pass


class InboxPort:
    def __init__(self, inbox_dir, verifier, *, uid=0):
        self.dir, self.verifier, self.uid = inbox_dir, verifier, uid

    def verify_sigstore_offline(self, **kwargs):
        return self.verifier.verify_sigstore_offline(**kwargs)

    def _file(self, name):
        _safe_dir(self.dir, self.uid)
        path = os.path.join(self.dir, name)
        try:
            fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
        except OSError:
            return None
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_uid != self.uid or st.st_mode & 0o077 or st.st_size > LIMITS[name]:
            os.close(fd)
            raise Stop("BRIDGE_INBOX_UNSAFE")
        return os.fdopen(fd, "rb"), st.st_size

    def _route(self, url):
        p = urllib.parse.urlsplit(url)
        if p.scheme != "https" or p.query or p.fragment or p.username or p.port not in (None, 443):
            raise ValueError("url not allowed")
        if p.hostname == "api.github.com":
            base = "/repos/%s/" % REPO
            if p.path == base + "commits/dev":
                return "head.json"
            m = re.fullmatch(re.escape(base) + r"releases/tags/qa-autoweb-([0-9a-f]{40})", p.path)
            if m:
                return "release.json"
            m = re.fullmatch(re.escape(base) + r"attestations/sha256:([0-9a-f]{64})", p.path)
            if m:
                return "attestations.json"
        elif p.hostname == "github.com":
            if re.fullmatch("/%s/releases/download/qa-autoweb-[0-9a-f]{40}/qa-autoweb-[0-9a-f]{40}\\.tar" % re.escape(REPO),
                            p.path):
                return "asset.tar"
        raise ValueError("url not allowed")

    def __call__(self, url, headers):
        name = self._route(url)
        found = self._file(name)
        if found is None:
            return {"status": 404, "headers": {}, "stream": io.BytesIO(b"")}
        stream, size = found
        rng = (headers or {}).get("Range")
        if rng:
            m = re.fullmatch(r"bytes=(\d+)-", rng)
            if not m or int(m.group(1)) >= size:
                stream.close()
                return {"status": 416, "headers": {}, "stream": io.BytesIO(b"")}
            start = int(m.group(1))
            stream.seek(start)
            return {"status": 206, "headers": {"Content-Range": "bytes %d-%d/%d" % (start, size - 1, size)},
                    "stream": stream}
        return {"status": 200, "headers": {"Content-Length": str(size)}, "stream": stream}


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_BRIDGE_LIBRARY_ONLY")
