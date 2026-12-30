#!/usr/bin/env python3
"""QA525 auto-web INBOX transport (#1010, decision of the Sponsor 2026-12-05: glmdch has NO egress, his phone is the
bridge).  Serves `qa525-autoweb-fetch.fetch(http=...)` from files a relay copied to the host, so the reviewed fetch
logic (asset cardinality/name/digest/size, resumable sealed cache, archive members, attestation) runs UNCHANGED.

Inbox layout (written by the Sponsor's phone with ops/qa525/autoweb/qa525-autoweb-relay.sh as user `soporte`):
    <inbox>/CURRENT                   one line: the 40-hex dev sha the relay saw (replaced atomically last)
    <inbox>/<sha>/commits-dev.json    raw GitHub API responses, byte for byte
    <inbox>/<sha>/release.json
    <inbox>/<sha>/attestations.json
    <inbox>/<sha>/asset.tar           the single release asset
Nothing in the inbox is trusted: the asset must match the release digest, the attestation bundle must verify OFFLINE
with the pinned gh + trusted root against the workflow/repository pinned in the Sponsor policy, and the envelope is
then checked by the engine.  A tampered inbox can only cause a reject or a no-op, never an apply.
"""
import io
import os
import re
import stat
import urllib.parse

REPO = "pablodominguez8375-2025/Modernizacion-GLMC-Centenario"
API = "https://api.github.com/repos/" + REPO
LIMITS = {"commits-dev.json": 2 << 20, "release.json": 2 << 20, "attestations.json": 8 << 20,
          "asset.tar": 2 << 30}


class _Missing(Exception):
    pass


def _open_regular(dirfd, name, limit):
    fd = os.open(name, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=dirfd)
    st = os.fstat(fd)
    if not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_size > limit:
        os.close(fd)
        raise _Missing()
    return fd, st.st_size


class InboxPort:
    def __init__(self, inbox, verifier):
        self.inbox, self.verifier = inbox, verifier

    def verify_sigstore_offline(self, **kw):
        return self.verifier.verify_sigstore_offline(**kw)

    def _current(self):
        dfd = os.open(self.inbox, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC)
        try:
            fd, _ = _open_regular(dfd, "CURRENT", 64)
            try:
                sha = os.read(fd, 64).decode("ascii", "replace").strip()
            finally:
                os.close(fd)
            if not re.fullmatch(r"[0-9a-f]{40}", sha):
                raise _Missing()
            sub = os.open(sha, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=dfd)
        finally:
            os.close(dfd)
        return sha, sub

    def _file(self, name, headers):
        sha, sub = self._current()
        try:
            fd, size = _open_regular(sub, name, LIMITS[name])
        finally:
            os.close(sub)
        stream = os.fdopen(fd, "rb")
        rng = (headers or {}).get("Range")
        if rng:
            m = re.fullmatch(r"bytes=([0-9]{1,12})-", rng)
            start = int(m.group(1)) if m else -1
            if not 0 <= start < size:
                stream.close()
                return {"status": 416, "headers": {}, "stream": io.BytesIO(b"")}
            stream.seek(start)
            return {"status": 206, "headers": {"Content-Range": "bytes %d-%d/%d" % (start, size - 1, size)},
                    "stream": stream}
        return {"status": 200, "headers": {}, "stream": stream}

    def __call__(self, url, headers):
        try:
            sha, sub = self._current()
            os.close(sub)
            if url == API + "/commits/dev":
                return self._file("commits-dev.json", None)
            if url == API + "/releases/tags/qa-autoweb-" + sha:
                return self._file("release.json", None)
            if re.fullmatch(re.escape(API) + r"/attestations/sha256:[0-9a-f]{64}", url):
                return self._file("attestations.json", None)
            parts = urllib.parse.urlsplit(url)
            if (parts.scheme == "https" and parts.hostname == "github.com"
                    and parts.path == "/%s/releases/download/qa-autoweb-%s/qa-autoweb-%s.tar" % (REPO, sha, sha)):
                return self._file("asset.tar", headers)
        except (_Missing, OSError, KeyError):
            pass
        return {"status": 404, "headers": {}, "stream": io.BytesIO(b"{}")}


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_INBOX_LIBRARY_ONLY")
