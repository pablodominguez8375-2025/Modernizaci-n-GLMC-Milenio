#!/usr/bin/env python3
"""QA525 independent root bootstrap: authenticate, stage, issue NON-authorizing receipt.

TRUST BOUNDARY: this file is itself privileged Python. An authorized operator
MUST independently audit/authenticate it and check its pinned SHA-256 from a
trusted root command BEFORE the first Python execution. Passing its own
--trusted-bootstrap-sha256 argument cannot establish that trust on its own.

This command NEVER launches the installer, swaps a launcher, deploys a service,
reads secrets or grants installation approval. It only prepares root-owned,
Sigstore-authenticated source bytes for separately supervised use.
"""
import argparse
from contextlib import contextmanager
import fcntl
import hashlib
import json
import os
from pathlib import Path
import re
import socket
import stat
import subprocess
import sys
import tempfile
import time
import zipfile

REPO = "pablodominguez8375-2025/Modernizacion-GLMC-Centenario"
SIGNER = REPO + "/.github/workflows/qa-silo-rebuild.yml"
STORE = Path("/opt/centenario/qa525-root-source")
LOCK = STORE / "bootstrap.lock"
GH_BINARY = Path("/usr/bin/gh")  # checked exact system binary, never PATH lookup
ADMISSION = Path("/etc/pmgm/qa525-bootstrap-admission.json")
RECOVERY_ADMISSION = Path("/etc/pmgm/qa525-recovery-bootstrap-admission.json")
PENDING_STATE = Path("/opt/centenario/qa525-launcher-replacement")
RECOVERY_STATE = Path("/opt/centenario/qa525-launcher-recovery")
LAUNCHER = Path("/usr/local/sbin/pmgm-qa-update")
SHA40 = re.compile(r"[a-f0-9]{40}\Z")
SHA64 = re.compile(r"[a-f0-9]{64}\Z")
MANIFEST_LINE = re.compile(r"([a-f0-9]{64})  \./([^\n]+)\Z")
BOOTSTRAP_SCRIPT = "scripts/qa/operators/qa525-signed-root-bootstrap-prep.py"
SOURCES = (
    "scripts/qa/operators/qa525-launcher-supervised-root-install.py",
    "scripts/qa/operators/qa525-launcher-signed-preflight.py",
    "scripts/qa/operators/qa525-launcher-upgrade-inspect.py",
    "scripts/qa/operators/qa525-launcher-root-approval.py",
    "scripts/qa/operators/qa525-launcher-replacement-contract.py",
    "scripts/qa/operators/qa525-launcher-pinned-template.py",
    "scripts/qa/operators/qa525-launcher-retained-source-inspect.py",
    "scripts/qa/qa525-stage-current-release.py",
    "scripts/qa/qa525-current-release-gate.py",
    "scripts/qa/qa-agent-readiness.py",
    "scripts/qa/qa-public-release-download.py",
    "scripts/qa/qa-signed-staging.py",
)
MAX_ZIP = 512 * 1024 * 1024
MAX_FILE = 1024 * 1024 * 1024
MAX_TOTAL = 2 * 1024 * 1024 * 1024


class Blocked(Exception):
    pass


def require(ok, code):
    if not ok:
        raise Blocked(code)


def digest_file(path, *, maximum=MAX_ZIP):
    size = 0
    h = hashlib.sha256()
    with path.open("rb") as f:
        while True:
            data = f.read(1024 * 1024)
            if not data:
                break
            size += len(data)
            require(size <= maximum, "SOURCE_TOO_LARGE")
            h.update(data)
    return h.hexdigest()


def root_owned(path, *, directory=False, mode=None):
    path = Path(path)
    require(path.is_absolute(), "UNTRUSTED_BOOTSTRAP_PATH")
    for n, element in enumerate((path, *path.parents)):
        try:
            s = element.lstat()
        except OSError:
            raise Blocked("BOOTSTRAP_ROOT_PATH_MISSING") from None
        require(s.st_uid == 0 and not stat.S_ISLNK(s.st_mode)
                and not s.st_mode & 0o022,
                "BOOTSTRAP_ROOT_PATH_UNTRUSTED")
        require((stat.S_ISDIR(s.st_mode) if directory else
                 (stat.S_ISREG(s.st_mode) and s.st_nlink == 1)) if n == 0
                else stat.S_ISDIR(s.st_mode),
                "BOOTSTRAP_ROOT_PATH_TYPE_INVALID")
        if n == 0 and mode is not None:
            require(stat.S_IMODE(s.st_mode) == mode,
                    "BOOTSTRAP_ROOT_PATH_MODE_INVALID")


def require_recovery_state_provisioned():
    """PRE-window fail-closed gate; never create a journal in root code.

    An independently authorized operator must provision the empty root:root
    0700 directory during pre-window preparation. Existing entries are
    evidence, not disposable staging files.
    """
    try:
        state = RECOVERY_STATE.lstat()
        require(stat.S_ISDIR(state.st_mode)
                and stat.S_IMODE(state.st_mode) == 0o700
                and not stat.S_ISLNK(state.st_mode),
                "ROOT_RECOVERY_STATE_NOT_PROVISIONED")
        root_owned(RECOVERY_STATE, directory=True, mode=0o700)
    except (OSError, Blocked):
        raise Blocked("ROOT_RECOVERY_STATE_NOT_PROVISIONED") from None


def require_isolated_root_python():
    """Reject Python startup controlled by sitecustomize or user env paths."""
    require(sys.flags.isolated == 1 and sys.flags.no_site == 1,
            "BOOTSTRAP_ROOT_PYTHON_ISOLATION_REQUIRED")


def write_all(fd, data):
    view = memoryview(data)
    while view:
        amount = os.write(fd, view)
        require(type(amount) is int and 0 < amount <= len(view),
                "BOOTSTRAP_SHORT_WRITE")
        view = view[amount:]


@contextmanager
def locked_bootstrap():
    """Bootstrap-only root lock: never create it, never bypass contention."""
    root_owned(STORE, directory=True, mode=0o700)
    root_owned(LOCK, mode=0o600)
    before = LOCK.lstat()
    fd = os.open(LOCK, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    try:
        current = os.fstat(fd)
        require(current.st_dev == before.st_dev and current.st_ino == before.st_ino
                and current.st_uid == 0 and current.st_nlink == 1
                and stat.S_ISREG(current.st_mode)
                and stat.S_IMODE(current.st_mode) == 0o600,
                "BOOTSTRAP_LOCK_CHANGED")
        try:
            fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            raise Blocked("BOOTSTRAP_ALREADY_RUNNING") from None
        require(LOCK.lstat().st_ino == current.st_ino
                and LOCK.lstat().st_dev == current.st_dev,
                "BOOTSTRAP_LOCK_PATH_CHANGED")
        require(not os.path.lexists(STORE / "admission-archive-pending.json"),
                "ADMISSION_ARCHIVE_PENDING_MANUAL_RECONCILIATION")
        yield
    finally:
        os.close(fd)


def zip_members(zf, *, max_total=MAX_TOTAL):
    files = {}
    names = set()
    total = 0
    for item in zf.infolist():
        name = item.filename
        simple = name[:-1] if item.is_dir() else name
        require(bool(simple) and len(name) <= 512 and name.isascii()
                and not any(ord(c) < 32 or ord(c) == 127 for c in name)
                and not name.startswith("/") and "\\" not in name
                and all(part not in ("", ".", "..") for part in simple.split("/"))
                and name not in names,
                "BOOTSTRAP_UNSAFE_ZIP_PATH")
        names.add(name)
        kind = stat.S_IFMT(item.external_attr >> 16)
        require(kind in (0, stat.S_IFDIR if item.is_dir() else stat.S_IFREG),
                "BOOTSTRAP_UNSAFE_ZIP_KIND")
        require(item.file_size <= MAX_FILE and item.file_size >= 0 and
                (item.file_size == 0 or item.compress_size > 0),
                "BOOTSTRAP_UNSAFE_ZIP_SIZE")
        total += item.file_size
        require(total <= max_total, "BOOTSTRAP_UNSAFE_ZIP_EXPANSION")
        if not item.is_dir():
            require(simple not in files, "BOOTSTRAP_DUPLICATE_ZIP_MEMBER")
            files[simple] = item
    return files


def read_member(zf, info, *, maximum):
    require(0 <= info.file_size <= maximum, "BOOTSTRAP_MEMBER_OVERSIZE")
    with zf.open(info) as stream:
        content = stream.read(maximum + 1)
    require(len(content) == info.file_size and len(content) <= maximum,
            "BOOTSTRAP_MEMBER_SIZE_CHANGED")
    return content


def verify_zip_and_prepare(envelope_path, source_sha, envelope_digest,
                           target, *, verify=subprocess.run,
                           signed_bootstrap_sha=None):
    """Populate a *temporary* root-only target, never execute any member."""
    root_owned(envelope_path, mode=0o600)
    require(0 < envelope_path.stat().st_size <= MAX_ZIP and
            digest_file(envelope_path) == envelope_digest,
            "BOOTSTRAP_ENVELOPE_DIGEST_MISMATCH")
    inner_name = f"Proyecto-Centenario-QA-srv01-{source_sha[:12]}.zip"
    bundle_name = "installable-provenance.sigstore.json"
    verification_name = inner_name + ".verification.json"
    with tempfile.TemporaryDirectory(prefix=".qa525-bootstrap-download-", dir=STORE) as td:
        temp = Path(td)
        with zipfile.ZipFile(envelope_path) as zf:
            outer = zip_members(zf, max_total=MAX_ZIP)
            require(set(outer) == {inner_name, bundle_name, verification_name},
                    "BOOTSTRAP_ENVELOPE_MEMBERS_INVALID")
            inner_zip = temp / inner_name
            with zf.open(outer[inner_name]) as src, inner_zip.open("xb") as dst:
                count = 0
                while True:
                    block = src.read(1024 * 1024)
                    if not block:
                        break
                    count += len(block)
                    require(count <= MAX_ZIP, "BOOTSTRAP_ARCHIVE_TOO_LARGE")
                    dst.write(block)
                require(count == outer[inner_name].file_size,
                        "BOOTSTRAP_ARCHIVE_SIZE_CHANGED")
            bundle = temp / bundle_name
            bundle.write_bytes(read_member(zf, outer[bundle_name], maximum=5_000_000))
            require(outer[verification_name].file_size <= 5_000_000,
                    "BOOTSTRAP_VERIFICATION_METADATA_OVERSIZE")
        # A root command MUST NOT resolve gh through caller-controlled PATH.
        # Nor may caller variables inject an alternate gh config or loader.
        root_owned(GH_BINARY)
        gh_config = temp / "gh-config"
        gh_config.mkdir(mode=0o700)
        command = [str(GH_BINARY), "attestation", "verify", str(inner_zip),
                   "--repo", REPO, "--bundle", str(bundle),
                   "--signer-workflow", SIGNER, "--source-digest", source_sha,
                   "--deny-self-hosted-runners", "--format", "json"]
        try:
            verify(command, check=True, stdout=subprocess.DEVNULL,
                   stderr=subprocess.DEVNULL, timeout=120,
                   env={"PATH": "/usr/bin:/bin", "HOME": str(temp),
                        "GH_CONFIG_DIR": str(gh_config), "LC_ALL": "C"})
        except (OSError, subprocess.CalledProcessError, subprocess.TimeoutExpired):
            raise Blocked("BOOTSTRAP_ATTESTATION_FAILED") from None
        with zipfile.ZipFile(inner_zip) as zf:
            members = zip_members(zf)
            prefix = f"Proyecto-Centenario-QA-srv01-{source_sha[:12]}/"
            require(all(key.startswith(prefix) for key in members),
                    "BOOTSTRAP_PACKAGE_ROOT_INVALID")
            files = {name[len(prefix):]: item for name, item in members.items()}
            require("MANIFEST.sha256" in files and "BUILD-INFO.txt" in files,
                    "BOOTSTRAP_MANIFEST_MISSING")
            build = read_member(zf, files["BUILD-INFO.txt"], maximum=5_000_000)
            require(build.splitlines().count(("SOURCE_SHA=" + source_sha).encode()) == 1
                    and build.splitlines().count(
                        b"STORAGE=SIGNED_REBUILT_SILO_ARCHIVE_SYNTHETIC_QA") == 1,
                    "BOOTSTRAP_BUILD_SOURCE_MISMATCH")
            manifest = read_member(zf, files["MANIFEST.sha256"], maximum=5_000_000)
            expected = {}
            try:
                lines = manifest.decode("utf-8").splitlines()
            except UnicodeError:
                raise Blocked("BOOTSTRAP_MANIFEST_UTF8_INVALID") from None
            for line in lines:
                hit = MANIFEST_LINE.fullmatch(line)
                require(hit is not None, "BOOTSTRAP_MANIFEST_LINE_INVALID")
                name = hit.group(2)
                require(name != "MANIFEST.sha256" and name not in expected
                        and all(part not in ("", ".", "..")
                                for part in name.split("/")),
                        "BOOTSTRAP_MANIFEST_NAME_INVALID")
                expected[name] = hit.group(1)
            require(set(expected) == (set(files) - {"MANIFEST.sha256"}),
                    "BOOTSTRAP_MANIFEST_SET_MISMATCH")
            require(set(SOURCES).issubset(expected) and
                    BOOTSTRAP_SCRIPT in expected,
                    "BOOTSTRAP_SIGNED_INSTALLER_OR_HELPERS_MISSING")
            # The bootstrap source itself MUST be one of the independently
            # signed members, not only its eventual caller-supplied hash.
            if signed_bootstrap_sha is not None:
                require(type(signed_bootstrap_sha) is str and
                        SHA64.fullmatch(signed_bootstrap_sha) is not None,
                        "BOOTSTRAP_HISTORICAL_VERIFIER_INVALID")
            require(expected[BOOTSTRAP_SCRIPT] ==
                    (signed_bootstrap_sha if signed_bootstrap_sha is not None
                     else digest_file(Path(__file__), maximum=200_000)),
                    "BOOTSTRAP_PIN_NOT_IN_SIGNED_MANIFEST")
            target.mkdir(mode=0o700)
            for key, item in files.items():
                if key == "MANIFEST.sha256":
                    continue
                size = 0
                h = hashlib.sha256()
                parts = None
                dest = None
                if key in SOURCES:
                    parts = key.split("/")
                    dest = target.joinpath(*parts)
                    dest.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
                    fd = os.open(dest, os.O_WRONLY | os.O_CREAT | os.O_EXCL |
                                 os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
                else:
                    fd = -1
                try:
                    with zf.open(item) as stream:
                        while True:
                            block = stream.read(1024 * 1024)
                            if not block:
                                break
                            size += len(block)
                            require(size <= MAX_FILE, "BOOTSTRAP_MEMBER_EXPANSION")
                            h.update(block)
                            if fd >= 0:
                                write_all(fd, block)
                    require(size == item.file_size and
                            h.hexdigest() == expected[key],
                            "BOOTSTRAP_SIGNED_MEMBER_MISMATCH")
                    if fd >= 0:
                        os.fsync(fd)
                finally:
                    if fd >= 0:
                        os.close(fd)
            for base, dirs, _ in os.walk(target, topdown=False):
                for directory in dirs:
                    handle = os.open(Path(base) / directory, os.O_RDONLY |
                                     os.O_DIRECTORY | os.O_NOFOLLOW)
                    try:
                        os.fsync(handle)
                    finally:
                        os.close(handle)
            handle = os.open(target, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
            try:
                os.fsync(handle)
            finally:
                os.close(handle)
            return hashlib.sha256(manifest).hexdigest(), expected


def _prepare_locked(envelope, sha, expected, verifier_sha, *, now=None,
                    verify=subprocess.run):
    require(os.geteuid() == 0 and socket.gethostname() == "glmdch",
            "BOOTSTRAP_ROOT_GLMDCH_ONLY")
    require(SHA40.fullmatch(sha) is not None and
            SHA64.fullmatch(expected) is not None and
            SHA64.fullmatch(verifier_sha) is not None,
            "BOOTSTRAP_IDENTITY_INVALID")
    root_owned(Path(__file__))
    require(digest_file(Path(__file__), maximum=200_000) == verifier_sha,
            "BOOTSTRAP_TRUSTED_VERIFIER_HASH_MISMATCH")
    root_owned(STORE, directory=True, mode=0o700)
    require_recovery_state_provisioned()
    root_owned(ADMISSION.parent, directory=True)
    require(not ADMISSION.exists() and not ADMISSION.is_symlink(),
            "BOOTSTRAP_ADMISSION_ALREADY_EXISTS")
    target = STORE / sha
    require(not target.exists() and not target.is_symlink(),
            "BOOTSTRAP_TARGET_ALREADY_EXISTS")
    root_owned(Path(envelope), mode=0o600)
    # No installation or automatic overwriting of a previously admitted source.
    with tempfile.TemporaryDirectory(prefix=".qa525-signed-sources-", dir=STORE) as td:
        tmp_target = Path(td) / "staged-source"
        manifest_digest, hashes = verify_zip_and_prepare(
            Path(envelope), sha, expected, tmp_target, verify=verify)
        root_owned(tmp_target, directory=True, mode=0o700)
        # Recheck every privileged source after all write/fsync barriers.
        actual = {}
        for key in SOURCES:
            file = tmp_target / key
            root_owned(file, mode=0o600)
            actual[key] = digest_file(file, maximum=2_000_000)
            require(actual[key] == hashes[key], "BOOTSTRAP_STAGED_SOURCE_DRIFT")
        timestamp = int(time.time()) if now is None else now
        require(type(timestamp) is int and timestamp > 0,
                "BOOTSTRAP_CLOCK_INVALID")
        os.rename(tmp_target, target)
        fd = os.open(STORE, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
        try:
            os.fsync(fd)
        finally:
            os.close(fd)
        packet = {
            "status": "EXTERNAL_SIGSTORE_BOOTSTRAP_ADMISSION_ONLY",
            "source_sha": sha,
            "release_asset_sha256": "sha256:" + expected,
            "manifest_sha256": manifest_digest,
            "trusted_verifier_sha256": verifier_sha,
            "files": {str(target / name): value for name, value in actual.items()},
            "issued_at": timestamp,
            "expires_at": timestamp + 900,
        }
        raw = (json.dumps(packet, sort_keys=True, separators=(",", ":")) +
               "\n").encode()
        require(len(raw) <= 16_384, "BOOTSTRAP_ADMISSION_TOO_LARGE")
        fd = os.open(ADMISSION, os.O_WRONLY | os.O_CREAT | os.O_EXCL |
                     os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        try:
            write_all(fd, raw)
            os.fsync(fd)
        finally:
            os.close(fd)
        fd = os.open(ADMISSION.parent, os.O_RDONLY | os.O_DIRECTORY |
                     os.O_NOFOLLOW)
        try:
            os.fsync(fd)
        finally:
            os.close(fd)
        return {
            "status": "QA525_SIGNED_SOURCES_PREPARED_NO_LAUNCHER_CHANGE",
            "source_sha": sha, "manifest_sha256": manifest_digest,
            "prepared_source_count": len(actual),
            "bootstrap_admission_lifetime_seconds": 900,
            "launcher_replaced": False, "api_web_changed": False,
            "may_install": False, "may_apply": False,
        }




def read_historical_private(path, *, limit=16_384, mode=0o600):
    """Bounded root-only read; historical packet is NOT current authority."""
    try:
        root_owned(path, mode=mode)
        before = path.lstat()
        require(0 < before.st_size <= limit,
                "RECOVERY_A_EVIDENCE_SIZE_INVALID")
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_CLOEXEC)
    except OSError:
        raise Blocked("RECOVERY_A_EVIDENCE_MISSING_OR_UNREADABLE") from None
    try:
        st = os.fstat(fd)
        require(st.st_uid == 0 and st.st_nlink == 1
                and stat.S_ISREG(st.st_mode)
                and stat.S_IMODE(st.st_mode) == mode
                and st.st_dev == before.st_dev
                and st.st_ino == before.st_ino
                and st.st_size == before.st_size,
                "RECOVERY_A_EVIDENCE_RACE")
        chunks = bytearray()
        while len(chunks) <= limit:
            data = os.read(fd, min(4096, limit + 1 - len(chunks)))
            if not data:
                break
            chunks.extend(data)
        require(len(chunks) == st.st_size and len(chunks) <= limit,
                "RECOVERY_A_EVIDENCE_CHANGED")
        return bytes(chunks)
    finally:
        os.close(fd)


def unique_fields(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "RECOVERY_A_DUPLICATE_JSON_FIELD")
        result[key] = value
    return result


def _prepare_delayed_recovery_locked(b_envelope, b_sha, b_digest,
                                     verifier_sha, cut_nonce, *,
                                     now=None, verify=subprocess.run,
                                     committed=False):
    """Authenticate A and B from separate Sigstore archives; admit B only.

    A bootstrap admission may be EXPIRED, but is read as historical evidence,
    NEVER refreshed/replaced or used to authorize recovery.
    """
    require(os.geteuid() == 0 and socket.gethostname() == "glmdch",
            "RECOVERY_BOOTSTRAP_ROOT_GLMDCH_ONLY")
    require(all(type(v) is str and SHA64.fullmatch(v) is not None
                for v in (b_digest, verifier_sha, cut_nonce))
            and type(b_sha) is str and SHA40.fullmatch(b_sha) is not None,
            "RECOVERY_BOOTSTRAP_IDENTITY_INVALID")
    root_owned(Path(__file__))
    require(digest_file(Path(__file__), maximum=200_000) == verifier_sha,
            "RECOVERY_BOOTSTRAP_EXECUTOR_PIN_MISMATCH")
    root_owned(STORE, directory=True, mode=0o700)
    require_recovery_state_provisioned()
    root_owned(RECOVERY_ADMISSION.parent, directory=True)
    root_owned(PENDING_STATE, directory=True, mode=0o700)
    root_owned(LAUNCHER, mode=0o700)
    require(not RECOVERY_ADMISSION.exists()
            and not RECOVERY_ADMISSION.is_symlink(),
            "RECOVERY_BOOTSTRAP_ALREADY_ADMITTED")
    target = STORE / ("recovery-" + b_sha)
    require(not target.exists() and not target.is_symlink(),
            "RECOVERY_BOOTSTRAP_TARGET_EXISTS")
    root_owned(Path(b_envelope), mode=0o600)
    try:
        a = json.loads(read_historical_private(ADMISSION),
                       object_pairs_hook=unique_fields)
        evidence_path = PENDING_STATE / (
            ("receipt-" if committed else "intent-") + cut_nonce + ".json")
        evidence = json.loads(read_historical_private(evidence_path),
                              object_pairs_hook=unique_fields)
    except (ValueError, UnicodeError, TypeError):
        raise Blocked("RECOVERY_BOOTSTRAP_A_EVIDENCE_INVALID") from None
    require(type(a) is dict and set(a) == {
                "status", "source_sha", "release_asset_sha256",
                "manifest_sha256", "trusted_verifier_sha256", "files",
                "issued_at", "expires_at"}
            and a["status"] == "EXTERNAL_SIGSTORE_BOOTSTRAP_ADMISSION_ONLY"
            and type(a["source_sha"]) is str
            and SHA40.fullmatch(a["source_sha"]) is not None
            and type(a["release_asset_sha256"]) is str
            and a["release_asset_sha256"].startswith("sha256:")
            and SHA64.fullmatch(a["release_asset_sha256"][7:]) is not None
            and all(type(a[key]) is str and
                    SHA64.fullmatch(a[key]) is not None for key in (
                        "manifest_sha256", "trusted_verifier_sha256"))
            and type(a["files"]) is dict
            and type(a["issued_at"]) is int
            and type(a["expires_at"]) is int,
            "RECOVERY_BOOTSTRAP_HISTORICAL_A_ADMISSION_INVALID")
    require(a["source_sha"] != b_sha
            and a["release_asset_sha256"] != "sha256:" + b_digest,
            "RECOVERY_BOOTSTRAP_B_MUST_DIFFER_FROM_A")
    if committed:
        receipt = evidence
        require(type(receipt) is dict and set(receipt) == {
                    "status", "source_sha", "release_asset_sha256",
                    "old_launcher_sha256", "new_launcher_sha256",
                    "candidate_operator_sha256", "nonce"}
                and receipt["status"] == "LAUNCHER_ATOMIC_SWAP_COMMITTED"
                and receipt["source_sha"] == a["source_sha"]
                and receipt["release_asset_sha256"] ==
                    a["release_asset_sha256"]
                and receipt["nonce"] == cut_nonce
                and all(type(receipt[k]) is str and
                        SHA64.fullmatch(receipt[k]) is not None for k in (
                            "old_launcher_sha256", "new_launcher_sha256",
                            "candidate_operator_sha256"))
                and receipt["old_launcher_sha256"] !=
                    receipt["new_launcher_sha256"],
                "RECOVERY_BOOTSTRAP_COMMITTED_A_RECEIPT_INVALID")
        # Historical intent may be absent, residual, or archived, but
        # no two contradictory copies are allowed.
        residuals = [
            PENDING_STATE / ("intent-" + cut_nonce + ".json"),
            PENDING_STATE / ("intent-" + cut_nonce + ".superseded")]
        require(sum(p.exists() or p.is_symlink() for p in residuals) <= 1,
                "RECOVERY_BOOTSTRAP_COMMITTED_A_DUPLICATE_INTENT")
        expected = {k: v for k, v in receipt.items()
                    if k not in ("status", "candidate_operator_sha256")}
        for residual in residuals:
            if residual.exists() or residual.is_symlink():
                old_intent = json.loads(
                    read_historical_private(residual),
                    object_pairs_hook=unique_fields)
                require(type(old_intent) is dict
                        and old_intent == {
                            **expected, "status": "SWAP_INTENT_NO_DEPLOYMENT"},
                        "RECOVERY_BOOTSTRAP_COMMITTED_A_RESIDUE_INVALID")
        cut_evidence = receipt
    else:
        intent = evidence
        require(type(intent) is dict and set(intent) == {
                    "status", "source_sha", "release_asset_sha256",
                    "old_launcher_sha256", "new_launcher_sha256", "nonce"}
                and intent["status"] == "SWAP_INTENT_NO_DEPLOYMENT"
                and intent["source_sha"] == a["source_sha"]
                and intent["release_asset_sha256"] ==
                    a["release_asset_sha256"]
                and intent["nonce"] == cut_nonce
                and all(type(intent[k]) is str and
                        SHA64.fullmatch(intent[k]) is not None for k in (
                            "old_launcher_sha256", "new_launcher_sha256"))
                and intent["old_launcher_sha256"] !=
                    intent["new_launcher_sha256"],
                "RECOVERY_BOOTSTRAP_PENDING_A_INTENT_INVALID")
        require(not (PENDING_STATE /
                     ("receipt-" + cut_nonce + ".json")).exists(),
                "RECOVERY_BOOTSTRAP_ORIGINAL_CUT_ALREADY_COMMITTED")
        cut_evidence = intent
    old_bytes = read_historical_private(
        PENDING_STATE / ("old-" + cut_nonce + ".bin"), mode=0o700,
        limit=4096)
    require(hashlib.sha256(old_bytes).hexdigest() ==
            cut_evidence["old_launcher_sha256"],
            "RECOVERY_BOOTSTRAP_A_BACKUP_INVALID")
    live_sha = digest_file(LAUNCHER, maximum=4096)
    require((live_sha == cut_evidence["new_launcher_sha256"] if committed
             else live_sha in (cut_evidence["old_launcher_sha256"],
                               cut_evidence["new_launcher_sha256"])),
            "RECOVERY_BOOTSTRAP_UNKNOWN_LIVE_LAUNCHER")
    expected_files = {
        str(STORE / a["source_sha"] / name) for name in SOURCES}
    require(set(a["files"]) == expected_files
            and all(type(v) is str and SHA64.fullmatch(v) is not None
                    for v in a["files"].values()),
            "RECOVERY_BOOTSTRAP_HISTORICAL_A_FILES_INVALID")
    for path, digest in a["files"].items():
        root_owned(Path(path), mode=0o600)
        require(digest_file(Path(path), maximum=2_000_000) == digest,
                "RECOVERY_BOOTSTRAP_HISTORICAL_A_SOURCE_DRIFT")
    a_zip = STORE / ("qa-signed-" + a["source_sha"] + ".zip")
    root_owned(a_zip, mode=0o600)
    # Two entirely distinct signed envelopes are verified now; never infer
    # signer authenticity from the old admission alone.
    with tempfile.TemporaryDirectory(
            prefix=".qa525-dual-recovery-verify-", dir=STORE) as td:
        temp = Path(td)
        a_manifest, a_files = verify_zip_and_prepare(
            a_zip, a["source_sha"], a["release_asset_sha256"][7:],
            temp / "a-signed", verify=verify,
            signed_bootstrap_sha=a["trusted_verifier_sha256"])
        require(a_manifest == a["manifest_sha256"]
                and all(a_files[name] == a["files"][
                    str(STORE / a["source_sha"] / name)]
                        for name in SOURCES),
                "RECOVERY_BOOTSTRAP_A_SIGNED_IDENTITY_DRIFT")
        b_target = temp / "b-signed"
        b_manifest, b_files = verify_zip_and_prepare(
            Path(b_envelope), b_sha, b_digest, b_target, verify=verify)
        for name in SOURCES:
            root_owned(b_target / name, mode=0o600)
            require(digest_file(b_target / name, maximum=2_000_000)
                    == b_files[name],
                    "RECOVERY_BOOTSTRAP_B_SIGNED_SOURCE_DRIFT")
        timestamp = int(time.time()) if now is None else now
        require(type(timestamp) is int and timestamp > 0,
                "RECOVERY_BOOTSTRAP_CLOCK_INVALID")
        # Preserve original A admission, intent, backup and all past receipts.
        os.rename(b_target, target)
        fd = os.open(STORE, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
        try:
            os.fsync(fd)
        finally:
            os.close(fd)
        evidence_sha = hashlib.sha256(json.dumps(
            cut_evidence, sort_keys=True, separators=(",", ":"),
            ensure_ascii=True).encode()).hexdigest()
        packet = {
            "status": ("EXTERNAL_SIGSTORE_RECOVERY_B_COMMITTED_ADMISSION_ONLY"
                       if committed else
                       "EXTERNAL_SIGSTORE_RECOVERY_B_ADMISSION_ONLY"),
            "cut_source_sha": a["source_sha"],
            "cut_release_asset_sha256": a["release_asset_sha256"],
            "cut_manifest_sha256": a["manifest_sha256"],
            "cut_nonce": cut_nonce,
            ("cut_receipt_sha256" if committed else
             "cut_intent_sha256"): evidence_sha,
            "cut_old_launcher_sha256": cut_evidence["old_launcher_sha256"],
            "cut_new_launcher_sha256": cut_evidence["new_launcher_sha256"],
            "source_sha": b_sha,
            "release_asset_sha256": "sha256:" + b_digest,
            "manifest_sha256": b_manifest,
            "trusted_verifier_sha256": verifier_sha,
            "files": {str(target / name): b_files[name]
                      for name in SOURCES},
            "issued_at": timestamp,
            "expires_at": timestamp + 900,
        }
        raw = (json.dumps(packet, sort_keys=True,
                          separators=(",", ":")) + "\n").encode()
        require(len(raw) <= 16_384,
                "RECOVERY_BOOTSTRAP_PACKET_TOO_LARGE")
        fd = os.open(RECOVERY_ADMISSION,
                     os.O_WRONLY | os.O_CREAT | os.O_EXCL |
                     os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
        try:
            write_all(fd, raw)
            os.fsync(fd)
        finally:
            os.close(fd)
        fd = os.open(RECOVERY_ADMISSION.parent,
                     os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
        try:
            os.fsync(fd)
        finally:
            os.close(fd)
        return {
            "status": ("QA525_COMMITTED_DUAL_SIGNED_B_PREPARED_NO_ACTION"
                       if committed else
                       "QA525_DUAL_SIGNED_RECOVERY_B_PREPARED_NO_ACTION"),
            "cut_source_sha": a["source_sha"],
            "recovery_source_sha": b_sha,
            "recovery_manifest_sha256": b_manifest,
            ("cut_receipt_sha256" if committed else
             "cut_intent_sha256"): evidence_sha,
            "bootstrap_admission_lifetime_seconds": 900,
            "original_admission_overwritten": False,
            "original_journal_changed": False,
            "launcher_replaced": False,
            "api_web_changed": False,
            "may_install": False, "may_apply": False,
            "may_recover": False,
        }


def prepare_delayed_recovery(b_envelope, b_sha, b_digest, verifier_sha,
                             cut_nonce, *, now=None, verify=subprocess.run):
    """Separate B source admission; no new authority for A or deployment."""
    require(os.geteuid() == 0 and socket.gethostname() == "glmdch",
            "RECOVERY_BOOTSTRAP_ROOT_GLMDCH_ONLY")
    require_isolated_root_python()
    with locked_bootstrap():
        return _prepare_delayed_recovery_locked(
            b_envelope, b_sha, b_digest, verifier_sha, cut_nonce,
            now=now, verify=verify)



def prepare_committed_recovery(b_envelope, b_sha, b_digest, verifier_sha,
                               cut_nonce, *, now=None, verify=subprocess.run):
    """Separate fresh B admission for COMMITTED original cut A."""
    require(os.geteuid() == 0 and socket.gethostname() == "glmdch",
            "RECOVERY_BOOTSTRAP_ROOT_GLMDCH_ONLY")
    require_isolated_root_python()
    with locked_bootstrap():
        return _prepare_delayed_recovery_locked(
            b_envelope, b_sha, b_digest, verifier_sha, cut_nonce,
            now=now, verify=verify, committed=True)


def prepare(envelope, sha, expected, verifier_sha, *, now=None,
            verify=subprocess.run):
    require(os.geteuid() == 0 and socket.gethostname() == "glmdch",
            "BOOTSTRAP_ROOT_GLMDCH_ONLY")
    require_isolated_root_python()
    with locked_bootstrap():
        return _prepare_locked(envelope, sha, expected, verifier_sha,
                               now=now, verify=verify)



ARCHIVE_INSTALLER_SHA256 = "dbfa762030b9ae45cfa64cb2ae72b65c4faff8fb28ec49072e0ea3c77eead65c"


def archive_admission_contract(act, packet, receipt, *, now, admission_hash,
                               receipt_hash, launcher_hash, next_sha, next_digest):
    """Pure decision; old admission remains history, never fresh authority."""
    fields = {"schema", "action", "source_sha", "next_source_sha",
              "next_release_asset_sha256", "admission_sha256", "receipt_sha256",
              "launcher_sha256", "cut_nonce", "nonce", "issued_at", "expires_at",
              "operator", "operator_reviewed", "sponsor_reference", "technical_reference"}
    require(type(act) is dict and set(act) == fields
            and act["schema"] == "qa525-admission-archive-v1"
            and act["action"] == "ARCHIVE_EXPIRED_BOOTSTRAP_ADMISSION_ONLY"
            and act["operator"] == "soporte@glmdch"
            and act["operator_reviewed"] is True, "ADMISSION_ARCHIVE_APPROVAL_INVALID")
    require(type(act["issued_at"]) is int and type(act["expires_at"]) is int
            and 0 <= now - act["issued_at"] < 900
            and act["issued_at"] < act["expires_at"] <= act["issued_at"] + 900
            and now < act["expires_at"], "ADMISSION_ARCHIVE_APPROVAL_EXPIRED")
    for key in ("sponsor_reference", "technical_reference"):
        require(type(act[key]) is str and re.fullmatch(
            r"https://github\.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario/issues/(525|822)#issuecomment-[1-9][0-9]*",
            act[key]), "ADMISSION_ARCHIVE_REFERENCE_INVALID")
    require(packet.get("status") == "EXTERNAL_SIGSTORE_BOOTSTRAP_ADMISSION_ONLY"
            and type(packet.get("issued_at")) is int
            and type(packet.get("expires_at")) is int
            and packet["issued_at"] < packet["expires_at"] <= packet["issued_at"] + 900
            and now >= packet["expires_at"], "ADMISSION_ARCHIVE_NOT_EXPIRED")
    old = packet.get("source_sha")
    require(type(old) is str and SHA40.fullmatch(old)
            and type(next_sha) is str and SHA40.fullmatch(next_sha)
            and next_sha != old
            and act["source_sha"] == old and act["next_source_sha"] == next_sha
            and act["next_release_asset_sha256"] == "sha256:" + next_digest,
            "ADMISSION_ARCHIVE_SOURCE_MISMATCH")
    require(receipt.get("status") == "LAUNCHER_ATOMIC_SWAP_COMMITTED"
            and receipt.get("source_sha") == old
            and receipt.get("release_asset_sha256") == packet.get("release_asset_sha256")
            and receipt.get("new_launcher_sha256") == launcher_hash
            and act["launcher_sha256"] == launcher_hash
            and act["admission_sha256"] == admission_hash
            and act["receipt_sha256"] == receipt_hash
            and act["cut_nonce"] == receipt.get("nonce"),
            "ADMISSION_ARCHIVE_BINDING_MISMATCH")
    require(type(act["nonce"]) is str and SHA64.fullmatch(act["nonce"])
            and act["nonce"] != act["cut_nonce"], "ADMISSION_ARCHIVE_NONCE_INVALID")
    return True


def _archive_sync(directory):
    fd = os.open(directory, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
    try:
        os.fsync(fd)
    finally:
        os.close(fd)


def _archive_write(path, raw):
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, 0o600)
    try:
        write_all(fd, raw)
        os.fsync(fd)
    finally:
        os.close(fd)


def load_archive_installer():
    path = Path(__file__).with_name("qa525-launcher-supervised-root-install.py")
    root_owned(path, mode=0o600)
    require(digest_file(path, maximum=200_000) == ARCHIVE_INSTALLER_SHA256,
            "ADMISSION_ARCHIVE_INSTALLER_CHANGED")
    import importlib.util
    spec = importlib.util.spec_from_file_location("qa525_archive_installer", path)
    installer = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(installer)
    return installer


def archive_expired_admission(envelope, sha, expected, verifier_sha, approval_path):
    """Separate archive only. Does not prepare, install, recover or deploy."""
    require(os.geteuid() == 0 and socket.gethostname() == "glmdch",
            "BOOTSTRAP_ROOT_GLMDCH_ONLY")
    require_isolated_root_python()
    root_owned(Path(__file__))
    require(digest_file(Path(__file__), maximum=200_000) == verifier_sha,
            "BOOTSTRAP_TRUSTED_VERIFIER_HASH_MISMATCH")
    require(type(sha) is str and SHA40.fullmatch(sha)
            and type(expected) is str and SHA64.fullmatch(expected),
            "BOOTSTRAP_IDENTITY_INVALID")
    with locked_bootstrap():
        require_recovery_state_provisioned()
        # Authenticate next signed sources before allowing old-admission archival.
        with tempfile.TemporaryDirectory(prefix=".qa525-admission-verify-", dir=STORE) as td:
            verify_zip_and_prepare(Path(envelope), sha, expected,
                                   Path(td) / "verified-next-sources")
        installer = load_archive_installer()
        with installer.all_five_locks(read_only=True):
            used_cut_nonces = installer.scan_history(verify_recovery=True)
            raw = read_historical_private(ADMISSION)
            packet = json.loads(raw, object_pairs_hook=unique_fields)
            approved_raw = read_historical_private(Path(approval_path))
            act = json.loads(approved_raw, object_pairs_hook=unique_fields)
            cut_nonce = act.get("cut_nonce")
            require(type(cut_nonce) is str and SHA64.fullmatch(cut_nonce),
                    "ADMISSION_ARCHIVE_CUT_NONCE_INVALID")
            receipt_path = PENDING_STATE / ("receipt-" + cut_nonce + ".json")
            receipt_raw = read_historical_private(receipt_path)
            receipt = json.loads(receipt_raw, object_pairs_hook=unique_fields)
            live = read_historical_private(LAUNCHER, mode=0o700, limit=4096)
            now = int(time.time())
            archive_admission_contract(act, packet, receipt, now=now,
                admission_hash=hashlib.sha256(raw).hexdigest(),
                receipt_hash=hashlib.sha256(receipt_raw).hexdigest(),
                launcher_hash=hashlib.sha256(live).hexdigest(),
                next_sha=sha, next_digest=expected)
            require(not RECOVERY_ADMISSION.exists() and not RECOVERY_ADMISSION.is_symlink(),
                    "ADMISSION_ARCHIVE_RECOVERY_ADMISSION_PRESENT")
            nonce = act["nonce"]
            require(nonce not in used_cut_nonces, "ADMISSION_ARCHIVE_CROSS_NONCE_REPLAY")
            spent = STORE / ("admission-archive-consumed-" + nonce)
            archive = STORE / ("admission-history-" + nonce)
            marker = STORE / "admission-archive-pending.json"
            require(not os.path.lexists(spent) and not os.path.lexists(archive),
                    "ADMISSION_ARCHIVE_REPLAY")
            require(read_historical_private(ADMISSION) == raw
                    and read_historical_private(Path(approval_path)) == approved_raw
                    and read_historical_private(receipt_path) == receipt_raw
                    and read_historical_private(LAUNCHER, mode=0o700, limit=4096) == live
                    and int(time.time()) < act["expires_at"],
                    "ADMISSION_ARCHIVE_FINAL_DRIFT")
            archive.mkdir(mode=0o700)
            _archive_write(archive / "approval.json", approved_raw)
            _archive_write(spent, (sha + "\n").encode())
            _archive_sync(archive)
            _archive_sync(STORE)
            record = {"status": "EXPIRED_ADMISSION_ARCHIVE_INCOMPLETE",
                      "source_sha": packet["source_sha"], "next_source_sha": sha,
                      "admission_sha256": hashlib.sha256(raw).hexdigest(),
                      "archive_name": archive.name}
            _archive_write(marker, (json.dumps(record, sort_keys=True) + "\n").encode())
            _archive_sync(STORE)
            # Preserve old bytes and timestamps; no replacement or TTL editing.
            ADMISSION.rename(archive / "admission.json")
            _archive_sync(ADMISSION.parent)
            _archive_sync(archive)
            record["status"] = "EXPIRED_BOOTSTRAP_ADMISSION_ARCHIVED_NO_AUTHORITY"
            _archive_write(archive / "receipt.json",
                           (json.dumps(record, sort_keys=True) + "\n").encode())
            _archive_sync(archive)
            _archive_sync(STORE)
            marker.unlink()
            _archive_sync(STORE)
            return {"status": record["status"], "source_sha": packet["source_sha"],
                    "may_install": False, "may_apply": False,
                    "launcher_replaced": False, "api_web_changed": False}


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--verified-envelope", type=Path, required=True)
    p.add_argument("--source-sha", required=True)
    p.add_argument("--expected-zip-sha256", required=True)
    p.add_argument("--trusted-bootstrap-sha256", required=True)
    modes = p.add_mutually_exclusive_group()
    modes.add_argument("--archive-expired-admission", action="store_true")
    modes.add_argument("--prepare-recovery-b", action="store_true")
    modes.add_argument("--prepare-committed-recovery-b", action="store_true")
    p.add_argument("--archive-approval", type=Path)
    p.add_argument("--cut-nonce")
    args = p.parse_args(argv)
    try:
        if args.archive_expired_admission:
            require(args.archive_approval is not None and args.archive_approval.is_absolute()
                    and args.cut_nonce is None, "ADMISSION_ARCHIVE_APPROVAL_REQUIRED")
            report = archive_expired_admission(args.verified_envelope, args.source_sha,
                args.expected_zip_sha256, args.trusted_bootstrap_sha256,
                args.archive_approval)
        elif args.prepare_recovery_b or args.prepare_committed_recovery_b:
            require(args.cut_nonce is not None,
                    "RECOVERY_BOOTSTRAP_CUT_NONCE_REQUIRED")
            action = (prepare_committed_recovery if
                      args.prepare_committed_recovery_b else
                      prepare_delayed_recovery)
            report = action(
                args.verified_envelope, args.source_sha,
                args.expected_zip_sha256, args.trusted_bootstrap_sha256,
                args.cut_nonce)
        else:
            require(args.cut_nonce is None,
                    "RECOVERY_BOOTSTRAP_CUT_NONCE_WITHOUT_B_MODE")
            report = prepare(args.verified_envelope, args.source_sha,
                             args.expected_zip_sha256,
                             args.trusted_bootstrap_sha256)
        print(json.dumps(report, sort_keys=True))
        return 0
    except (Blocked, OSError, ValueError, TypeError, RuntimeError,
            zipfile.BadZipFile):
        print(json.dumps({"status": "BLOCKED_ROOT_BOOTSTRAP",
                          "launcher_replaced": False, "may_install": False,
                          "may_apply": False}, sort_keys=True))
        return 2


if __name__ == "__main__":
    sys.exit(main())
