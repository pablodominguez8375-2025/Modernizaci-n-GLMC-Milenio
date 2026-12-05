#!/usr/bin/env python3
"""QA525 auto-web ENTRYPOINT for the systemd timer (#1010 Fase A).  INACTIVE: the unit/timer are installed disabled.

    qa525-autoweb-tick.py --tick --config-sha256 <64hex>

One oneshot tick: reads the root config (0600, hash given by the unit file), builds the real host adapter and runs
`qa525-autoweb-engine.tick` once.  stdout = one closed line `QA525_AUTOWEB=<outcome> <code>`; the full receipt goes to
the store.  No argument selects code: every sibling module is loaded from this directory and must match the sha256
pinned in the config.  Components still owned by ChatGPT (#1010 7430815091: policy verifier, fetch+attestation,
identity/Silo measurement) are REQUIRED by name; while absent the tick is `STOP AUTOWEB_COMPONENT_MISSING`.
"""
import fcntl
import hashlib
import importlib.util
import json
import os
import re
import stat
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
HEX64 = re.compile(r"[0-9a-f]{64}\Z")
STATE_DIR = "/var/lib/pmgm-qa525-autoweb"
CONFIG = "/etc/pmgm/qa525-autoweb.json"
OUT = "QA525_AUTOWEB"
MODULES = ("qa525-autoweb-engine.py", "qa525-autoweb-host.py", "qa525-vnext-release-envelope.py",
           "qa525-vnext-release-classifier.py")
CHATGPT_MODULES = ("qa525-vnext-autoweb-policy-verify.py", "qa525-autoweb-fetch.py", "qa525-autoweb-identity.py")
CONFIG_FIELDS = frozenset({"schema", "layout", "policy_fields", "lock_paths", "module_sha256"})


class Stop(Exception):
    pass


def _read_root(path, max_bytes, uid=0, deny=0o077):
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    try:
        st = os.fstat(fd)
        if not stat.S_ISREG(st.st_mode) or st.st_uid != uid or st.st_mode & deny or st.st_size > max_bytes:
            raise Stop("AUTOWEB_FILE_UNSAFE")
        return os.pread(fd, st.st_size, 0)
    finally:
        os.close(fd)


def _load_pinned(name, sha256):
    path = os.path.join(HERE, name)
    data = _read_root(path, 1 << 20, os.stat(path).st_uid, 0o022) if os.path.exists(path) else None  # code: 0644
    if data is None:
        raise Stop("AUTOWEB_COMPONENT_MISSING")
    if hashlib.sha256(data).hexdigest() != sha256:
        raise Stop("AUTOWEB_COMPONENT_HASH_MISMATCH")
    spec = importlib.util.spec_from_file_location("awt_" + name[:-3].replace("-", "_"), path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class Store:
    """State, intents, phase marks and receipts under a root 0700 dir.  Writes are whole-file, fsynced and atomic
    (tmp O_EXCL + rename + dir fsync); intents are O_EXCL (a release slot is spent exactly once)."""

    def __init__(self, root, uid=0, clock=time.time):
        self.root, self.uid, self.clock = root, uid, clock
        st = os.lstat(root)
        if not stat.S_ISDIR(st.st_mode) or st.st_uid != uid or stat.S_IMODE(st.st_mode) != 0o700:
            raise Stop("AUTOWEB_STORE_UNSAFE")

    def _write(self, name, data, exclusive=False):
        path = os.path.join(self.root, name)
        tmp = path + (".new" if not exclusive else "")
        flags = os.O_WRONLY | os.O_CREAT | os.O_NOFOLLOW | os.O_CLOEXEC | (os.O_EXCL if exclusive else os.O_TRUNC)
        fd = os.open(tmp, flags, 0o600)  # a stale `.new` of a crashed tick is overwritten, never renamed half-written
        try:
            os.fchmod(fd, 0o600)  # a pre-existing `.new` keeps its old mode otherwise
            view = memoryview(data)
            while view:
                n = os.write(fd, view)
                if n <= 0:
                    raise Stop("AUTOWEB_STORE_WRITE_NO_PROGRESS")
                view = view[n:]
            os.fsync(fd)
        finally:
            os.close(fd)
        if not exclusive:
            os.rename(tmp, path)
        dfd = os.open(self.root, os.O_RDONLY | os.O_DIRECTORY | os.O_CLOEXEC)
        try:
            os.fsync(dfd)
        finally:
            os.close(dfd)

    def _doc(self):
        path = os.path.join(self.root, "state.json")
        if not os.path.lexists(path):
            return {"state": "IDLE", "last_applied_sequence": None}
        try:
            doc = json.loads(_read_root(path, 4096, self.uid).decode("ascii"))
        except (Stop, OSError, ValueError, UnicodeError):
            doc = None
        if type(doc) is not dict or doc.get("state") not in ("IDLE", "BLOCKED"):
            return {"state": "BLOCKED", "last_applied_sequence": None}  # unreadable state is never IDLE
        return doc

    def state(self):
        return self._doc()["state"]

    def last_applied_sequence(self):
        return self._doc()["last_applied_sequence"]

    def write_intent(self, release_id, sequence):
        if not re.fullmatch(r"sha256:[0-9a-f]{64}", release_id or ""):
            raise Stop("AUTOWEB_INTENT_INVALID")
        body = {"release_id": release_id, "sequence": sequence, "at": int(self.clock())}
        self._write("intent-%s.json" % release_id[7:], json.dumps(body, sort_keys=True).encode("ascii"), True)
        doc = dict(self._doc(), state="BLOCKED", last_applied_sequence=sequence, phase="APPLYING")
        self._write("state.json", json.dumps(doc, sort_keys=True).encode("ascii"))  # a crash from here is sticky

    def mark(self, phase):
        doc = dict(self._doc(), phase=phase)
        self._write("state.json", json.dumps(doc, sort_keys=True).encode("ascii"))

    def finish(self, state, receipt):
        doc = dict(self._doc(), state=state, phase=None, last_code=receipt.get("code"))
        self._write("receipt-%d.json" % int(self.clock() * 1000), json.dumps(receipt, sort_keys=True).encode("ascii"),
                    True)
        self._write("state.json", json.dumps(doc, sort_keys=True).encode("ascii"))


class Locks:
    """The legacy five locks (shared with every manual/automatic writer) held LOCK_EX|LOCK_NB for the whole tick."""

    def __init__(self, paths, busy):
        self.paths, self.busy, self.fds = tuple(paths), busy, []

    def __enter__(self):
        try:
            for p in self.paths:
                fd = os.open(p, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
                self.fds.append(fd)
                fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            self.__exit__()
            raise self.busy() from None
        except OSError:
            self.__exit__()
            raise Stop("AUTOWEB_LOCK_MISSING") from None
        return self

    def __exit__(self, *a):
        for fd in self.fds:
            os.close(fd)
        self.fds = []
        return False


def main(argv=None, deps=None):
    d = deps or {}
    a = sys.argv[1:] if argv is None else argv
    try:
        if len(a) != 3 or a[0] != "--tick" or a[1] != "--config-sha256" or not HEX64.fullmatch(a[2]):
            raise Stop("AUTOWEB_ARGS_INVALID")
        raw = d.get("config_raw") or _read_root(d.get("config_path", CONFIG), 65536)
        if hashlib.sha256(raw).hexdigest() != a[2]:
            raise Stop("AUTOWEB_CONFIG_HASH_MISMATCH")
        cfg = json.loads(raw.decode("ascii"))
        if type(cfg) is not dict or set(cfg) != CONFIG_FIELDS or cfg["schema"] != "pmgm-qa525-autoweb-config-v1":
            raise Stop("AUTOWEB_CONFIG_INVALID")
        load = d.get("load_pinned", _load_pinned)
        mods = {n: load(n, cfg["module_sha256"].get(n, "")) for n in MODULES + CHATGPT_MODULES}
        host_mod, engine = mods["qa525-autoweb-host.py"], mods["qa525-autoweb-engine.py"]
        policy_mod, fetch_mod, ident = (mods[n] for n in CHATGPT_MODULES)
        host = host_mod.Host(
            layout=cfg["layout"], pins={"policy_fields": tuple(cfg["policy_fields"])},
            store=d.get("store") or Store(d.get("state_dir", STATE_DIR)),
            plane_factory=lambda: Locks(cfg["lock_paths"], host_mod.LockBusy),
            policy_loader=policy_mod.load_verified, fetcher=fetch_mod.fetch, measure_identity=ident.measure,
            runner=d.get("runner") or _run, http=d.get("http") or _http, read_file=d.get("read_file") or _read_any,
            write_override=d.get("write_override") or _override_writer(d.get("state_dir", STATE_DIR),
                                                                        cfg["layout"]),
            clock=time.monotonic, sleep=time.sleep)
        import datetime as dt
        out = engine.tick(host, dt.datetime.now(dt.timezone.utc),
                          envelope_module=mods["qa525-vnext-release-envelope.py"],
                          classifier_module=mods["qa525-vnext-release-classifier.py"])
        sys.stdout.write("%s=%s %s\n" % (OUT, out["outcome"], out["code"]))
        return 0 if out["outcome"] in ("auto-web", "no-op", "manual") else 1
    except Exception as exc:  # noqa: BLE001 - closed codes only
        code = str(exc) if isinstance(exc, Stop) else "AUTOWEB_UNEXPECTED"
        sys.stdout.write("%s=STOP %s\n" % (OUT, code))
        return 1


def _run(argv, timeout):
    import subprocess
    proc = subprocess.run(tuple(argv), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, shell=False, timeout=timeout,
                          check=False, env={"PATH": "/usr/sbin:/usr/bin:/sbin:/bin", "LC_ALL": "C"})
    return proc.returncode, proc.stdout[:1 << 20]


def _http(ip, port, path):
    import http.client
    import ipaddress
    ipaddress.IPv4Address(ip)
    conn = http.client.HTTPConnection(ip, port, timeout=5)
    try:
        conn.request("GET", path, headers={"Connection": "close"})
        resp = conn.getresponse()
        return resp.status, resp.read(1 << 16)
    finally:
        conn.close()


def _read_any(path):
    return _read_root(path, 1 << 20, 0, 0o022)  # compose inputs: root, not group/other writable


def _override_writer(state_dir, layout):
    def write(service, image):
        if service != "web" or not re.fullmatch(r"sha256:[0-9a-f]{64}", image or ""):
            raise Stop("AUTOWEB_OVERRIDE_INVALID")
        path = os.path.join(state_dir, "override-web.yml")
        body = ("services:\n  %s:\n    image: %s\n" % (layout["services"]["web"], image)).encode("ascii")
        fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        try:
            os.write(fd, body)
            os.fsync(fd)
        finally:
            os.close(fd)
        return path
    return write


if __name__ == "__main__":
    sys.exit(main())
