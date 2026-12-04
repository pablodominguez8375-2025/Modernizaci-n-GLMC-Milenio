"""QA525 gate DRIVER-INSTALL-V4: install the corrected cut driver (Stop classification + read-only rehearsal).  CANDIDATE, NOT AUTHORISED, NOT A GO.
Generated from this template by qa525-driver-install-v4-build.py: the v4 driver is EMBEDDED (one file = one hash).
Modes (exactly one per process): preflight | apply <bind> | rollback <bind>; bind = "dev:ino" of /opt/centenario/qa525-manual-cut-e5c40d3a
printed by preflight (just-in-time; any change = STOP).
Installs exactly ONE NEW file, root 0644 nlink 1, O_EXCL, never overwriting and never deleting:
  <base>/qa525-manual-cut-e5c40d3a-v4.py        (the corrected cut driver)
The installed G6 driver, superseded copy, v2 driver, existing v3 driver (all pinned by name, size and hash) and the 11 pinned libraries plus
evidence library are verified and NEVER modified. Preflight/apply require the base dir to hold exactly {lib, G6 driver, superseded, v2, existing v3}
and lib exactly the 11 pinned libraries + evidence library; the v4 target must be ABSENT. Failure of apply renames only what this run created to
.apply-failed-20261203 (renameat2 NOREPLACE); rollback renames the v4 driver to .rolledback-20261203. No process, no socket, no import/execution of
the driver. Output: V4DI_*_OK ... or V4DI_STOP <CODE>.
"""QA525 gate DRIVER-INSTALL-V3: install the corrected cut driver (read-only A0 lock inventory) ALONGSIDE the installed v2 driver.  CANDIDATE, NOT AUTHORISED, NOT A GO.
Generated from this template by qa525-driver-install-v3-build.py: the v3 driver is EMBEDDED (one file = one hash).
Modes (exactly one per process): preflight | apply <bind> | rollback <bind>; bind = "dev:ino" of /opt/centenario/qa525-manual-cut-e5c40d3a
printed by `preflight` (just-in-time; any change = STOP).
Installs exactly ONE NEW file, root 0644 nlink 1, O_EXCL, never overwriting and never deleting:
  <base>/qa525-manual-cut-e5c40d3a-v3.py        (the corrected cut driver)
The installed G6 driver, the superseded copy, the installed v2 driver (pinned name, size, hash) and the 11 pinned libraries plus the pinned
evidence library are verified and NEVER modified.  Preflight/apply require the base dir to hold exactly {lib, G6 driver, superseded, v2} and `lib`
exactly the 11 pinned libraries + the evidence library, and the v3 target ABSENT.  Failure of apply renames what this run created to
`.apply-failed-` (renameat2 NOREPLACE); rollback renames the v3 driver to `.rolledback-`.  No process, no socket, no import/execution of
the driver.  Output: `V4DI_<MODE>_OK ...` or `V4DI_STOP <CODE>`.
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
V2_NAME = "qa525-manual-cut-e5c40d3a-v2.py"  # installed by DRIVER-INSTALL-V2, never touched
V2 = ("f1d87d84691946611890f42b6175ecf0beadafb6dfda07613a10efccdd8f95f7", 88297)
V3_OLD_NAME = "qa525-manual-cut-e5c40d3a-v3.py"  # installed by DRIVER-INSTALL-V3 (0bae36fd), never touched
V3_OLD = ("0bae36fd8d04b26671245544bfa42aa1a3e4dcdf55eedbac61584e30dc4a511a", 90135)
V3_NAME = "qa525-manual-cut-e5c40d3a-v4.py"
EVIDENCE = ("add8e206d12a5814612db0e77e9438d4a885520c724e1714734b8e5ef4697f32", 8917)
# The G6 DRIVER-INSTALL UPGRADE (#525 7231309375) preserved the previous driver next to the new one; the base therefore holds exactly
# {lib, G6 driver, this superseded copy}.  It is pinned by name, size and hash and is never touched.
SUPERSEDED_NAME = G6_DRIVER_NAME + ".superseded-c9cd98c7"
SUPERSEDED = ("c9cd98c7d2d0ab588655550e8a841f01f65f1887673ff585e7f6ad5221e91962", 51347)
EVIDENCE_NAME = "qa525-vnext-g6-v2-evidence.py"
SUFFIX_RB = ".rolledback-20261203"
SUFFIX_FAIL = ".apply-failed-20261203"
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


def _os_write(fd, data):  # seam for short / zero-progress write injection
    return os.write(fd, data)


def _os_close(fd):  # seam for close-failure injection
    os.close(fd)


def _os_fsync(fd):  # seam for directory-fsync failure injection
    os.fsync(fd)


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


def _state(opt_parent, uid, expect_v3):
    """Verify the host layout; returns (pfd, bfd, lfd, bst). expect_v3: False = v3 target absent, True = present+exact."""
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
        want_base = [LIB, G6_DRIVER_NAME, SUPERSEDED_NAME, V2_NAME, V3_OLD_NAME] + ([V3_NAME] if expect_v3 else [])
        want_lib = sorted(list(LIBS) + [EVIDENCE_NAME])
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
        ev = _read_regular(lfd, EVIDENCE_NAME, uid, EVIDENCE[1])
        if hashlib.sha256(ev).hexdigest() != EVIDENCE[0]:
            raise Stop("EVIDENCE_HASH_MISMATCH")
        v2 = _read_regular(bfd, V2_NAME, uid, V2[1])
        if hashlib.sha256(v2).hexdigest() != V2[0]:
            raise Stop("V2_HASH_MISMATCH")
        v3o = _read_regular(bfd, V3_OLD_NAME, uid, V3_OLD[1])
        if hashlib.sha256(v3o).hexdigest() != V3_OLD[0]:
            raise Stop("V3_OLD_HASH_MISMATCH")
        if expect_v3:
            want = blob(V3_NAME)
            if _read_regular(bfd, V3_NAME, uid, len(want)) != want:
                raise Stop("V3_STATE_HASH_MISMATCH")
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


def _os_open(name, flags, mode, dfd):  # seam: simulate "created, then interrupted before the descriptor is returned"
    return os.open(name, flags, mode, dir_fd=dfd)


def _write_new(dfd, name, data, created):
    """Create `name` O_EXCL and write it.  The name is tracked in `created` from the instant it exists, so ANY later failure
    (fchmod, zero/short write, fsync, close) leaves a name that apply() moves aside instead of an unclassified partial file."""
    # The name is registered as "pending" BEFORE the create call, so an interrupt delivered after the kernel created the file but before
    # this function got the descriptor still leaves a tracked name (never MOVED_NONE with the target present).  A DEFINITIVE open
    # failure (OSError, e.g. EEXIST) removes the entry: nothing of ours exists then.
    entry = [dfd, name, "pending"]
    created.append(entry)
    try:
        fd = _os_open(name, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o644, dfd)
    except OSError:
        created.remove(entry)
        raise
    entry[2] = "created"
    try:
        _hook("after-create")
        os.fchmod(fd, 0o644)
        _hook("after-fchmod")
        view, off = memoryview(data), 0
        while off < len(data):
            n = _os_write(fd, view[off:])
            if type(n) is not int or isinstance(n, bool) or n <= 0 or n > len(data) - off:
                raise OSError(errno.EIO, "write made no progress")
            off += n
        _hook("after-write")
        os.fsync(fd)
        _hook("after-fsync")
    except BaseException:
        try:
            _os_close(fd)
        except OSError:
            pass
        raise
    _os_close(fd)  # a failing close is an error too: apply() classifies and moves the name aside


def _move_aside(created):
    """Rename every created name aside (NOREPLACE, never delete) and fsync each directory; report states explicitly.  NEVER raises,
    not even for KeyboardInterrupt/BaseException inside the recovery itself: per name `<n>` (moved), `<n>:RENAME_FAILED` (refused, the
    name is still in place) or `<n>:RENAME_UNCERTAIN` (interrupted/unknown error: the final name MAY still hold the file, or the
    suffix name may exist; inspect metadata only), and `DIR_FSYNC_UNCERTAIN` when the rename durability could not be confirmed."""
    report, dirs = [], []
    for dfd, n, state in reversed(created):
        if state == "pending":  # create may or may not have happened: if the name exists it is moved aside and flagged
            try:
                os.stat(n, dir_fd=dfd, follow_symlinks=False)
            except FileNotFoundError:
                report.append(n + ":NOT_CREATED")
                continue
            except BaseException:  # noqa: BLE001 - unknown: attempt the move anyway
                pass
            n_report = n + ":MOVED_OWNER_UNCERTAIN"
        else:
            n_report = n
        try:
            _rename(dfd, n, n + SUFFIX_FAIL)
            report.append(n_report)
            if dfd not in dirs:
                dirs.append(dfd)
        except Stop:
            report.append(n + ":RENAME_FAILED")
        except BaseException:  # noqa: BLE001 - interrupt or unexpected error DURING recovery: report, never propagate
            report.append(n + ":RENAME_UNCERTAIN")
            if dfd not in dirs:
                dirs.append(dfd)
    for dfd in dirs:
        try:
            _os_fsync(dfd)
        except BaseException:  # noqa: BLE001
            report.append("DIR_FSYNC_UNCERTAIN")
            break
    return ",".join(report) or "NONE"


def preflight(opt_parent, uid):
    blob(V3_NAME)
    fds = _state(opt_parent, uid, False)
    try:
        st = fds[3]
        return "V4DI_PREFLIGHT_OK bind=%d:%d uid=%d libs=%d v2=%s v3=%s" % (
            st.st_dev, st.st_ino, uid, len(LIBS), V2[0], BLOBS[V3_NAME][0])
    finally:
        for fd in fds[:3]:
            os.close(fd)


def apply(opt_parent, uid, bind):
    drv = blob(V3_NAME)
    pfd, bfd, lfd, bst = _state(opt_parent, uid, False)
    created = []
    try:
        _bind(bind, bst)
        _hook("before-write")
        try:
            _write_new(bfd, V3_NAME, drv, created)
            _hook("after-driver")
            os.fsync(bfd)
        except BaseException as exc:  # noqa: BLE001 - includes KeyboardInterrupt: fixed codes only, never host text
            code = exc if isinstance(exc, Stop) else ("IO" if isinstance(exc, Exception) else "INTERRUPTED")
            raise Stop("APPLY_FAILED_%s_MOVED_%s" % (code, _move_aside(created))) from None
        # Keep the original directory pinned through verification and recovery.
        # Reopening by path after a failed check could quarantine a different directory's file.
        try:
            fds = _state(opt_parent, uid, True)
            try:
                _bind(bind, fds[3])
            finally:
                for fd in fds[:3]:
                    os.close(fd)
        except BaseException as exc:  # noqa: BLE001 - include interrupts; never print host error text
            code = exc if isinstance(exc, Stop) else ("IO" if isinstance(exc, Exception) else "INTERRUPTED")
            raise Stop("APPLY_VERIFY_FAILED_%s_MOVED_%s" % (code, _move_aside(created))) from None
        return "V4DI_APPLY_OK uid=%d v3=%s v2=%s" % (uid, BLOBS[V3_NAME][0], V2[0])
    finally:
        for fd in (lfd, bfd, pfd):
            if fd is not None:
                os.close(fd)


def rollback(opt_parent, uid, bind):
    pfd, bfd, lfd, bst = _state(opt_parent, uid, True)
    try:
        _bind(bind, bst)
        try:
            _rename(bfd, V3_NAME, V3_NAME + SUFFIX_RB)
        except Stop:
            raise  # refused: nothing moved
        except BaseException:  # noqa: BLE001 - interrupt/unknown error during the rename: state unknown, inspect metadata only
            raise Stop("ROLLBACK_RENAME_UNCERTAIN_%s_OR_%s" % (V3_NAME, V3_NAME + SUFFIX_RB)) from None
        try:
            _os_fsync(bfd)
        except BaseException:  # noqa: BLE001
            raise Stop("ROLLBACK_MOVED_%s_DIR_FSYNC_UNCERTAIN" % (V3_NAME + SUFFIX_RB)) from None
        return "V4DI_ROLLBACK_OK uid=%d moved=%s" % (uid, V3_NAME + SUFFIX_RB)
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
        sys.stdout.write("V4DI_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("V4DI_STOP UNEXPECTED\n")
        return 1
    except BaseException:  # noqa: BLE001 - KeyboardInterrupt etc. outside the recovery paths: fixed line, no traceback
        sys.stdout.write("V4DI_STOP INTERRUPTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
