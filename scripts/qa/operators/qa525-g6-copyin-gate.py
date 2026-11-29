#!/usr/bin/env python3
"""QA525 G6 COPY-IN gate: install the encrypted backup archive into downloads-v2 (root 0700) for the isolated restore.

Run as root on glmdch:
  sudo python3 -I qa525-g6-copyin-gate.py --archive-name N --archive-sha256 H --archive-size B
Reads ONLY the pinned archive from the COPY-OUT staging dir (/var/lib/pmgm-qa525-g6-copyout, root 0755; the file
is soporte:0600 and was proven byte-identical to the Drive copy).  Never opens key-v2 / repo-v2 / state-v2 contents,
no network, Docker, restic or systemd, never prints secrets.

Design (same fd discipline as COPY-OUT v2): downloads-v2 is created by this run with mkdir (fails if it exists) under
the root-owned 0700 state root; the file is created with openat(O_CREAT|O_EXCL|O_NOFOLLOW, 0600) root:root relative to
the directory FD; every check uses the same descriptors; the source is hashed before and after through ONE descriptor
(soporte could still write to that inode, so both hashes and the identity must hold).  On ANY failure after creation
nothing is deleted or renamed: the partial stays and the gate prints STOP.  The staging dir is NOT touched.
"""
import hashlib
import os
import re
import shutil
import stat
import sys

STATE_ROOT = "/var/lib/pmgm-qa525-g6-v2"
DOWNLOADS = "downloads-v2"
STAGING = "/var/lib/pmgm-qa525-g6-copyout"
SRC_USER = "soporte"
NAME = re.compile(r"centenario-qa-g6-v2-CIFRADO-[0-9]{8}T[0-9]{6}Z\.tar\.gz\Z")
HEX64 = re.compile(r"[a-f0-9]{64}\Z")
MAX_BYTES = 64 * 1024 * 1024
BLOCK = 1 << 20


class Stop(Exception):
    pass


def parse(argv):
    names = {"--archive-name": NAME, "--archive-sha256": HEX64, "--archive-size": re.compile(r"[1-9][0-9]{0,9}\Z")}
    if len(argv) != 6:
        raise Stop("G6CI_USAGE")
    opts = {}
    for flag, value in zip(argv[0::2], argv[1::2]):
        if flag not in names or flag[2:] in opts or names[flag].fullmatch(value) is None:
            raise Stop("G6CI_USAGE")
        opts[flag[2:]] = value
    opts["archive-size"] = int(opts["archive-size"])
    if opts["archive-size"] > MAX_BYTES:
        raise Stop("G6CI_USAGE")
    return opts


def _dir(path, mode, uid=0):
    try:
        info = os.lstat(path)
    except OSError:
        raise Stop("G6CI_MISSING") from None
    if not stat.S_ISDIR(info.st_mode) or info.st_uid != uid or stat.S_IMODE(info.st_mode) != mode:
        raise Stop("G6CI_META_MISMATCH")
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


def run(opts, out, state_root=STATE_ROOT, staging=STAGING, src_uid=None, euid=None):
    if (os.geteuid() if euid is None else euid) != 0:
        raise Stop("G6CI_NOT_ROOT")
    if src_uid is None:
        import pwd
        try:
            src_uid = pwd.getpwnam(SRC_USER).pw_uid
        except KeyError:
            raise Stop("G6CI_NO_USER") from None
    if src_uid == 0:
        raise Stop("G6CI_NO_USER")
    name, pin, size = opts["archive-name"], opts["archive-sha256"], opts["archive-size"]
    _dir(state_root, 0o700)
    _dir(staging, 0o755)
    dest_dir = os.path.join(state_root, DOWNLOADS)
    try:
        os.lstat(dest_dir)
        raise Stop("G6CI_DEST_DIR_EXISTS")
    except FileNotFoundError:
        pass
    free = shutil.disk_usage(state_root).free
    out("G6CI_FREE_BYTES=%d" % free)
    if free < 3 * size:
        raise Stop("G6CI_SPACE")
    out("G6CI_PRECHECK=OK")

    sfd = os.open(os.path.join(staging, name), os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    try:
        before = os.fstat(sfd)
        if (not stat.S_ISREG(before.st_mode) or before.st_uid != src_uid or stat.S_IMODE(before.st_mode) != 0o600
                or before.st_nlink != 1 or before.st_size != size):
            raise Stop("G6CI_SRC_META_MISMATCH")
        out("G6CI_SRC_META=uid%d:0600:nlink1:size%d dev:ino=%d:%d" % (before.st_uid, before.st_size, before.st_dev,
                                                                       before.st_ino))
        if _hash_fd(sfd) != pin:
            raise Stop("G6CI_SRC_HASH_BEFORE")
        out("G6CI_SRC_SHA256_BEFORE=OK")

        os.mkdir(dest_dir, 0o700)
        kfd = os.open(dest_dir, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC)
        try:
            os.fchown(kfd, 0, 0)
            os.fchmod(kfd, 0o700)
            kinfo = os.fstat(kfd)
            if kinfo.st_uid != 0 or stat.S_IMODE(kinfo.st_mode) != 0o700:
                raise Stop("G6CI_DEST_DIR_META")
            out("G6CI_DEST_DIR=%s root:0700 dev:ino=%d:%d" % (dest_dir, kinfo.st_dev, kinfo.st_ino))
            dfd = os.open(name, os.O_RDWR | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600,
                          dir_fd=kfd)
            try:
                os.fchmod(dfd, 0o600)
                os.fchown(dfd, 0, 0)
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
                if copied != size:
                    raise Stop("G6CI_COPY_SIZE")
                out("G6CI_COPIED_BYTES=%d" % copied)
                dinfo = os.fstat(dfd)
                if (not stat.S_ISREG(dinfo.st_mode) or dinfo.st_uid != 0 or dinfo.st_nlink != 1
                        or stat.S_IMODE(dinfo.st_mode) != 0o600 or dinfo.st_size != size):
                    raise Stop("G6CI_DST_META_MISMATCH")
                if _hash_fd(dfd) != pin:
                    raise Stop("G6CI_DST_HASH")
                named = os.stat(name, dir_fd=kfd, follow_symlinks=False)
                final = os.fstat(dfd)
                if ((named.st_dev, named.st_ino) != (final.st_dev, final.st_ino) or named.st_nlink != 1
                        or final.st_nlink != 1):
                    raise Stop("G6CI_DST_NAME_CHANGED")
                out("G6CI_DST_META=root:0600:nlink1:size%d dev:ino=%d:%d" % (size, final.st_dev, final.st_ino))
                out("G6CI_DST_SHA256=OK")
                out("G6CI_DST_NAME_STABLE=OK")
            finally:
                os.close(dfd)
            os.fsync(kfd)
        finally:
            os.close(kfd)
        if _hash_fd(sfd) != pin or _ident(os.fstat(sfd)) != _ident(before):
            raise Stop("G6CI_SRC_CHANGED")
        out("G6CI_SRC_SHA256_AFTER=OK")
        out("G6CI_SRC_UNCHANGED=OK")
    finally:
        os.close(sfd)
    out("G6CI_ARCHIVE_SHA256=%s" % pin)
    out("G6CI_DEST=%s/%s" % (dest_dir, name))
    out("G6CI_COPYIN=PASS")


def main(argv=None, out=None):
    out = out or (lambda line: print(line, flush=True))
    try:
        run(parse(sys.argv[1:] if argv is None else argv), out)
    except Stop as exc:
        out("G6CI_STOP=%s" % exc)
        return 1
    except OSError as exc:
        out("G6CI_STOP=G6CI_OSERROR_%s" % (exc.errno,))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
