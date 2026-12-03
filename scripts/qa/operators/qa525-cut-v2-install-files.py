#!/usr/bin/env python3
"""QA525 cut v2 - pinned FILE installer (gate P3-d).  DRAFT: NOT AUTHORISED, NOT A GO.

Installs ONLY the fixed set of nine cut data files (plan, pins, extra, grants script, gate SQL, env files, layout, UAT spec)
from a staging dir into their fixed absolute destinations: root, 0600, nlink 1, O_EXCL, never overwrite, never delete.  The UAT credential (/root/.qa525-uat-credential) is deliberately NOT here: it must be minted LAST
(after the Keycloak lifespan raise) by qa525-uat-credential-mint.py, which writes the final path itself.
Everything is verified BEFORE the first write (manifest hash == --manifest-sha256; each source regular, root, 0600, 1 link, no symlink,
size+sha256 == manifest; each destination ABSENT and its parent a root-owned real dir).  A mid-way failure renames the files this run
created to `<dst>.install-failed` (no delete) and stops.  Output: `INSTALL_PASS <n>` or `INSTALL_STOP <CODE>`.  Never opens a socket,
spawns a process, prints file content or touches docker/compose/keycloak/migrations.
"""
import hashlib
import json
import os
import re
import stat
import sys

SCHEMA = "qa525-cut-install-files-v2"
DEST = {
    "plan": "/root/qa525-schema-cut-plan.json",
    "plan.pins": "/root/qa525-schema-cut-plan.json.pins",
    "plan.extra": "/root/qa525-schema-cut-plan.json.extra",
    "grants.sh": "/root/.qa525-cut-grants.sh",
    "postgate.sql": "/root/.qa525-cut-postgate.sql",
    "migrator.env": "/root/.qa525-cut-migrator.env",
    "grants.env": "/root/.qa525-cut-grants.env",
    "layout.json": "/root/qa525-cut-host-layout.json",
    "uat-spec.json": "/root/qa525-cut-uat-spec.json",
}
MAX = 1 << 20
HEX = re.compile(r"[0-9a-f]{64}\Z")
ABS = re.compile(r"/[A-Za-z0-9._/-]{1,200}\Z")
RD = os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC


class Stop(Exception):
    pass


def read_safe(path, uid, code):
    try:
        fd = os.open(path, RD)
    except OSError:
        raise Stop(code) from None
    try:
        st = os.fstat(fd)
        if (not stat.S_ISREG(st.st_mode) or st.st_uid != uid or st.st_mode & 0o7777 != 0o600 or st.st_nlink != 1
                or st.st_size > MAX):
            raise Stop(code)
        data = b""
        while len(data) < st.st_size:
            chunk = os.read(fd, st.st_size - len(data))
            if not chunk:
                break
            data += chunk
        if len(data) != st.st_size or os.read(fd, 1):
            raise Stop(code)
        return data
    except OSError:
        raise Stop(code) from None
    finally:
        os.close(fd)


def load_manifest(stage, want_sha, uid):
    raw = read_safe(os.path.join(stage, "manifest.json"), uid, "INSTALL_MANIFEST_UNSAFE")
    if hashlib.sha256(raw).hexdigest() != want_sha:
        raise Stop("INSTALL_MANIFEST_HASH_MISMATCH")
    try:
        m = json.loads(raw.decode("ascii"))
    except (UnicodeError, ValueError):
        raise Stop("INSTALL_MANIFEST_INVALID") from None
    if type(m) is not dict or set(m) != {"schema", "files"} or m["schema"] != SCHEMA or type(m["files"]) is not list:
        raise Stop("INSTALL_MANIFEST_INVALID")
    seen = set()
    for f in m["files"]:
        if (type(f) is not dict or set(f) != {"name", "sha256", "size"} or f["name"] not in DEST or f["name"] in seen
                or type(f["sha256"]) is not str or not HEX.fullmatch(f["sha256"])
                or type(f["size"]) is not int or isinstance(f["size"], bool) or not 0 < f["size"] <= MAX):
            raise Stop("INSTALL_MANIFEST_INVALID")
        seen.add(f["name"])
    if seen != set(DEST):  # all nine, no more, no fewer: partial installs would hide a missing pin
        raise Stop("INSTALL_MANIFEST_INCOMPLETE")
    return m["files"]


def install(stage, want_sha, uid=0, dest=DEST):
    files = load_manifest(stage, want_sha, uid)
    blobs = []
    for f in files:
        data = read_safe(os.path.join(stage, f["name"]), uid, "INSTALL_SOURCE_UNSAFE")
        if len(data) != f["size"] or hashlib.sha256(data).hexdigest() != f["sha256"]:
            raise Stop("INSTALL_SOURCE_HASH_MISMATCH")
        dst = dest[f["name"]]
        parent = os.path.dirname(dst)
        try:
            pst = os.lstat(parent)
            exists = os.path.lexists(dst)
        except OSError:
            raise Stop("INSTALL_DEST_PARENT_UNSAFE") from None
        if not stat.S_ISDIR(pst.st_mode) or pst.st_uid != uid or pst.st_mode & 0o022:
            raise Stop("INSTALL_DEST_PARENT_UNSAFE")
        if exists:
            raise Stop("INSTALL_DEST_EXISTS")
        blobs.append((dst, data))
    done = []
    try:
        for dst, data in blobs:
            fd = os.open(dst, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
            done.append(dst)
            try:
                if os.write(fd, data) != len(data):
                    raise OSError("short write")
                os.fchmod(fd, 0o600)
                os.fsync(fd)
            finally:
                os.close(fd)
    except OSError:
        for dst in done:  # rename, never delete
            try:
                os.rename(dst, dst + ".install-failed")
            except OSError:
                pass
        raise Stop("INSTALL_WRITE_FAILED") from None
    return len(done)


def main(argv=None, uid=None, dest=DEST):
    a = sys.argv[1:] if argv is None else argv
    try:
        uid = os.geteuid() if uid is None else uid
        if uid != 0 and dest is DEST:
            raise Stop("INSTALL_ROOT_REQUIRED")
        if len(a) != 4 or a[0] != "--stage" or a[2] != "--manifest-sha256" or not ABS.fullmatch(a[1]) \
                or not HEX.fullmatch(a[3]) or ".." in a[1].split("/"):
            raise Stop("INSTALL_ARGS_INVALID")
        n = install(a[1], a[3], uid, dest)
        sys.stdout.write("INSTALL_PASS %d\n" % n)
        return 0
    except Stop as exc:
        sys.stdout.write("INSTALL_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("INSTALL_STOP INSTALL_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
