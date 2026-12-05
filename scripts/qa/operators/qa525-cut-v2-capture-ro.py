#!/usr/bin/env python3
"""QA525 cut v2 - READ-ONLY host layout capture (gate P3-c).  DRAFT: NOT AUTHORISED, NOT A GO.

Reads docker labels/inspect of the CURRENT api and web containers, hashes the compose files they were started from and
writes ONE canonical record (schema qa525-cut-host-layout-v2) with O_EXCL, root 0600.  Nothing is inferred: values come from
docker's own compose labels plus explicit, regex-checked command-line arguments that the Sponsor's literal text names.
Closed output: `CAPTURE_PASS sha256:<hex>` or `CAPTURE_STOP <CODE>`.  No network, no compose up/down, no secret read
(env-file CONTENT is never opened), no writes other than the single output file.
"""
import hashlib
import json
import os
import re
import stat
import subprocess
import sys

DOCKER = "/usr/bin/docker"
ENV = {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"}
SCHEMA = "qa525-cut-host-layout-v2"
NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,62}\Z")
ABS = re.compile(r"/[A-Za-z0-9._/-]{1,200}\Z")
CID = re.compile(r"[0-9a-f]{64}\Z")
URL = re.compile(r"https://[a-z0-9.-]{1,120}/[A-Za-z0-9._/-]{1,80}\Z")
LABELS = ("com.docker.compose.project", "com.docker.compose.service", "com.docker.compose.project.working_dir",
          "com.docker.compose.project.config_files", "com.docker.compose.project.environment_file")
OPTIONS = ("project", "api-service", "web-service", "network", "api-port", "web-port", "public-version-url",
           "override-dir", "out")


class Stop(Exception):
    pass


def _run(argv):
    proc = subprocess.run(tuple(argv), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=ENV, shell=False,
                          timeout=60, check=False)
    return proc.returncode, proc.stdout[:1 << 20]


def parse(argv):
    """Exactly `--name value` pairs in the fixed OPTIONS order; nothing else."""
    if len(argv) != 2 * len(OPTIONS):
        raise Stop("CAPTURE_ARGS_INVALID")
    vals = {}
    for i, name in enumerate(OPTIONS):
        if argv[2 * i] != "--" + name:
            raise Stop("CAPTURE_ARGS_INVALID")
        vals[name] = argv[2 * i + 1]
    ok = (NAME.fullmatch(vals["project"]) and NAME.fullmatch(vals["api-service"]) and NAME.fullmatch(vals["web-service"])
          and NAME.fullmatch(vals["network"]) and URL.fullmatch(vals["public-version-url"])
          and ABS.fullmatch(vals["override-dir"]) and ABS.fullmatch(vals["out"])
          and all(vals[k].isdigit() and 1 <= int(vals[k]) <= 65535 for k in ("api-port", "web-port"))
          and ".." not in vals["out"].split("/") and "//" not in vals["out"])
    if not ok:
        raise Stop("CAPTURE_ARGS_INVALID")
    return vals


def _inspect(run, project, service, network):
    rc, out = run((DOCKER, "ps", "-q", "--no-trunc", "--filter", "label=com.docker.compose.project=" + project,
                   "--filter", "label=com.docker.compose.service=" + service))
    ids = out.decode("ascii", "replace").split()
    if rc != 0 or len(ids) != 1 or not CID.fullmatch(ids[0]):
        raise Stop("CAPTURE_CONTAINER_AMBIGUOUS")
    fmt = "{{json .Config.Labels}}|{{json .State.Running}}|{{json .NetworkSettings.Networks}}"
    rc, out = run((DOCKER, "inspect", "--format", fmt, ids[0]))
    try:
        labels_s, running_s, nets_s = out.decode("ascii").strip().split("|")
        labels, running, nets = json.loads(labels_s), json.loads(running_s), json.loads(nets_s)
    except (UnicodeError, ValueError):
        raise Stop("CAPTURE_INSPECT_INVALID") from None
    if rc != 0 or running is not True or type(labels) is not dict or type(nets) is not dict or network not in nets:
        raise Stop("CAPTURE_INSPECT_INVALID")
    if labels.get("com.docker.compose.project") != project or labels.get("com.docker.compose.service") != service:
        raise Stop("CAPTURE_LABEL_MISMATCH")
    return {k: labels.get(k) for k in LABELS}


def _sha_file(path):
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK | os.O_CLOEXEC)
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_uid != 0 or st.st_mode & 0o022 or st.st_size > (1 << 20):
            raise Stop("CAPTURE_FILE_UNSAFE")
        data = b""
        while len(data) < st.st_size:
            chunk = os.read(fd, st.st_size - len(data))
            if not chunk:
                break
            data += chunk
        if len(data) != st.st_size or os.read(fd, 1):
            raise Stop("CAPTURE_FILE_UNSAFE")
        return hashlib.sha256(data).hexdigest()
    except OSError:
        raise Stop("CAPTURE_FILE_UNREADABLE") from None
    finally:
        os.close(fd)


def capture(vals, run=_run, sha_file=_sha_file, exists=os.path.lexists):
    api = _inspect(run, vals["project"], vals["api-service"], vals["network"])
    web = _inspect(run, vals["project"], vals["web-service"], vals["network"])
    # api and web must come from the SAME compose project, directory and env-file.  Their config_files lists MAY differ
    # (each service carries its own image overrides; ChatGPT #1095 7366819318, option C): each list is validated and
    # hashed on its own and recorded per service; the driver uses the list of the service it recreates.
    for key in (LABELS[0], LABELS[2], LABELS[4]):
        if api[key] != web[key]:
            raise Stop("CAPTURE_API_WEB_DISAGREE")
    for key in (LABELS[0], LABELS[2]):
        if type(api[key]) is not str or not api[key]:
            raise Stop("CAPTURE_LABEL_VALUE_INVALID")
    env_file = api["com.docker.compose.project.environment_file"]
    pdir = api["com.docker.compose.project.working_dir"]
    by_service = {}
    for name, lab in (("api", api), ("web", web)):
        raw_files = lab["com.docker.compose.project.config_files"]
        if type(raw_files) is not str or not raw_files:
            raise Stop("CAPTURE_LABEL_VALUE_INVALID")
        files = raw_files.split(",")
        if not 1 <= len(files) <= 8 or any(not ABS.fullmatch(f) for f in files) or len(set(files)) != len(files):
            raise Stop("CAPTURE_LABEL_VALUE_INVALID")
        by_service[name] = files
    if (not ABS.fullmatch(pdir) or (env_file not in (None, "") and not ABS.fullmatch(env_file))):
        raise Stop("CAPTURE_LABEL_VALUE_INVALID")
    if env_file not in (None, ""):
        if not exists(env_file):  # existence only: the content is a secret and is NEVER read
            raise Stop("CAPTURE_ENV_FILE_MISSING")
    hashed = {}
    for name in ("api", "web"):
        hashed[name] = [{"path": f, "sha256": sha_file(f)} for f in by_service[name]]
    layout = {"schema": SCHEMA, "project": vals["project"], "project_dir": pdir,
              "config_files_by_service": hashed,
              "env_file": env_file or None, "services": {"api": vals["api-service"], "web": vals["web-service"]},
              "network": vals["network"], "ports": {"api": int(vals["api-port"]), "web": int(vals["web-port"])},
              "public_version_url": vals["public-version-url"], "override_dir": vals["override-dir"]}
    return (json.dumps(layout, sort_keys=True, separators=(",", ":"), ensure_ascii=True) + "\n").encode("ascii")


def write_exclusive(path, raw):
    try:
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
    except OSError:
        raise Stop("CAPTURE_OUT_EXISTS_OR_UNWRITABLE") from None
    try:
        os.write(fd, raw)
        os.fsync(fd)
    finally:
        os.close(fd)


def main(argv=None, deps=None):
    d = deps or {}
    try:
        if os.geteuid() != d.get("euid", 0) and not d.get("allow_nonroot"):
            raise Stop("CAPTURE_ROOT_REQUIRED")
        vals = parse(sys.argv[1:] if argv is None else argv)
        raw = capture(vals, d.get("run", _run), d.get("sha_file", _sha_file), d.get("exists", os.path.lexists))
        write_exclusive(vals["out"], raw)
        sys.stdout.write("CAPTURE_PASS sha256:%s\n" % hashlib.sha256(raw).hexdigest())
        return 0
    except Stop as exc:
        sys.stdout.write("CAPTURE_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001 - never a traceback, path or host text
        sys.stdout.write("CAPTURE_STOP CAPTURE_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
