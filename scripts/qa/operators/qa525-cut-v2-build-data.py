#!/usr/bin/env python3
"""QA525 cut v2 - repo-side builders for the pinned cut data files.  DRAFT: NOT AUTHORISED, NOT A GO.

  extra    <input.json> <out>   canonical `qa525-cut-extra-v1` bytes (sorted keys, compact, ASCII, trailing LF); re-validated by the
                                 driver's own `load_extra`; prints `BUILD_PASS sha256:<hex>`.
  manifest <stage-dir> <out>    `qa525-cut-install-files-v2` manifest (name, sha256, size) of the nine staged files, validated by the
                                 installer's own `load_manifest`; prints `BUILD_PASS sha256:<hex>`.
Never touches a host: pure functions over local bytes, `out` is created O_EXCL.  Output: `BUILD_PASS ...` or `BUILD_STOP <CODE>`.
"""
import hashlib
import importlib.util
import json
import os
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent


def _load(name, file):
    spec = importlib.util.spec_from_file_location(name, HERE / file)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class Stop(Exception):
    pass


def canonical_extra(src_bytes):
    drv = _load("cut_drv_for_build", "qa525-manual-cut-e5c40d3a-v2.py")
    try:
        obj = json.loads(src_bytes.decode("ascii"))
    except (UnicodeError, ValueError):
        raise Stop("BUILD_INPUT_INVALID") from None
    raw = json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("ascii") + b"\n"
    try:
        drv.load_extra(raw, hashlib.sha256(raw).hexdigest())
    except Exception:  # noqa: BLE001 - the driver's fixed Stop code is not echoed with host text
        raise Stop("BUILD_EXTRA_REJECTED_BY_DRIVER") from None
    return raw


def manifest_bytes(stage):
    inst = _load("cut_inst_for_build", "qa525-cut-v2-install-files.py")
    files = []
    for name in sorted(inst.DEST):
        p = os.path.join(stage, name)
        try:
            st = os.lstat(p)
            if not os.path.isfile(p) or os.path.islink(p) or st.st_size > inst.MAX:
                raise Stop("BUILD_STAGE_FILE_UNSAFE")
            data = pathlib.Path(p).read_bytes()
        except OSError:
            raise Stop("BUILD_STAGE_FILE_MISSING") from None
        files.append({"name": name, "sha256": hashlib.sha256(data).hexdigest(), "size": len(data)})
    raw = json.dumps({"schema": inst.SCHEMA, "files": files}, sort_keys=True).encode("ascii")
    return raw


def write_new(path, raw):
    try:
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
    except OSError:
        raise Stop("BUILD_OUT_EXISTS_OR_UNWRITABLE") from None
    try:
        os.write(fd, raw)
        os.fsync(fd)
    finally:
        os.close(fd)


def main(argv=None):
    a = sys.argv[1:] if argv is None else argv
    try:
        if len(a) != 3 or a[0] not in ("extra", "manifest"):
            raise Stop("BUILD_ARGS_INVALID")
        if a[0] == "extra":
            try:
                src = pathlib.Path(a[1]).read_bytes()
            except OSError:
                raise Stop("BUILD_INPUT_UNREADABLE") from None
            raw = canonical_extra(src)
        else:
            raw = manifest_bytes(a[1])
        write_new(a[2], raw)
        sys.stdout.write("BUILD_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest())
        return 0
    except Stop as exc:
        sys.stdout.write("BUILD_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("BUILD_STOP BUILD_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
