#!/usr/bin/env python3
"""QA525 G6 COPY-OUT gate: copy the ENCRYPTED backup archive from exports-v2 to the operator's home (O_EXCL).

Run as root on glmdch:
  sudo python3 -I qa525-g6-copyout-gate.py --archive-name N --archive-sha256 H --archive-size B
It reads ONLY the pinned archive (restic-encrypted tar.gz).  It never opens key-v2 / repo-v2 / state-v2 contents,
never uses the network, Docker, restic or systemd, and never prints secrets.

Flow (each step prints one `G6CO_*` line; any failure => STOP, exit 1, no retry):
  1. state root / exports-v2: real dirs, root, 0700; source regular file, root, 0600, nlink 1, exact size.
  2. sha256(source) == pin (BEFORE).
  3. Destination /home/soporte (real dir, owned by soporte, no group/other write) must NOT contain the name.
  4. Create destination with O_CREAT|O_EXCL|O_NOFOLLOW mode 0600, stream copy, fsync, fchown soporte:soporte.
  5. sha256(destination) == pin and size == pin; source re-hashed (AFTER) and its identity (dev/ino/mtime/size) unchanged.
  Space: free bytes on the destination filesystem >= 3 x size.
  On a failure after step 4 the destination is NOT deleted: it is renamed to `<name>.copy-failed-<ns>` (non-destructive).
"""
import hashlib
import os
import pwd
import re
import shutil
import stat
import sys
import time

STATE_ROOT = "/var/lib/pmgm-qa525-g6-v2"
EXPORTS = "exports-v2"
DEST_USER = "soporte"
NAME = re.compile(r"centenario-qa-g6-v2-CIFRADO-[0-9]{8}T[0-9]{6}Z\.tar\.gz\Z")
HEX64 = re.compile(r"[a-f0-9]{64}\Z")
MAX_BYTES = 64 * 1024 * 1024
BLOCK = 1 << 20


class Stop(Exception):
    pass


def parse(argv):
    names = {"--archive-name": NAME, "--archive-sha256": HEX64, "--archive-size": re.compile(r"[1-9][0-9]{0,9}\Z")}
    if len(argv) != 6:
        raise Stop("G6CO_USAGE")
    opts = {}
    for flag, value in zip(argv[0::2], argv[1::2]):
        if flag not in names or flag[2:] in opts or names[flag].fullmatch(value) is None:
            raise Stop("G6CO_USAGE")
        opts[flag[2:]] = value
    opts["archive-size"] = int(opts["archive-size"])
    if opts["archive-size"] > MAX_BYTES:
        raise Stop("G6CO_USAGE")
    return opts


def _dir(path, mode=None, uid=0):
    try:
        info = os.lstat(path)
    except OSError:
        raise Stop("G6CO_MISSING") from None
    if not stat.S_ISDIR(info.st_mode) or info.st_uid != uid:
        raise Stop("G6CO_META_MISMATCH")
    if mode is not None and stat.S_IMODE(info.st_mode) != mode:
        raise Stop("G6CO_META_MISMATCH")
    return info


def _hash_fd(fd):
    digest = hashlib.sha256()
    os.lseek(fd, 0, os.SEEK_SET)
    while True:
        block = os.read(fd, BLOCK)
        if not block:
            return digest.hexdigest()
        digest.update(block)


def _ident(info):
    return (info.st_dev, info.st_ino, info.st_size, info.st_mtime_ns, info.st_uid, stat.S_IMODE(info.st_mode),
            info.st_nlink)


def run(opts, out, state_root=STATE_ROOT, home=None, dest_user=DEST_USER, euid=None):
    if (os.geteuid() if euid is None else euid) != 0:
        raise Stop("G6CO_NOT_ROOT")
    try:
        pw = pwd.getpwnam(dest_user)
    except KeyError:
        raise Stop("G6CO_NO_USER") from None
    if pw.pw_uid == 0:
        raise Stop("G6CO_NO_USER")
    home = home or pw.pw_dir
    name, pin, size = opts["archive-name"], opts["archive-sha256"], opts["archive-size"]
    _dir(state_root, 0o700)
    exports = os.path.join(state_root, EXPORTS)
    _dir(exports, 0o700)
    home_info = _dir(home, None, pw.pw_uid)
    if stat.S_IMODE(home_info.st_mode) & 0o022 or os.path.realpath(home) != home:
        raise Stop("G6CO_HOME_INVALID")
    free = shutil.disk_usage(home).free
    out("G6CO_FREE_BYTES=%d" % free)
    if free < 3 * size:
        raise Stop("G6CO_SPACE")
    out("G6CO_PRECHECK=OK")

    src_path = os.path.join(exports, name)
    dst_path = os.path.join(home, name)
    try:
        os.lstat(dst_path)
        raise Stop("G6CO_DEST_EXISTS")
    except FileNotFoundError:
        pass
    sfd = os.open(src_path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    created = False
    try:
        before = os.fstat(sfd)
        if (not stat.S_ISREG(before.st_mode) or before.st_uid != 0 or stat.S_IMODE(before.st_mode) != 0o600
                or before.st_nlink != 1 or before.st_size != size):
            raise Stop("G6CO_SRC_META_MISMATCH")
        out("G6CO_SRC_META=root:0600:nlink1:size%d dev:ino=%d:%d" % (before.st_size, before.st_dev, before.st_ino))
        if _hash_fd(sfd) != pin:
            raise Stop("G6CO_SRC_HASH_BEFORE")
        out("G6CO_SRC_SHA256_BEFORE=OK")

        dfd = os.open(dst_path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        created = True
        try:
            os.fchmod(dfd, 0o600)
            os.lseek(sfd, 0, os.SEEK_SET)
            copied = 0
            while True:
                block = os.read(sfd, BLOCK)
                if not block:
                    break
                view = memoryview(block)
                while view:
                    view = view[os.write(dfd, view):]
                copied += len(block)
            os.fsync(dfd)
            os.fchown(dfd, pw.pw_uid, pw.pw_gid)
        finally:
            os.close(dfd)
        if copied != size:
            raise Stop("G6CO_COPY_SIZE")
        out("G6CO_COPIED_BYTES=%d" % copied)

        rfd = os.open(dst_path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
        try:
            dinfo = os.fstat(rfd)
            if (not stat.S_ISREG(dinfo.st_mode) or dinfo.st_uid != pw.pw_uid or dinfo.st_nlink != 1
                    or stat.S_IMODE(dinfo.st_mode) != 0o600 or dinfo.st_size != size):
                raise Stop("G6CO_DST_META_MISMATCH")
            if _hash_fd(rfd) != pin:
                raise Stop("G6CO_DST_HASH")
        finally:
            os.close(rfd)
        out("G6CO_DST_META=%s:0600:nlink1:size%d dev:ino=%d:%d" % (dest_user, size, dinfo.st_dev, dinfo.st_ino))
        out("G6CO_DST_SHA256=OK")

        if _hash_fd(sfd) != pin or _ident(os.fstat(sfd)) != _ident(before):
            raise Stop("G6CO_SRC_CHANGED")
        out("G6CO_SRC_SHA256_AFTER=OK")
        out("G6CO_SRC_UNCHANGED=OK")
        created = False
    except BaseException:
        if created:
            failed = "%s.copy-failed-%d" % (dst_path, time.time_ns())
            try:
                os.rename(dst_path, failed)
                out("G6CO_DEST_RENAMED=%s" % failed)
            except OSError:
                out("G6CO_DEST_RENAMED=NO")
        raise
    finally:
        os.close(sfd)
    out("G6CO_ARCHIVE_SHA256=%s" % pin)
    out("G6CO_DEST=%s" % dst_path)
    out("G6CO_COPYOUT=PASS")


def main(argv=None, out=None):
    out = out or (lambda line: print(line, flush=True))
    try:
        run(parse(sys.argv[1:] if argv is None else argv), out)
    except Stop as exc:
        out("G6CO_STOP=%s" % exc)
        return 1
    except OSError as exc:
        out("G6CO_STOP=G6CO_OSERROR_%s" % (exc.errno,))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
