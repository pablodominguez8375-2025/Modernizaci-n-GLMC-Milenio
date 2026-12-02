#!/usr/bin/env python3
"""G6 A0 params regeneration gate (QA525).  Runs as root on the host, ONE attempt.

Why: after a successful `--g6 review` the pinned driver writes `state-v2/qa525-a0-g6-params-v1.json` exclusively and never
overwrites it.  When a params file from an earlier run still exists the review record is written but the process ends in
`STOP A0_G6_PARAMS_EXISTS`.  After the old params file has been retired (its own gate) this gate produces the params file for
the NEW review WITHOUT repeating the review: it loads the pinned driver and calls ITS OWN `build_a0_g6_params` /
`write_a0_g6_params` with exactly the inputs `main_g6` would have used.

    dry  : sudo python3 -I qa525-g6-params-regen-gate.py --mode dry   COMMON
    write: sudo python3 -I qa525-g6-params-regen-gate.py --mode write COMMON --go GO --go-sig SIG
                                                          --gate-authorization-sha256 H
    COMMON = --driver-sha256 H --operation-sha256 H --authorization-sha256 H --nonce N --archive-name NAME --repo-id H
             --key-epoch H
    --authorization-sha256 is the hash of the Sponsor text that authorised the REVIEW (the record binds to it);
    --gate-authorization-sha256 is the hash of the Sponsor text that authorises THIS gate (its one-shot marker).

Safety properties:
* The driver is read ONCE through a single descriptor (regular file, nlink 1, owner root, not group/world-writable, parent
  directory root-owned and not group/world-writable), hashed, and the SAME bytes are compiled and executed: the path is never
  opened again, so a swap between check and use cannot run unverified bytes (no TOCTOU).
* `dry` reads and prints, writes nothing.  `write` additionally needs a Sponsor-signed GO (same verifier, command `review`,
  same operation hash, fresh) and spends this gate's own authorization marker BEFORE the single exclusive write
  (O_EXCL, 0600, never overwritten, read back).  It never opens key-v2 or any secret and writes nothing but the params file
  (plus the spent-authorization marker of the driver's own journal).
* Closed output (`G6PR_*`); no key, env or free host text is ever echoed.
"""
import hashlib
import os
import re
import stat
import sys
import time
import types

DRIVER = "/opt/centenario/qa525-manual-cut-e5c40d3a/qa525-manual-cut-e5c40d3a.py"
NJ = "qa525-vnext-go-nonce-journal.py"
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
HEX32 = re.compile(r"[0-9a-f]{32}\Z")
NAME = re.compile(r"centenario-qa-g6-v2-CIFRADO-[0-9]{8}T[0-9]{6}Z\.tar\.gz\Z")
PATH = re.compile(r"/[A-Za-z0-9._/-]{1,200}\Z")
MAX_DRIVER = 1 << 20

COMMON = {"--driver-sha256": HEX64, "--operation-sha256": HEX64, "--authorization-sha256": HEX64, "--nonce": HEX32,
          "--archive-name": NAME, "--repo-id": HEX64, "--key-epoch": HEX32}
WRITE_ONLY = {"--go": PATH, "--go-sig": PATH, "--gate-authorization-sha256": HEX64}


class Stop(Exception):
    pass


def _parse(argv):
    if len(argv) < 2 or argv[0] != "--mode" or argv[1] not in ("dry", "write"):
        raise Stop("G6PR_USAGE")
    mode = argv[1]
    spec = dict(COMMON)
    if mode == "write":
        spec.update(WRITE_ONLY)
    rest = argv[2:]
    if len(rest) != 2 * len(spec):
        raise Stop("G6PR_USAGE")
    got = {}
    for i in range(0, len(rest), 2):
        k, v = rest[i], rest[i + 1]
        if k not in spec or k in got or spec[k].fullmatch(v) is None:
            raise Stop("G6PR_USAGE")
        got[k] = v
    got["--mode"] = mode
    return got


def _read_driver(path, uid):
    """One descriptor, strict metadata, whole file in memory.  Never re-opens `path`."""
    parent = os.path.dirname(path)
    try:
        pst = os.lstat(parent)
        if not stat.S_ISDIR(pst.st_mode) or pst.st_uid != uid or pst.st_mode & 0o022:
            raise Stop("G6PR_DRIVER_META")
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        raise Stop("G6PR_DRIVER_UNREADABLE") from None
    try:
        st = os.fstat(fd)
        if (not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_uid != uid or st.st_mode & 0o022
                or not 0 < st.st_size <= MAX_DRIVER):
            raise Stop("G6PR_DRIVER_META")
        chunks, total = [], 0
        while True:
            chunk = os.read(fd, 1 << 16)
            if not chunk:
                break
            chunks.append(chunk)
            total += len(chunk)
            if total > MAX_DRIVER:
                raise Stop("G6PR_DRIVER_META")
        raw = b"".join(chunks)
        if len(raw) != st.st_size or os.fstat(fd).st_size != st.st_size:
            raise Stop("G6PR_DRIVER_META")
    except OSError:
        raise Stop("G6PR_DRIVER_UNREADABLE") from None
    finally:
        os.close(fd)
    return raw


def _load_driver(path, want_sha, uid, after_hash=None):
    raw = _read_driver(path, uid)
    if hashlib.sha256(raw).hexdigest() != want_sha:
        raise Stop("G6PR_DRIVER_SHA_MISMATCH")
    if after_hash is not None:  # test hook: lets a test swap the file between hash and use
        after_hash(path)
    try:
        code = compile(raw, path, "exec", dont_inherit=True)
        mod = types.ModuleType("qa525_cut_pinned")
        mod.__file__ = path
        exec(code, mod.__dict__)  # noqa: S102 - the exact bytes that were just hashed
    except Exception:  # noqa: BLE001 - never echo loader text
        raise Stop("G6PR_DRIVER_LOAD_FAILED") from None
    return mod


def _check_go(cut, opts, d, uid):
    go_path, sig_path = opts["--go"], opts["--go-sig"]
    go_dir = d.get("go_dir", cut.G6_GO_TEMP_ROOT)
    cut._g6_check_go_location(go_path, uid, go_dir)
    cut._g6_check_go_location(sig_path, uid, go_dir)
    cfg = cut._g6_go_cfg(d)
    now = d.get("now", int(time.time()))
    return cut.g6_check_go(cut._g6_read_go_file(go_path, uid, cut.G6_GO_MAX_BYTES),
                           cut._g6_read_go_file(sig_path, uid, cut.G6_GOSIG_MAX_BYTES),
                           "review", opts["--operation-sha256"], opts["--driver-sha256"], now, cfg)


def run(argv, out, deps=None):
    d = deps or {}
    opts = _parse(argv)
    euid = d.get("euid", os.geteuid())
    if euid != 0 and not d.get("allow_non_root"):
        raise Stop("G6PR_NOT_ROOT")
    uid = d.get("uid", euid)
    cut = _load_driver(d.get("driver_path", DRIVER), opts["--driver-sha256"], d.get("driver_uid", 0), d.get("after_hash"))
    pins = dict(cut.G6_PINS)
    pins[NJ] = cut.LIB_PINS[NJ]
    mods = cut.load_libs(d.get("lib_dir", cut.G6_LIB_DIR), pins)
    state_root = d.get("state_root", mods[cut.G6_RUN].STATE_ROOT)
    driver = "sha256:" + opts["--driver-sha256"]
    policy = "sha256:" + hashlib.sha256(cut.G6_POLICY.encode()).hexdigest()
    admission = "sha256:" + hashlib.sha256("|".join(
        [driver, policy, opts["--authorization-sha256"], opts["--operation-sha256"]]).encode()).hexdigest()
    authorization = {"driver_sha256": driver, "policy_sha256": policy, "admission_sha256": admission,
                     "g6_operation_sha256": opts["--operation-sha256"], "g6_command": "review"}
    rec = cut.build_a0_g6_params(mods, state_root, opts["--archive-name"], opts["--repo-id"], opts["--key-epoch"],
                                 authorization, opts["--nonce"], uid)
    raw = cut._a0_g6_params_canonical(rec)
    path = os.path.join(state_root, "state-v2", cut.G6_PARAMS_NAME)
    out("G6PR_MODE=" + opts["--mode"])
    out("G6PR_ARCHIVE=" + opts["--archive-name"])
    out("G6PR_OPERATION_SHA256=" + opts["--operation-sha256"])
    out("G6PR_ADMISSION_SHA256=" + admission)
    out("G6PR_PARAMS_SHA256=" + hashlib.sha256(raw).hexdigest())
    if opts["--mode"] == "dry":
        out("G6PR_PARAMS_WRITTEN=no")
        out("G6PR=PASS_DRY")
        return 0
    _check_go(cut, opts, d, uid)
    out("G6PR_GO_VERIFIED=yes")
    cut._spend_authorization(d.get("journal_root", cut.G6_JOURNAL_ROOT), opts["--gate-authorization-sha256"], uid)
    cut.write_a0_g6_params(path, rec)
    if cut.load_a0_g6_params(path, uid) != rec:
        raise Stop("G6PR_READBACK_MISMATCH")
    out("G6PR_PARAMS_WRITTEN=yes")
    out("G6PR=PASS_WRITE")
    return 0


def main(argv=None, deps=None, out=None):
    out = out or (lambda line: sys.stdout.write(line + "\n"))
    try:
        return run(sys.argv[1:] if argv is None else argv, out, deps)
    except Stop as exc:
        out("G6PR=STOP " + str(exc))
    except Exception as exc:  # noqa: BLE001 - never a traceback, path or secret
        # the driver raises its own closed-code `Stop` (fixed strings); anything else is reported generically
        out("G6PR=STOP " + (str(exc) if exc.__class__.__name__ == "Stop" else "G6PR_UNEXPECTED"))
    return 1


if __name__ == "__main__":
    sys.exit(main())
