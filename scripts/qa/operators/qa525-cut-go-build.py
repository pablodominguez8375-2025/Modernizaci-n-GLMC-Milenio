#!/usr/bin/env python3
"""QA525 CUT GO builder (OFF-HOST, Sponsor's Termux).  Holds no key, signs nothing, touches no host, makes no network call.

Produces the exact canonical bytes of ONE signed GO for `--cut`: five fields {command, op_sha256, nonce, expires_at,
driver_sha256}, sorted keys, compact separators, ASCII.  The Sponsor signs THOSE bytes with his OPS key:
  ssh-keygen -Y sign -f <OPS private key> -n qa525-go-cut-v1@pmgm <file>
The driver verifies signature (pinned OPS key), command, operation hash, driver hash and TTL <= 900 s on the host clock.
Usage: qa525-cut-go-build.py --op-sha256 H --driver-sha256 H --host-epoch N [--ttl 600] [--out PATH]
"""
import argparse
import json
import os
import re
import secrets
import shlex
import sys

COMMAND = "cut"
NAMESPACE = "qa525-go-cut-v1@pmgm"
TTL_MAX = 900
HEX64 = re.compile(r"[a-f0-9]{64}\Z")
# EXACTLY 64 hex: the schema-cut journal store/contract only accept 64-hex nonces.  The 2026-12-04 cut GO used the old
# default token_hex(16) (32 hex) and STOPped at RESERVED with SCHEMA_STORE_NONCE_INVALID, masked as JOURNAL_AMBIGUOUS.
NONCE = re.compile(r"[a-f0-9]{64}\Z")


class BuildError(Exception):
    pass


def canonical(go):
    return json.dumps(go, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii")


def build(op_sha256, driver_sha256, now, ttl=600, nonce=None):
    nonce = secrets.token_hex(32) if nonce is None else nonce
    if (HEX64.fullmatch(op_sha256 or "") is None or HEX64.fullmatch(driver_sha256 or "") is None
            or NONCE.fullmatch(nonce) is None or type(ttl) is not int or isinstance(ttl, bool) or not 0 < ttl <= TTL_MAX
            or type(now) is not int or isinstance(now, bool)):
        raise BuildError("GO_BUILD_INVALID")
    return canonical({"command": COMMAND, "op_sha256": op_sha256, "nonce": nonce, "expires_at": now + ttl,
                      "driver_sha256": driver_sha256})


def _os_write(fd, data):  # seam for short / zero-progress write injection
    return os.write(fd, data)


def _os_close(fd):  # seam for close-failure injection
    os.close(fd)


def _os_fsync(fd):  # seam for fsync-failure injection
    os.fsync(fd)


def _os_unlink(path):  # seam for unlink-failure injection
    os.unlink(path)


class GoResidue(OSError):
    """The write failed AND the file this call created could not be proven removed DURABLY: a partial or non-durable GO MAY remain.
    `reason` is "unlink" (removal failed or was interrupted) or "removal-not-durable" (unlinked, but the directory fsync after it failed)."""
    reason = "unlink"


def write_exclusive(path, data):
    """Create `path` O_EXCL (never overwrites a pre-existing file), write ALL bytes (loop; zero progress is an error), fsync the
    file, close it, then fsync the directory.  ANY failure after the creation (write, fsync, close, directory open/fsync) removes the
    file THIS call created and fsyncs the directory again so the removal itself is durable.  If the removal fails or is interrupted
    (any BaseException), or its directory fsync fails, GoResidue is raised (the original error is its __cause__): the final path
    MAY hold a partial or non-durable GO and must be inspected by metadata only and never signed.  Pre-existing files are never touched."""
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, 0o600)
    closed = False
    try:
        view, off = memoryview(data), 0
        while off < len(data):
            n = _os_write(fd, view[off:])
            if type(n) is not int or isinstance(n, bool) or n <= 0 or n > len(data) - off:
                raise OSError("write made no progress")
            off += n
        _os_fsync(fd)
        closed = True  # from here close() is attempted exactly once, even if it fails
        _os_close(fd)
        dfd = os.open(os.path.dirname(os.path.abspath(path)), os.O_RDONLY | os.O_DIRECTORY)
        try:
            _os_fsync(dfd)
        finally:
            os.close(dfd)
    except BaseException as exc:
        if not closed:
            try:
                os.close(fd)
            except OSError:
                pass
        try:
            _os_unlink(path)
        except BaseException as unlink_exc:  # includes an interrupt DURING the cleanup: the path may remain
            raise GoResidue("cleanup failed: %s may remain" % path) from unlink_exc
        try:
            dfd = os.open(os.path.dirname(os.path.abspath(path)), os.O_RDONLY | os.O_DIRECTORY)
            try:
                _os_fsync(dfd)
            finally:
                os.close(dfd)
        except BaseException as sync_exc:
            residue = GoResidue("removal of %s is not proven durable" % path)
            residue.reason = "removal-not-durable"
            raise residue from sync_exc
        raise


def main(argv=None):
    ap = argparse.ArgumentParser(allow_abbrev=False)
    ap.add_argument("--op-sha256", required=True)
    ap.add_argument("--driver-sha256", required=True)
    ap.add_argument("--ttl", type=int, default=600)
    ap.add_argument("--host-epoch", type=int, required=True,
                    help="`date -u +%%s` read ON glmdch just before building; the driver validates the TTL on the host clock")
    ap.add_argument("--out", default=None)
    a = ap.parse_args(argv)
    try:
        data = build(a.op_sha256, a.driver_sha256, a.host_epoch, a.ttl)
    except BuildError as exc:
        sys.stdout.write("QA525_CUT_GO=STOP %s\n" % exc)
        return 1
    go = json.loads(data)
    path = a.out or ("qa525-cut-go-%s.json" % go["nonce"][:8])
    try:
        write_exclusive(path, data)
    except FileExistsError:
        raise
    except GoResidue as exc:
        code = "GO_WRITE_FAILED_REMOVAL_NOT_DURABLE" if exc.reason == "removal-not-durable" else "GO_WRITE_FAILED_RESIDUE_POSSIBLE"
        sys.stdout.write("QA525_CUT_GO=STOP %s path=%s (inspect metadata only; never sign it)\n" % (code, path))
        return 1
    except OSError:
        sys.stdout.write("QA525_CUT_GO=STOP GO_WRITE_FAILED\n")
        return 1
    sys.stdout.write("QA525_CUT_GO_FILE=%s\nQA525_CUT_GO_EXPIRES_AT=%d\nQA525_CUT_GO_SIGN=ssh-keygen -Y sign -f <OPS_KEY> -n %s %s\n"
                     % (path, go["expires_at"], NAMESPACE, shlex.quote(os.path.abspath(path))))
    return 0


if __name__ == "__main__":
    sys.exit(main())
