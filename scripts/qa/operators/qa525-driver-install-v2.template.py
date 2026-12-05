#!/usr/bin/env python3
"""QA525 gate DRIVER-INSTALL-V2: install the cut v2 driver ALONGSIDE the installed G6 driver.  CANDIDATE, NOT AUTHORISED, NOT A GO.
Generated from this template by qa525-driver-install-v2-build.py: the v2 driver and the G6 evidence library are EMBEDDED (one file = one hash).
Modes (exactly one per process): preflight | apply <bind> | rollback <bind>; bind = "dev:ino" of /opt/centenario/qa525-manual-cut-e5c40d3a
printed by `preflight` (just-in-time; any change = STOP).
Installs exactly two NEW files, root 0644 nlink 1, O_EXCL, never overwriting and never deleting:
  <base>/lib/qa525-vnext-g6-v2-evidence.py      (pinned evidence checker the v2 driver loads by hash)
  <base>/qa525-manual-cut-e5c40d3a-v2.py        (the v2 driver)
The installed G6 driver (pinned G6_DRIVER) and the 11 pinned libraries are verified and NEVER modified.  Preflight/apply require the base
dir to hold exactly {lib, G6 driver}, `lib` exactly the 11 pinned libraries, and both targets ABSENT.  Failure of apply renames what this run
created to `.apply-failed-` (renameat2 NOREPLACE); rollback renames both to `.rolledback-`.  No process, no socket, no import/execution of
the driver.  Output: `V2DI_<MODE>_OK ...` or `V2DI_STOP <CODE>`.
"""
import base64
import ctypes
import errno
import hashlib
import os
import re
import stat
import sys

OPT_PARENT = "/opt/centenario"
BASE = "qa525-manual-cut-e5c40d3a"
LIB = "lib"
G6_DRIVER_NAME = "qa525-manual-cut-e5c40d3a.py"
G6_DRIVER = ("0ff26bf6c0637e9ea45e05086ba7744395c090aee3030d45018983e03f1fdccb", 52675)  # installed by DRIVER-INSTALL, never touched
V2_NAME = "qa525-manual-cut-e5c40d3a-v2.py"
# The G6 DRIVER-INSTALL UPGRADE (#525 7231309375) preserved the previous driver next to the new one; the base therefore holds exactly
# {lib, G6 driver, this superseded copy}.  It is pinned by name, size and hash and is never touched.
SUPERSEDED_NAME = G6_DRIVER_NAME + ".superseded-c9cd98c7"
SUPERSEDED = ("c9cd98c7d2d0ab588655550e8a841f01f65f1887673ff585e7f6ad5221e91962", 51347)
EVIDENCE_NAME = "qa525-vnext-g6-v2-evidence.py"
SUFFIX_RB = ".rolledback-20261201"
SUFFIX_FAIL = ".apply-failed-20261201"
MODES = ("preflight", "apply", "rollback")
BIND_RE = re.compile(r"\A([0-9]{1,20}):([0-9]{1,20})\Z")
DIR_FLAGS = os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC
RENAME_NOREPLACE = 1
# GENERATED, do not edit: {name: (sha256, size, base64 lines)} for the two embedded files, and the 11 library pins (sha256 by name).
BLOBS = {}  # @@BLOBS@@
LIBS = {}  # @@LIBS@@


class Stop(Exception):
    pass


def _hook(stage):  # deterministic fault-injection seam; no-op in production
    return None


def _renameat2():
    try:
        fn = ctypes.CDLL(None, use_errno=True).renameat2
    except (OSError, AttributeError):
        raise Stop("RENAMEAT2_UNAVAILABLE") from None
    fn.argtypes = [ctypes.c_int, ctypes.c_char_p, ctypes.c_int, ctypes.c_char_p, ctypes.c_uint]
    fn.restype = ctypes.c_int
    return fn


def _rename(pfd, src, dst):
    rc = _renameat2()(pfd, os.fsencode(src), pfd, os.fsencode(dst), RENAME_NOREPLACE)
    if rc != 0:
        err = ctypes.get_errno()
        raise Stop("RENAME_REFUSED_ERRNO_%s" % errno.errorcode.get(err, str(err)))


def blob(name):
    if name not in BLOBS:
        raise Stop("BLOB_NOT_EMBEDDED")
    want, size, lines = BLOBS[name]
    try:
        data = base64.b64decode("".join(lines), validate=True)
    except ValueError:
        raise Stop("BLOB_DECODE_FAILED") from None
    if not re.fullmatch(r"[0-9a-f]{64}", want) or len(data) != size or hashlib.sha256(data).hexdigest() != want:
        raise Stop("BLOB_HASH_MISMATCH")
    return data


def _open_dir(pfd, name, mode, uid, code, exact=True):
    try:
        st = os.stat(name, dir_fd=pfd, follow_symlinks=False)
        fd = os.open(name, DIR_FLAGS, dir_fd=pfd)
    except OSError:
        raise Stop(code) from None
    ok = stat.S_ISDIR(st.st_mode) and st.st_uid == uid and os.fstat(fd).st_ino == st.st_ino
    ok = ok and (stat.S_IMODE(st.st_mode) == mode if exact else not stat.S_IMODE(st.st_mode) & 0o022)
    if not ok:
        os.close(fd)
        raise Stop(code)
    return fd


def _read_regular(dfd, name, uid, size):
    try:
        st = os.stat(name, dir_fd=dfd, follow_symlinks=False)
        if (not stat.S_ISREG(st.st_mode) or st.st_uid != uid or st.st_nlink != 1 or stat.S_IMODE(st.st_mode) != 0o644
                or (size is not None and st.st_size != size) or st.st_size > (1 << 22)):
            raise Stop("INSTALLED_STATE_UNEXPECTED")
        fd = os.open(name, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=dfd)
        try:
            got = os.read(fd, st.st_size + 1)
        finally:
            os.close(fd)
    except OSError:
        raise Stop("INSTALLED_STATE_UNEXPECTED") from None
    if len(got) != st.st_size:
        raise Stop("INSTALLED_STATE_UNEXPECTED")
    return got


def _exists(dfd, name):
    try:
        os.stat(name, dir_fd=dfd, follow_symlinks=False)
        return True
    except FileNotFoundError:
        return False
    except OSError:
        raise Stop("IO") from None


def _state(opt_parent, uid, expect_v2):
    """Verify the host layout; returns (pfd, bfd, lfd, bst). expect_v2: False = both targets absent, True = both present+exact."""
    if os.path.realpath(opt_parent) != opt_parent:
        raise Stop("PARENT_NOT_CANONICAL")
    pfd = bfd = lfd = None
    try:
        try:
            pfd = os.open(opt_parent, DIR_FLAGS)
            pst = os.fstat(pfd)
        except OSError:
            raise Stop("PARENT_OPEN_REFUSED") from None
        if not stat.S_ISDIR(pst.st_mode) or pst.st_uid != uid or stat.S_IMODE(pst.st_mode) & 0o022:
            raise Stop("PARENT_NOT_SAFE")
        bfd = _open_dir(pfd, BASE, 0o755, uid, "BASE_STATE_UNEXPECTED")
        lfd = _open_dir(bfd, LIB, 0o755, uid, "LIB_STATE_UNEXPECTED", exact=False)
        base_names = sorted(os.listdir(bfd))
        lib_names = sorted(os.listdir(lfd))
        want_base = [LIB, G6_DRIVER_NAME, SUPERSEDED_NAME] + ([V2_NAME] if expect_v2 else [])
        want_lib = sorted(list(LIBS) + ([EVIDENCE_NAME] if expect_v2 else []))
        if base_names != sorted(want_base):
            raise Stop("BASE_LISTING_UNEXPECTED")
        if lib_names != want_lib:
            raise Stop("LIB_LISTING_UNEXPECTED")
        for n, h in LIBS.items():
            if hashlib.sha256(_read_regular(lfd, n, uid, None)).hexdigest() != h:
                raise Stop("LIB_HASH_MISMATCH")
        g6 = _read_regular(bfd, G6_DRIVER_NAME, uid, G6_DRIVER[1])
        if hashlib.sha256(g6).hexdigest() != G6_DRIVER[0]:
            raise Stop("G6_DRIVER_HASH_MISMATCH")
        old = _read_regular(bfd, SUPERSEDED_NAME, uid, SUPERSEDED[1])
        if hashlib.sha256(old).hexdigest() != SUPERSEDED[0]:
            raise Stop("SUPERSEDED_HASH_MISMATCH")
        if expect_v2:
            for dfd, n in ((lfd, EVIDENCE_NAME), (bfd, V2_NAME)):
                want = blob(n)
                if _read_regular(dfd, n, uid, len(want)) != want:
                    raise Stop("V2_STATE_HASH_MISMATCH")
        return pfd, bfd, lfd, os.fstat(bfd)
    except BaseException:
        for fd in (lfd, bfd, pfd):
            if fd is not None:
                os.close(fd)
        raise


def _bind(bind, bst):
    m = BIND_RE.match(bind or "")
    if not m or (int(m.group(1)), int(m.group(2))) != (bst.st_dev, bst.st_ino):
        raise Stop("BIND_MISMATCH")


def _write_new(dfd, name, data):
    fd = os.open(name, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o644, dir_fd=dfd)
    try:
        os.fchmod(fd, 0o644)
        if os.write(fd, data) != len(data):
            raise OSError(errno.EIO, "short write")
        os.fsync(fd)
    finally:
        os.close(fd)


def preflight(opt_parent, uid):
    blob(EVIDENCE_NAME), blob(V2_NAME)
    fds = _state(opt_parent, uid, False)
    try:
        st = fds[3]
        return "V2DI_PREFLIGHT_OK bind=%d:%d uid=%d libs=%d g6=%s v2=%s evidence=%s" % (
            st.st_dev, st.st_ino, uid, len(LIBS), G6_DRIVER[0], BLOBS[V2_NAME][0], BLOBS[EVIDENCE_NAME][0])
    finally:
        for fd in fds[:3]:
            os.close(fd)


def apply(opt_parent, uid, bind):
    ev, drv = blob(EVIDENCE_NAME), blob(V2_NAME)
    pfd, bfd, lfd, bst = _state(opt_parent, uid, False)
    created = []
    try:
        _bind(bind, bst)
        _hook("before-write")
        try:
            _write_new(lfd, EVIDENCE_NAME, ev)
            created.append((lfd, EVIDENCE_NAME))
            _hook("after-evidence")
            _write_new(bfd, V2_NAME, drv)
            created.append((bfd, V2_NAME))
            _hook("after-driver")
            os.fsync(lfd), os.fsync(bfd)
        except (OSError, Stop) as exc:
            report = []
            for dfd, n in reversed(created):
                try:
                    _rename(dfd, n, n + SUFFIX_FAIL)
                    report.append(n)
                except Stop:
                    report.append(n + ":RENAME_FAILED")
            raise Stop("APPLY_FAILED_%s_MOVED_%s" % (exc if isinstance(exc, Stop) else "IO", ",".join(report) or "NONE")) from None
        for fd in (lfd, bfd, pfd):
            os.close(fd)
        lfd = bfd = pfd = None
        fds = _state(opt_parent, uid, True)
        for fd in fds[:3]:
            os.close(fd)
        return "V2DI_APPLY_OK uid=%d v2=%s evidence=%s g6=%s" % (uid, BLOBS[V2_NAME][0], BLOBS[EVIDENCE_NAME][0], G6_DRIVER[0])
    finally:
        for fd in (lfd, bfd, pfd):
            if fd is not None:
                os.close(fd)


def rollback(opt_parent, uid, bind):
    pfd, bfd, lfd, bst = _state(opt_parent, uid, True)
    try:
        _bind(bind, bst)
        _rename(bfd, V2_NAME, V2_NAME + SUFFIX_RB)
        _rename(lfd, EVIDENCE_NAME, EVIDENCE_NAME + SUFFIX_RB)
        os.fsync(lfd), os.fsync(bfd)
        return "V2DI_ROLLBACK_OK uid=%d moved=%s,%s" % (uid, V2_NAME + SUFFIX_RB, EVIDENCE_NAME + SUFFIX_RB)
    finally:
        for fd in (lfd, bfd, pfd):
            os.close(fd)


def main(argv=None, opt_parent=OPT_PARENT, uid=None):
    a = sys.argv[1:] if argv is None else argv
    try:
        uid = os.geteuid() if uid is None else uid
        if uid != 0 and opt_parent == OPT_PARENT:
            raise Stop("ROOT_REQUIRED")
        if not a or a[0] not in MODES or len(a) != (1 if a[0] == "preflight" else 2):
            raise Stop("ARGS_INVALID")
        mode = a[0]
        if mode == "preflight":
            out = preflight(opt_parent, uid)
        else:
            out = (apply if mode == "apply" else rollback)(opt_parent, uid, a[1])
        sys.stdout.write(out + "\n")
        return 0
    except Stop as exc:
        sys.stdout.write("V2DI_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("V2DI_STOP UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
