#!/usr/bin/env python3
"""QA525 cut v2: READ-ONLY computation of the operation hash that the cut GO must bind (run as root on glmdch).

It writes nothing, takes no lock, spends no marker, needs no GO and never prints file contents.  It reads the SAME
inputs, in the SAME order and through the SAME driver functions, as `--cut` does before it checks the GO
(pins -> plan -> grants -> gate SQL -> derive -> extra), and prints the hashes that the Sponsor needs to build the GO
off-host and to write the cut authorization.  The driver is read from its pinned path and must match the pinned sha256.
Usage (via the hash-verified wrapper): <this script> DRIVER_PATH DRIVER_SHA256 --pins-sha256 HEX64
"""
import hashlib
import os
import re
import sys

HEX64 = re.compile(r"[0-9a-f]{64}\Z")
DRIVER_DIR = "/opt/centenario/qa525-manual-cut-e5c40d3a/"
DRIVER_PATHS = (DRIVER_DIR + "qa525-manual-cut-e5c40d3a-v2.py", DRIVER_DIR + "qa525-manual-cut-e5c40d3a-v3.py")
DRIVER_PATH = DRIVER_PATHS[0]  # kept for callers that pin the first installed driver
MAX_DRIVER = 262144


class Stop(Exception):
    pass


def load_driver(path, sha):
    """Read the driver through one fd, require the pinned hash, execute its definitions WITHOUT running main()."""
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    try:
        data = os.read(fd, MAX_DRIVER + 1)
    finally:
        os.close(fd)
    if len(data) > MAX_DRIVER or hashlib.sha256(data).hexdigest() != sha:
        raise Stop("OPSHA_DRIVER_HASH_MISMATCH")
    ns = {"__file__": path, "__name__": "qa525_cut_driver_lib"}
    exec(compile(data, path, "exec"), ns)
    return ns


def compute(ns, pins_sha256, uid=0, now=None, rf=None, paths=None):
    import json
    import time
    rf = rf or ns["_read_root_file"]
    p = {"pins": ns["CUT_PLAN_PATH"] + ".pins", "plan": ns["CUT_PLAN_PATH"], "grants": ns["CUT_GRANTS_SCRIPT_PATH"],
         "gate": ns["CUT_GATE_SQL_PATH"], "extra": ns["CUT_EXTRA_PATH"], "lib_dir": ns["G6_LIB_DIR"]}
    p.update(paths or {})
    mods = ns["load_libs"](p["lib_dir"])
    pins_raw = rf(p["pins"], uid, 4096)
    if hashlib.sha256(pins_raw).hexdigest() != pins_sha256:
        raise Stop("OPSHA_PINS_HASH_MISMATCH")
    pins = json.loads(pins_raw.decode("ascii"))
    plan_raw = rf(p["plan"], uid, 65536)
    grant = rf(p["grants"], uid, ns["MAX_OUT"])
    gate = rf(p["gate"], uid, ns["MAX_OUT"])
    now = int(time.time()) if now is None else now
    spec, params = ns["derive_cut"](mods, plan_raw, pins, grant, gate, now, uid)
    extra_raw = rf(p["extra"], uid, 16384)
    extra_sha = hashlib.sha256(extra_raw).hexdigest()
    ns["load_extra"](extra_raw, extra_sha)  # same canonical-form validation as --cut
    _, op_sha = ns["cut_operation"](spec, params, pins["plan_sha256"], extra_sha)
    return {"DRIVER_SHA256": None, "EXTRA_SHA256": extra_sha, "OP_SHA256": op_sha, "PINS_SHA256": pins_sha256,
            "PLAN_SHA256": pins["plan_sha256"]}


def main(argv=None, deps=None):
    d = deps or {}
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) != 4 or argv[2] != "--pins-sha256" or not HEX64.fullmatch(argv[1]) or not HEX64.fullmatch(argv[3]) \
            or argv[0] not in DRIVER_PATHS:
        sys.stdout.write("QA525_CUT_OPSHA=STOP OPSHA_ARGS_INVALID\n")
        return 1
    try:
        uid = d.get("uid", os.geteuid())
        if uid != 0:
            raise Stop("OPSHA_NOT_ROOT")
        ns = d.get("ns") or load_driver(argv[0], argv[1])
        out = compute(ns, argv[3], uid=uid, now=d.get("now"), rf=d.get("rf"), paths=d.get("paths"))
        out["DRIVER_SHA256"] = argv[1]
    except Stop as exc:
        sys.stdout.write("QA525_CUT_OPSHA=STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001 - never a traceback, path or file content
        sys.stdout.write("QA525_CUT_OPSHA=STOP OPSHA_UNEXPECTED\n")
        return 1
    for key in sorted(out):
        sys.stdout.write("OPSHA_%s=%s\n" % (key, out[key]))
    sys.stdout.write("QA525_CUT_OPSHA=PASS\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
