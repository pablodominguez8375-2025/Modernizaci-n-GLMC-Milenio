#!/usr/bin/env python3
"""G6 A0 params regeneration gate (QA525).  Runs as root on the host, ONE attempt.

Why: after a successful `--g6 review` the pinned driver writes `state-v2/qa525-a0-g6-params-v1.json` exclusively and never
overwrites it.  When a params file from an earlier run still exists the review record is written but the process ends in
`STOP A0_G6_PARAMS_EXISTS`.  After the old params file has been retired (its own gate) this gate produces the params file for
the NEW review WITHOUT repeating the review: it loads the pinned driver by its sha256 and calls ITS OWN
`build_a0_g6_params` / `write_a0_g6_params` with exactly the inputs `main_g6` would have used.

    sudo python3 -I qa525-g6-params-regen-gate.py --mode dry|write --driver-sha256 H --operation-sha256 H
        --authorization-sha256 H --nonce N --archive-name NAME --repo-id H --key-epoch H

`dry` reads and prints, writes nothing.  `write` creates the file exclusively (0600, never overwritten) and re-loads it.
Closed output; no key, env or free host text is ever echoed.
"""
import hashlib
import importlib.util
import os
import re
import sys

DRIVER = "/opt/centenario/qa525-manual-cut-e5c40d3a/qa525-manual-cut-e5c40d3a.py"
NJ = "qa525-vnext-go-nonce-journal.py"
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
HEX32 = re.compile(r"[0-9a-f]{32}\Z")
NAME = re.compile(r"centenario-qa-g6-v2-CIFRADO-[0-9]{8}T[0-9]{6}Z\.tar\.gz\Z")


class Stop(Exception):
    pass


def _parse(argv):
    spec = {"--mode": ("dry", "write"), "--driver-sha256": HEX64, "--operation-sha256": HEX64,
            "--authorization-sha256": HEX64, "--nonce": HEX32, "--archive-name": NAME, "--repo-id": HEX64,
            "--key-epoch": HEX32}
    if len(argv) != 2 * len(spec):
        raise Stop("G6PR_USAGE")
    got = {}
    for i in range(0, len(argv), 2):
        k, v = argv[i], argv[i + 1]
        if k not in spec or k in got:
            raise Stop("G6PR_USAGE")
        ok = (v in spec[k]) if isinstance(spec[k], tuple) else (spec[k].fullmatch(v) is not None)
        if not ok:
            raise Stop("G6PR_USAGE")
        got[k] = v
    return got


def _load_driver(path, want_sha):
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    try:
        raw = b""
        while True:
            chunk = os.read(fd, 1 << 20)
            if not chunk:
                break
            raw += chunk
    finally:
        os.close(fd)
    if hashlib.sha256(raw).hexdigest() != want_sha:
        raise Stop("G6PR_DRIVER_SHA_MISMATCH")
    spec = importlib.util.spec_from_file_location("qa525_cut_pinned", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def run(argv, out, deps=None):
    d = deps or {}
    opts = _parse(argv)
    euid = d.get("euid", os.geteuid())
    if euid != 0 and not d.get("allow_non_root"):
        raise Stop("G6PR_NOT_ROOT")
    cut = _load_driver(d.get("driver_path", DRIVER), opts["--driver-sha256"])
    pins = dict(cut.G6_PINS)
    pins[NJ] = cut.LIB_PINS[NJ]
    mods = cut.load_libs(d.get("lib_dir", cut.G6_LIB_DIR), pins)
    uid = d.get("uid", euid)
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
        out("G6PR=STOP %s" % (exc if exc.__class__.__name__ == "Stop" else "G6PR_UNEXPECTED"))
    return 1


if __name__ == "__main__":
    sys.exit(main())
