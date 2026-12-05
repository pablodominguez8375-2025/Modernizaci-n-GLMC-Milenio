#!/usr/bin/env python3
"""QA525 cut v2 - READ-ONLY qa-state capture (gate P3-b2).  DRAFT: NOT AUTHORISED, NOT A GO.

Second canonical output next to the host-layout capture (ChatGPT #1095 7329769914, point 3).  Records ONLY booleans, fingerprints and hashes:
  * the 10 pinned destination paths: exist? parent safe (root-owned directory, no group/other write)?
  * base dir listing and lib dir listing with sha256 of each regular file (the exact sets D3c requires),
  * API container InitialLoad__* / Authentication__Authority settings as presence/validity booleans; Master subject/issuer and the external approval
    digest only as sha256 fingerprints; ReceiptSecret only as {present, valid_form}; NEVER a value.
Caveat stated plainly: `docker inspect` returns the whole container environment to this process; values are parsed in memory, reduced to the fields above
and discarded; nothing else is printed or stored.  Not captured here (needs credentials/other sources): Keycloak accessTokenLifespan and KEY_EPOCH.
Output: one file O_EXCL root 0600, `STATE_PASS sha256:<hex>` or `STATE_STOP <CODE>`.  No network, no compose, no writes other than the output.
"""
import base64
import hashlib
import json
import os
import re
import stat
import subprocess
import sys

DOCKER = "/usr/bin/docker"
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
SCHEMA = "qa525-cut-state-capture-v1"
DEST = ["/root/qa525-schema-cut-plan.json", "/root/qa525-schema-cut-plan.json.pins", "/root/qa525-schema-cut-plan.json.extra",
        "/root/.qa525-cut-grants.sh", "/root/.qa525-cut-postgate.sql", "/root/.qa525-cut-migrator.env", "/root/.qa525-cut-grants.env",
        "/root/qa525-cut-host-layout.json", "/root/qa525-cut-uat-spec.json", "/root/.qa525-uat-credential"]
BASE = "/opt/centenario/qa525-manual-cut-e5c40d3a"
NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,62}\Z")
ABS = re.compile(r"/[A-Za-z0-9._/-]{1,200}\Z")
HEX64 = re.compile(r"[0-9a-f]{64}\Z")


class Stop(Exception):
    pass


def _run(argv):
    p = subprocess.run(tuple(argv), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=ENV, shell=False, timeout=60, check=False)
    return p.returncode, p.stdout[:1 << 20]


def _fp(value):
    return hashlib.sha256(value.encode("utf-8")).hexdigest()


def api_settings(run, project, service):
    rc, out = run((DOCKER, "ps", "-q", "--no-trunc", "--filter", "label=com.docker.compose.project=" + project,
                   "--filter", "label=com.docker.compose.service=" + service))
    ids = out.decode("ascii", "replace").split()
    if rc != 0 or len(ids) != 1 or not re.fullmatch(r"[0-9a-f]{64}", ids[0]):
        raise Stop("STATE_CONTAINER_AMBIGUOUS")
    rc, out = run((DOCKER, "inspect", "--format", "{{json .Config.Env}}", ids[0]))
    try:
        env = json.loads(out.decode("utf-8"))
    except (UnicodeError, ValueError):
        raise Stop("STATE_INSPECT_INVALID") from None
    if rc != 0 or type(env) is not list:
        raise Stop("STATE_INSPECT_INVALID")
    kv = {}
    for item in env:
        if type(item) is str and "=" in item:
            k, v = item.split("=", 1)
            if k.startswith("InitialLoad__") or k == "Authentication__Authority":
                kv[k] = v
    env = None  # drop the full environment immediately
    secret = kv.get("InitialLoad__ReceiptSecret")
    valid_secret = False
    if secret:
        try:
            valid_secret = len(base64.b64decode(secret, validate=True)) >= 32
        except ValueError:
            valid_secret = False
    digest = kv.get("InitialLoad__ExternalApprovalDigest")
    flag = kv.get("InitialLoad__ApplyEnabled")
    res = {"apply_enabled": "true" if flag == "true" else ("false" if flag is not None else "absent"),
           "receipt_secret": {"present": bool(secret), "valid_form": valid_secret},
           "external_approval_digest": {"present": bool(digest), "valid_hex64": bool(digest and HEX64.fullmatch(digest)),
                                        "sha256": _fp(digest) if digest else None},
           "master_subject_sha256": _fp(kv["InitialLoad__MasterSubject"]) if kv.get("InitialLoad__MasterSubject") else None,
           "master_issuer_sha256": _fp(kv["InitialLoad__MasterIssuer"]) if kv.get("InitialLoad__MasterIssuer") else None,
           "authority_matches_master_issuer": bool(kv.get("Authentication__Authority") and
                                                   kv.get("Authentication__Authority") == kv.get("InitialLoad__MasterIssuer"))}
    kv = None
    return res


def path_state(path, lstat=os.lstat, uid=0):
    exists = True
    try:
        os.lstat(path) if lstat is os.lstat else lstat(path)
    except FileNotFoundError:
        exists = False
    except OSError:
        raise Stop("STATE_PATH_UNREADABLE") from None
    try:
        pst = lstat(os.path.dirname(path))
    except OSError:
        raise Stop("STATE_PATH_UNREADABLE") from None
    safe = stat.S_ISDIR(pst.st_mode) and pst.st_uid == uid and not pst.st_mode & 0o022
    return {"path": path, "exists": exists, "parent_safe": bool(safe)}


def listing(directory, uid=0):
    try:
        names = sorted(os.listdir(directory))
        out = []
        for n in names:
            p = os.path.join(directory, n)
            st = os.lstat(p)
            if stat.S_ISREG(st.st_mode) and st.st_uid == uid and st.st_size <= (1 << 23):
                with open(p, "rb") as f:
                    out.append({"name": n, "kind": "file", "sha256": hashlib.sha256(f.read()).hexdigest(), "size": st.st_size})
            else:
                out.append({"name": n, "kind": "dir" if stat.S_ISDIR(st.st_mode) else "other", "sha256": None, "size": None})
        return out
    except OSError:
        raise Stop("STATE_LISTING_UNREADABLE") from None


def capture(project, service, run=_run, base=BASE, dests=DEST, uid=0):
    rec = {"schema": SCHEMA, "paths": [path_state(p, os.lstat, uid) for p in dests], "base": listing(base, uid),
           "lib": listing(os.path.join(base, "lib"), uid), "api": api_settings(run, project, service),
           "not_captured": ["keycloak_access_token_lifespan", "g6_key_epoch"]}
    return (json.dumps(rec, sort_keys=True, separators=(",", ":"), ensure_ascii=True) + "\n").encode("ascii")


def write_exclusive(path, raw):
    try:
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
    except OSError:
        raise Stop("STATE_OUT_EXISTS_OR_UNWRITABLE") from None
    try:
        os.write(fd, raw)
        os.fsync(fd)
    finally:
        os.close(fd)


def main(argv=None, deps=None):
    a = sys.argv[1:] if argv is None else argv
    d = deps or {}
    try:
        if os.geteuid() != 0 and not d.get("allow_nonroot"):
            raise Stop("STATE_ROOT_REQUIRED")
        if len(a) != 6 or a[0] != "--project" or a[2] != "--api-service" or a[4] != "--out" or not NAME.fullmatch(a[1]) \
                or not NAME.fullmatch(a[3]) or not ABS.fullmatch(a[5]) or ".." in a[5].split("/"):
            raise Stop("STATE_ARGS_INVALID")
        raw = capture(a[1], a[3], d.get("run", _run), d.get("base", BASE), d.get("dests", DEST), d.get("uid", 0))
        write_exclusive(a[5], raw)
        sys.stdout.write("STATE_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest())
        return 0
    except Stop as exc:
        sys.stdout.write("STATE_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("STATE_STOP STATE_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
