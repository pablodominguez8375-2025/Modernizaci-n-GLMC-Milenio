"""Offline adversarial tests for independently authenticated root preparation.

Only disposable temp files; the real host and sudo are NEVER used.
"""
import hashlib
from contextlib import nullcontext
import importlib.util
import io
import json
import os
from pathlib import Path
from types import SimpleNamespace
import stat
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch
import zipfile

ROOT = Path(__file__).resolve().parents[1]
FILE = ROOT / "scripts/qa/operators/qa525-signed-root-bootstrap-prep.py"
spec = importlib.util.spec_from_file_location("qa525_signed_root_bootstrap", FILE)
m = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = m
spec.loader.exec_module(m)
SHA = "a" * 40
ORIGINAL_ARCHIVE_LOADER = m.load_archive_installer
ORIGINAL_ISOLATION = m.require_isolated_root_python
BOOTSTRAP_HASH = hashlib.sha256(FILE.read_bytes()).hexdigest()


def make_zip(files):
    b = io.BytesIO()
    with zipfile.ZipFile(b, "w", zipfile.ZIP_STORED) as z:
        for name, data in files.items():
            z.writestr(name, data)
    return b.getvalue()


def build_release(*, missing=None, tampered=None, wrong_sha=False,
                  extra=None, source_sha=SHA):
    base = f"Proyecto-Centenario-QA-srv01-{source_sha[:12]}"
    members = {
        p: ("signed synthetic " + p).encode() for p in m.SOURCES
    }
    members[m.BOOTSTRAP_SCRIPT] = FILE.read_bytes()
    members.update({
        "BUILD-INFO.txt": ("SOURCE_SHA=" + ("b" * 40 if wrong_sha else source_sha) +
                           "\nSTORAGE=SIGNED_REBUILT_SILO_ARCHIVE_SYNTHETIC_QA\n").encode(),
        "README.txt": b"synthetic docs",
    })
    if missing:
        members.pop(missing)
    manifest = "".join(
        hashlib.sha256(value).hexdigest() + "  ./" + name + "\n"
        for name, value in sorted(members.items())
    )
    members["MANIFEST.sha256"] = manifest.encode()
    if tampered:
        members[tampered] = b"tampered after signing"
    inner = make_zip({base + "/" + name: value
                      for name, value in members.items()})
    if extra:
        inner = make_zip({base + "/" + name: value
                          for name, value in members.items()} |
                         {extra: b"invalid member"})
    return make_zip({
        base + ".zip": inner,
        "installable-provenance.sigstore.json": b"synthetic sigstore",
        base + ".zip.verification.json": b"{}",
    })


class RootBootstrapTests(unittest.TestCase):
    def setUp(self):
        self.context = tempfile.TemporaryDirectory(prefix="qa525-bootstrap-test-")
        self.addCleanup(self.context.cleanup)
        root = Path(self.context.name)
        self.stage = root / "stage"
        self.stage.mkdir(mode=0o700)
        self.lock = self.stage / "bootstrap.lock"
        self.lock.write_bytes(b"")
        self.lock.chmod(0o600)
        self.admission = root / "admission.json"
        self.recovery_state = root / "recovery"
        self.recovery_state.mkdir(mode=0o700)
        self.envelope = root / "envelope.zip"
        original_fstat = os.fstat
        def as_root_fd(fd):
            info = list(original_fstat(fd))
            info[4] = 0  # st_uid on POSIX, fake root in disposable CI files
            return os.stat_result(info)
        self.patchers = [
            patch.object(m.os, "fstat", side_effect=as_root_fd),
            patch.object(m, "STORE", self.stage),
            patch.object(m, "LOCK", self.lock),
            patch.object(m, "ADMISSION", self.admission),
            patch.object(m, "RECOVERY_STATE", self.recovery_state),
            patch.object(m, "root_owned"),
            patch.object(m.os, "geteuid", return_value=0),
            patch.object(m, "require_isolated_root_python"),
            patch.object(m.socket, "gethostname", return_value="glmdch"),
        ]
        for p in self.patchers:
            p.start()
            self.addCleanup(p.stop)

    def verify(self, data, *, digest=None, mock=None):
        self.envelope.write_bytes(data)
        self.envelope.chmod(0o600)
        fake = mock or Mock()
        expected = digest or hashlib.sha256(data).hexdigest()
        return m.prepare(self.envelope, SHA, expected, BOOTSTRAP_HASH,
                         now=1_800_000_000, verify=fake), fake


    def archive_fixture(self):
        self.verify(build_release())
        root = self.stage.parent
        history = root / "replacement"
        history.mkdir(mode=0o700)
        launcher = root / "launcher"
        launcher.write_bytes(b"synthetic launcher")
        launcher.chmod(0o700)
        recovery_admission = root / "recovery-admission.json"
        for p in (patch.object(m, "PENDING_STATE", history),
                  patch.object(m, "LAUNCHER", launcher),
                  patch.object(m, "RECOVERY_ADMISSION", recovery_admission),
                  patch.object(m.time, "time", return_value=1_800_001_000)):
            p.start()
            self.addCleanup(p.stop)
        packet = json.loads(self.admission.read_bytes())
        nonce = "c" * 64
        receipt = dict(status="LAUNCHER_ATOMIC_SWAP_COMMITTED", source_sha=SHA,
            release_asset_sha256=packet["release_asset_sha256"], nonce=nonce,
            new_launcher_sha256=hashlib.sha256(launcher.read_bytes()).hexdigest())
        receipt_path = history / ("receipt-" + nonce + ".json")
        receipt_path.write_text(json.dumps(receipt))
        receipt_path.chmod(0o600)
        self.next_sha = "b" * 40
        self.envelope.write_bytes(build_release(source_sha=self.next_sha))
        self.next_digest = hashlib.sha256(self.envelope.read_bytes()).hexdigest()
        self.act = dict(schema="qa525-admission-archive-v1",
            action="ARCHIVE_EXPIRED_BOOTSTRAP_ADMISSION_ONLY",
            source_sha=SHA, next_source_sha=self.next_sha,
            next_release_asset_sha256="sha256:" + self.next_digest,
            admission_sha256=hashlib.sha256(self.admission.read_bytes()).hexdigest(),
            receipt_sha256=hashlib.sha256(receipt_path.read_bytes()).hexdigest(),
            launcher_sha256=receipt["new_launcher_sha256"], cut_nonce=nonce,
            nonce="d" * 64, issued_at=1_800_001_000, expires_at=1_800_001_800,
            operator="soporte@glmdch", operator_reviewed=True,
            sponsor_reference="https://github.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario/issues/525#issuecomment-1",
            technical_reference="https://github.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario/issues/822#issuecomment-2")
        self.act_path = root / "archive-approval.json"
        self.save_archive_act()
        self.helper = SimpleNamespace(all_five_locks=lambda **kw: nullcontext(),
                                      scan_history=Mock(return_value=set()))
        p = patch.object(m, "load_archive_installer", return_value=self.helper)
        p.start()
        self.addCleanup(p.stop)
        return packet, receipt, launcher

    def save_archive_act(self):
        self.act_path.write_text(json.dumps(self.act))
        self.act_path.chmod(0o600)

    def archive(self, verify=None):
        return m.archive_expired_admission(self.envelope, self.next_sha,
            self.next_digest, BOOTSTRAP_HASH, self.act_path)

    def test_complete_first_archive_second_preparation(self):
        packet, receipt, launcher = self.archive_fixture()
        old_bytes = self.admission.read_bytes()
        old_launcher = launcher.read_bytes()
        # Real ZIP/manifest/hash verification with only Sigstore transport mocked.
        real = m.verify_zip_and_prepare
        with patch.object(m, "verify_zip_and_prepare", wraps=real) as checked:
            # Subprocess default is captured; patch its runner explicitly through adapter.
            checked.side_effect = lambda *a, **kw: real(*a, **kw, verify=Mock())
            result = self.archive()
        self.assertFalse(result["may_install"])
        self.assertFalse(result["may_apply"])
        self.assertFalse(self.admission.exists())
        archived = next(self.stage.glob("admission-history-*"))
        self.assertEqual(old_bytes, (archived / "admission.json").read_bytes())
        self.assertEqual(old_launcher, launcher.read_bytes())
        self.assertFalse((self.stage / "admission-archive-pending.json").exists())
        self.assertFalse((self.stage / self.next_sha).exists())
        answer = m.prepare(self.envelope, self.next_sha, self.next_digest,
                           BOOTSTRAP_HASH, now=1_800_001_001, verify=Mock())
        fresh = json.loads(self.admission.read_bytes())
        self.assertEqual(self.next_sha, fresh["source_sha"])
        self.assertNotEqual(packet["issued_at"], fresh["issued_at"])
        self.assertEqual(old_bytes, (archived / "admission.json").read_bytes())
        self.assertFalse(answer["may_install"])

    def test_archive_cross_nonce_replay_rejected(self):
        self.archive_fixture()
        self.helper.scan_history.return_value = {self.act["nonce"]}
        before = self.admission.read_bytes()
        with patch.object(m, "verify_zip_and_prepare"), self.assertRaisesRegex(
                m.Blocked, "ADMISSION_ARCHIVE_CROSS_NONCE_REPLAY"):
            self.archive()
        self.assertEqual(before, self.admission.read_bytes())

    def test_archive_helper_hash_pin_rejects_unreviewed_installer(self):
        self.archive_fixture()
        with patch.object(m, "ARCHIVE_INSTALLER_SHA256", "0" * 64):
            with self.assertRaisesRegex(m.Blocked, "ADMISSION_ARCHIVE_INSTALLER_CHANGED"):
                ORIGINAL_ARCHIVE_LOADER()

    def test_archive_signature_failure_keeps_old_admission(self):
        self.archive_fixture()
        before = self.admission.read_bytes()
        with patch.object(m, "verify_zip_and_prepare",
                          side_effect=m.Blocked("BOOTSTRAP_ATTESTATION_FAILED")):
            with self.assertRaises(m.Blocked):
                self.archive()
        self.assertEqual(before, self.admission.read_bytes())
        self.assertEqual([], list(self.stage.glob("admission-history-*")))

    def test_archive_rejects_expired_approval_and_wrong_binding(self):
        packet, receipt, launcher = self.archive_fixture()
        before = self.admission.read_bytes()
        with patch.object(m, "verify_zip_and_prepare"):
            for key, wrong in (("expires_at", 1_800_000_999),
                               ("admission_sha256", "0" * 64),
                               ("receipt_sha256", "0" * 64),
                               ("launcher_sha256", "0" * 64),
                               ("nonce", self.act["cut_nonce"])):
                original = self.act[key]
                self.act[key] = wrong
                self.save_archive_act()
                with self.subTest(key=key), self.assertRaises(m.Blocked):
                    self.archive()
                self.assertEqual(before, self.admission.read_bytes())
                self.act[key] = original
            self.save_archive_act()

    def test_archive_interruption_blocks_new_prepare_without_losing_old_bytes(self):
        self.archive_fixture()
        old = self.admission.read_bytes()
        original_write = m._archive_write
        def fail_receipt(path, raw):
            if path.name == "receipt.json":
                raise OSError("synthetic crash after move")
            return original_write(path, raw)
        with patch.object(m, "verify_zip_and_prepare"), \
             patch.object(m, "_archive_write", side_effect=fail_receipt):
            with self.assertRaises(OSError):
                self.archive()
        self.assertFalse(self.admission.exists())
        self.assertEqual(old, next(self.stage.glob("admission-history-*")).joinpath(
            "admission.json").read_bytes())
        self.assertTrue((self.stage / "admission-archive-pending.json").exists())
        with self.assertRaisesRegex(m.Blocked,
                    "ADMISSION_ARCHIVE_PENDING_MANUAL_RECONCILIATION"):
            m.prepare(self.envelope, self.next_sha, self.next_digest,
                      BOOTSTRAP_HASH, verify=Mock())

    def _rewrite_admission(self, **changes):
        packet = json.loads(self.admission.read_bytes())
        packet.update(changes)
        self.admission.write_bytes(json.dumps(packet).encode())
        self.act["admission_sha256"] = hashlib.sha256(self.admission.read_bytes()).hexdigest()
        self.save_archive_act()

    def _assert_archive_blocked(self, code):
        before = self.admission.read_bytes()
        with patch.object(m, "verify_zip_and_prepare"), \
                self.assertRaisesRegex(m.Blocked, "^" + code + "$"):
            self.archive()
        self.assertEqual(before, self.admission.read_bytes())
        self.assertEqual([], list(self.stage.glob("admission-history-*")))
        self.assertFalse((self.stage / "admission-archive-pending.json").exists())

    def test_archive_refuses_an_admission_that_has_not_expired(self):
        self.archive_fixture()
        now = 1_800_001_000
        self._rewrite_admission(issued_at=now - 100, expires_at=now + 300)
        self._assert_archive_blocked("ADMISSION_ARCHIVE_NOT_EXPIRED")

    def test_archive_refuses_an_unexpected_operator(self):
        self.archive_fixture()
        self.act["operator"] = "otro@host"
        self.save_archive_act()
        self._assert_archive_blocked("ADMISSION_ARCHIVE_APPROVAL_INVALID")

    def test_archive_refuses_a_receipt_whose_internal_nonce_differs_from_cut_nonce(self):
        _packet, receipt, _launcher = self.archive_fixture()
        path = self.act_path.parent / "replacement" / ("receipt-" + self.act["cut_nonce"] + ".json")
        receipt["nonce"] = "e" * 64
        path.write_text(json.dumps(receipt))
        path.chmod(0o600)
        self.act["receipt_sha256"] = hashlib.sha256(path.read_bytes()).hexdigest()
        self.save_archive_act()
        self._assert_archive_blocked("ADMISSION_ARCHIVE_BINDING_MISMATCH")

    def _assert_final_guard_denies_drift(self, target):
        _packet, _receipt, launcher = self.archive_fixture()
        watched = self.admission if target == "admission" else launcher
        real = m.read_historical_private
        seen = {"count": 0}
        def drifting(path, *a, **kw):
            raw = real(path, *a, **kw)
            if Path(path) == watched:
                seen["count"] += 1
                if seen["count"] >= 2:
                    return raw + b" "
            return raw
        before = self.admission.read_bytes()
        with patch.object(m, "verify_zip_and_prepare"), \
                patch.object(m, "read_historical_private", side_effect=drifting), \
                self.assertRaisesRegex(m.Blocked, "^ADMISSION_ARCHIVE_FINAL_DRIFT$"):
            self.archive()
        self.assertEqual(before, self.admission.read_bytes())
        self.assertEqual([], list(self.stage.glob("admission-history-*")))

    def test_archive_final_guard_denies_admission_drift(self):
        self._assert_final_guard_denies_drift("admission")

    def test_archive_final_guard_denies_launcher_drift(self):
        self._assert_final_guard_denies_drift("launcher")

    def test_archive_replay_rejected_before_history_creation(self):
        self.archive_fixture()
        (self.stage / ("admission-archive-consumed-" + self.act["nonce"])).write_bytes(b"used")
        before = self.admission.read_bytes()
        with patch.object(m, "verify_zip_and_prepare"), self.assertRaisesRegex(
                m.Blocked, "ADMISSION_ARCHIVE_REPLAY"):
            self.archive()
        self.assertEqual(before, self.admission.read_bytes())
        self.assertEqual([], list(self.stage.glob("admission-history-*")))


    def test_root_bootstrap_requires_isolated_python_before_staging(self):
        for isolated, no_site in ((0, 0), (1, 0), (0, 1)):
            with self.subTest(isolated=isolated, no_site=no_site):
                with patch.object(m.sys, "flags", SimpleNamespace(
                        isolated=isolated, no_site=no_site)):
                    with self.assertRaisesRegex(
                            m.Blocked, "BOOTSTRAP_ROOT_PYTHON_ISOLATION_REQUIRED"):
                        ORIGINAL_ISOLATION()
        with patch.object(m.sys, "flags", SimpleNamespace(isolated=1, no_site=1)):
            ORIGINAL_ISOLATION()

    def test_missing_recovery_journal_blocks_before_A_admission_or_sigstore(self):
        """F1: required root recovery directory is never created by Python."""
        self.recovery_state.rmdir()
        signed = Mock()
        with self.assertRaisesRegex(
                m.Blocked, "ROOT_RECOVERY_STATE_NOT_PROVISIONED"):
            self.verify(build_release(), mock=signed)
        signed.assert_not_called()
        self.assertFalse(self.admission.exists())
        self.assertFalse((self.stage / SHA).exists())
        self.assertFalse(self.recovery_state.exists())

    def test_wrong_mode_or_symlink_recovery_journal_blocks_before_A(self):
        """Reject unsafe pre-window ownership/mode path, never repair it."""
        with self.subTest(case="mode_0755"):
            self.recovery_state.chmod(0o755)
            with self.assertRaisesRegex(
                    m.Blocked, "ROOT_RECOVERY_STATE_NOT_PROVISIONED"):
                self.verify(build_release())
            self.recovery_state.chmod(0o700)
        with self.subTest(case="symlink"):
            self.recovery_state.rmdir()
            self.recovery_state.symlink_to(self.stage, target_is_directory=True)
            with self.assertRaisesRegex(
                    m.Blocked, "ROOT_RECOVERY_STATE_NOT_PROVISIONED"):
                self.verify(build_release())
        self.assertFalse(self.admission.exists())
        self.assertFalse((self.stage / SHA).exists())

    def test_preexisting_empty_recovery_journal_preserved_during_A_admission(self):
        """F1 positive counterpart: prepared root0700 directory is not changed."""
        before = self.recovery_state.stat()
        self.verify(build_release())
        self.assertTrue(self.admission.is_file())
        self.assertTrue(self.recovery_state.is_dir())
        self.assertEqual(0o700, stat.S_IMODE(self.recovery_state.stat().st_mode))
        self.assertEqual((before.st_dev, before.st_ino),
                         (self.recovery_state.stat().st_dev,
                          self.recovery_state.stat().st_ino))
        self.assertEqual([], list(self.recovery_state.iterdir()))

    def test_signed_source_is_staged_without_running_and_admitted_900_seconds(self):
        answer, runner = self.verify(build_release())
        self.assertEqual("QA525_SIGNED_SOURCES_PREPARED_NO_LAUNCHER_CHANGE",
                         answer["status"])
        self.assertEqual(12, answer["prepared_source_count"])
        self.assertFalse(answer["launcher_replaced"])
        self.assertFalse(answer["may_apply"])
        packet = json.loads(self.admission.read_text())
        self.assertEqual("EXTERNAL_SIGSTORE_BOOTSTRAP_ADMISSION_ONLY",
                         packet["status"])
        self.assertEqual(1_800_000_000, packet["issued_at"])
        self.assertEqual(1_800_000_900, packet["expires_at"])
        self.assertEqual(0o600, stat.S_IMODE(self.admission.stat().st_mode))
        self.assertEqual(set(packet["files"]),
                         {str(self.stage / SHA / s) for s in m.SOURCES})
        for path, hexdigest in packet["files"].items():
            self.assertEqual(hexdigest,
                             hashlib.sha256(Path(path).read_bytes()).hexdigest())
            self.assertEqual(0o600, stat.S_IMODE(Path(path).stat().st_mode))
        cmd = runner.call_args.args[0]
        self.assertEqual([str(m.GH_BINARY), "attestation", "verify"], cmd[:3])
        environment = runner.call_args.kwargs["env"]
        self.assertEqual("/usr/bin:/bin", environment["PATH"])
        self.assertEqual("C", environment["LC_ALL"])
        self.assertEqual(set(environment), {"PATH", "HOME", "GH_CONFIG_DIR", "LC_ALL"})
        self.assertNotEqual(os.environ.get("HOME"), environment["HOME"])
        self.assertFalse(environment.get("GH_TOKEN"))
        self.assertIn("--deny-self-hosted-runners", cmd)
        self.assertEqual(m.SIGNER, cmd[cmd.index("--signer-workflow") + 1])
        self.assertEqual(SHA, cmd[cmd.index("--source-digest") + 1])

    def test_prepared_admission_is_accepted_by_real_installer_contract(self):
        """Exercise real installer admission reader against signed synthetic bytes."""
        self.verify(build_release())
        installer_source = (ROOT / "scripts/qa/operators" /
                            "qa525-launcher-supervised-root-install.py")
        spec = importlib.util.spec_from_file_location(
            "qa525_bootstrap_contract_consumer", installer_source)
        consumer = importlib.util.module_from_spec(spec)
        sys.modules[spec.name] = consumer
        spec.loader.exec_module(consumer)
        source_paths = tuple(self.stage / SHA / key for key in m.SOURCES)
        # This test validates receipt interoperability only; an independent
        # negative test verifies that the real root entrypoint refuses Python
        # without -I -S. Do not weaken the production isolation guard.
        with patch.object(consumer, "require_host"), \
             patch.object(consumer, "ADMISSION", self.admission), \
             patch.object(consumer, "SOURCES", source_paths), \
             patch.object(consumer, "root_chain"), \
             patch.object(consumer, "read_bound",
                          side_effect=lambda p, maximum=4096, exact_mode=None:
                          Path(p).read_bytes()), \
             patch.object(consumer.time, "time",
                          return_value=1_800_000_001):
            packet = consumer.bootstrap_trusted_sources()
        self.assertEqual("EXTERNAL_SIGSTORE_BOOTSTRAP_ADMISSION_ONLY",
                         packet["status"])
        self.assertEqual(12, len(packet["files"]))

    def test_untrusted_pinned_gh_binary_blocks_before_verification(self):
        original = m.root_owned
        def require_system_gh(path, **kwargs):
            if Path(path) == m.GH_BINARY:
                raise m.Blocked("UNTRUSTED_SYSTEM_GH")
            return original(path, **kwargs)
        with patch.object(m, "root_owned", side_effect=require_system_gh):
            with self.assertRaisesRegex(m.Blocked, "UNTRUSTED_SYSTEM_GH"):
                self.verify(build_release())
        self.assertFalse(self.admission.exists())

    def test_wrong_envelope_digest_refused_without_sigstore(self):
        fake = Mock()
        with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_ENVELOPE_DIGEST_MISMATCH"):
            self.verify(build_release(), digest="0" * 64, mock=fake)
        fake.assert_not_called()
        self.assertFalse(self.admission.exists())

    def test_signed_missing_root_source_never_issues_admission(self):
        with self.assertRaisesRegex(
                m.Blocked, "BOOTSTRAP_SIGNED_INSTALLER_OR_HELPERS_MISSING"):
            self.verify(build_release(missing=m.SOURCES[0]))
        self.assertFalse(self.admission.exists())
        self.assertFalse((self.stage / SHA).exists())

    def test_missing_signed_bootstrap_itself_never_issues_admission(self):
        with self.assertRaisesRegex(
                m.Blocked, "BOOTSTRAP_SIGNED_INSTALLER_OR_HELPERS_MISSING"):
            self.verify(build_release(missing=m.BOOTSTRAP_SCRIPT))
        self.assertFalse(self.admission.exists())

    def test_changed_signed_helper_never_stages(self):
        with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_SIGNED_MEMBER_MISMATCH"):
            self.verify(build_release(tampered=m.SOURCES[-1]))
        self.assertFalse(self.admission.exists())
        self.assertFalse((self.stage / SHA).exists())

    def test_signature_fail_closed_before_any_staging(self):
        failure = Mock(side_effect=subprocess.CalledProcessError(1, "gh"))
        with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_ATTESTATION_FAILED"):
            self.verify(build_release(), mock=failure)
        self.assertFalse(self.admission.exists())

    def test_wrong_source_and_zip_path_escape_fail_closed(self):
        with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_BUILD_SOURCE_MISMATCH"):
            self.verify(build_release(wrong_sha=True))
        with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_UNSAFE_ZIP_PATH"):
            self.verify(build_release(extra="../escape.py"))
        self.assertFalse(self.admission.exists())

    def test_second_prepare_requires_manual_reconciliation_no_overwrite(self):
        self.verify(build_release())
        with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_ADMISSION_ALREADY_EXISTS"):
            self.verify(build_release())
        self.assertTrue(self.admission.is_file())

    def test_unauthorized_bootstrap_code_digest_is_blocked(self):
        self.envelope.write_bytes(build_release())
        self.envelope.chmod(0o600)
        with self.assertRaisesRegex(
                m.Blocked, "BOOTSTRAP_TRUSTED_VERIFIER_HASH_MISMATCH"):
            m.prepare(self.envelope, SHA,
                      hashlib.sha256(self.envelope.read_bytes()).hexdigest(),
                      "0" * 64, verify=Mock())
        self.assertFalse(self.admission.exists())

    def test_concurrent_bootstrap_requires_separate_lock(self):
        with m.locked_bootstrap():
            with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_ALREADY_RUNNING"):
                with m.locked_bootstrap():
                    self.fail("Concurrent bootstrap unexpectedly obtained lock")
        self.assertTrue(self.lock.exists())

    def test_partial_os_write_is_retried_without_corrupting_admission(self):
        actual_write = os.write
        with patch.object(m.os, "write",
                          side_effect=lambda fd, data:
                          actual_write(fd, data[:min(17, len(data))])):
            self.verify(build_release())
        packet = json.loads(self.admission.read_text())
        self.assertEqual(len(m.SOURCES), len(packet["files"]))

    def test_no_deploy_or_force_flags_and_root_guard(self):
        code = FILE.read_text()
        self.assertNotIn('os.system(', code)
        self.assertNotIn('subprocess.run(["docker"', code)
        self.assertNotIn('write_once(LAUNCHER', code)
        self.assertNotIn('os.replace(staged, LAUNCHER)', code)
        self.assertNotIn('"--force"', code)
        with patch.object(m.os, "geteuid", return_value=1001):
            with self.assertRaisesRegex(m.Blocked, "BOOTSTRAP_ROOT_GLMDCH_ONLY"):
                m.prepare(self.envelope, SHA, "c" * 64, BOOTSTRAP_HASH)




class DelayedRecoveryBootstrapTests(unittest.TestCase):
    """Real A/B ZIP checks with disposable root-mocked staging, no QA host."""

    B = "b" * 40
    verify = RootBootstrapTests.verify

    def setUp(self):
        RootBootstrapTests.setUp(self)
        self.pending = Path(self.context.name) / "pending"
        self.pending.mkdir(mode=0o700)
        self.launcher = Path(self.context.name) / "bin" / "pmgm-qa-update"
        self.launcher.parent.mkdir(mode=0o700)
        self.original = b"synthetic original launcher\n"
        self.launcher.write_bytes(self.original)
        self.launcher.chmod(0o700)
        self.new = b"synthetic target launcher\n"
        self.nonce = "9" * 64
        self.b_admission = Path(self.context.name) / "recovery-admission.json"
        for patcher in (
            patch.object(m, "PENDING_STATE", self.pending),
            patch.object(m, "LAUNCHER", self.launcher),
            patch.object(m, "RECOVERY_ADMISSION", self.b_admission),
        ):
            patcher.start()
            self.addCleanup(patcher.stop)
        original_zip = build_release()
        self.verify(original_zip)
        a_envelope = self.stage / ("qa-signed-" + SHA + ".zip")
        a_envelope.write_bytes(original_zip)
        a_envelope.chmod(0o600)
        self.a_original_admission = self.admission.read_bytes()
        self.intent = {
            "status": "SWAP_INTENT_NO_DEPLOYMENT",
            "source_sha": SHA,
            "release_asset_sha256":
                "sha256:" + hashlib.sha256(original_zip).hexdigest(),
            "old_launcher_sha256": hashlib.sha256(self.original).hexdigest(),
            "new_launcher_sha256": hashlib.sha256(self.new).hexdigest(),
            "nonce": self.nonce,
        }
        self.intent_path = self.pending / ("intent-" + self.nonce + ".json")
        self.intent_path.write_text(json.dumps(self.intent))
        self.intent_path.chmod(0o600)
        self.backup = self.pending / ("old-" + self.nonce + ".bin")
        self.backup.write_bytes(self.original)
        self.backup.chmod(0o700)
        self.b_envelope = Path(self.context.name) / "B.zip"
        self.b_bytes = build_release(source_sha=self.B)
        self.b_envelope.write_bytes(self.b_bytes)
        self.b_envelope.chmod(0o600)

    def admit_b(self, **kwargs):
        mode = kwargs.pop("committed", False)
        action = (m.prepare_committed_recovery if mode else
                  m.prepare_delayed_recovery)
        return action(
            kwargs.pop("envelope", self.b_envelope),
            kwargs.pop("sha", self.B),
            kwargs.pop("digest", hashlib.sha256(self.b_bytes).hexdigest()),
            BOOTSTRAP_HASH, kwargs.pop("nonce", self.nonce),
            now=kwargs.pop("now", 1_900_000_000),
            verify=kwargs.pop("verify", Mock()),
            **kwargs)

    def test_b_admission_verifies_both_signed_envelopes_and_preserves_A(self):
        before = self.intent_path.read_bytes()
        after = self.admit_b()
        self.assertEqual(
            "QA525_DUAL_SIGNED_RECOVERY_B_PREPARED_NO_ACTION",
            after["status"])
        self.assertFalse(after["may_recover"])
        self.assertFalse(after["may_install"])
        self.assertFalse(after["may_apply"])
        self.assertEqual(self.a_original_admission, self.admission.read_bytes())
        self.assertEqual(before, self.intent_path.read_bytes())
        self.assertEqual(self.original, self.backup.read_bytes())
        self.assertEqual(self.original, self.launcher.read_bytes())
        b_packet = json.loads(self.b_admission.read_text())
        self.assertEqual("EXTERNAL_SIGSTORE_RECOVERY_B_ADMISSION_ONLY",
                         b_packet["status"])
        self.assertEqual(1_900_000_000, b_packet["issued_at"])
        self.assertEqual(1_900_000_900, b_packet["expires_at"])
        self.assertEqual(SHA, b_packet["cut_source_sha"])
        self.assertEqual(self.B, b_packet["source_sha"])
        self.assertEqual(hashlib.sha256(json.dumps(
            self.intent, sort_keys=True, separators=(",", ":"),
            ensure_ascii=True).encode()).hexdigest(),
            b_packet["cut_intent_sha256"])
        self.assertEqual(set(b_packet["files"]), {
            str(self.stage / ("recovery-" + self.B) / s) for s in m.SOURCES})
        for path, digest in b_packet["files"].items():
            self.assertEqual(hashlib.sha256(Path(path).read_bytes()).hexdigest(),
                             digest)
        self.assertFalse(
            (self.pending / ("receipt-" + self.nonce + ".json")).exists())

    def test_expired_original_A_admission_cannot_be_reissued_or_overwritten(self):
        self.assertLess(json.loads(
            self.admission.read_text())["expires_at"], 1_900_000_000)
        self.admit_b()
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_BOOTSTRAP_ALREADY_ADMITTED"):
            self.admit_b()
        self.assertEqual(self.a_original_admission, self.admission.read_bytes())

    def test_refuses_tampered_original_sources_and_archive(self):
        source = self.stage / SHA / m.SOURCES[0]
        source.write_bytes(b"tampered")
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_BOOTSTRAP_HISTORICAL_A_SOURCE_DRIFT"):
            self.admit_b()
        self.assertFalse(self.b_admission.exists())

    def test_refuses_missing_original_intent_backup_and_commit_ambiguity(self):
        for target, error in (
            (self.intent_path, "BOOTSTRAP_ROOT_PATH_MISSING"),
            (self.backup, "BOOTSTRAP_ROOT_PATH_MISSING"),
        ):
            target.rename(target.with_suffix(".hidden"))
            try:
                with self.subTest(target=target):
                    with self.assertRaises(m.Blocked):
                        self.admit_b()
                    self.assertFalse(self.b_admission.exists())
            finally:
                target.with_suffix(".hidden").rename(target)
        receipt = self.pending / ("receipt-" + self.nonce + ".json")
        receipt.write_text('{"status":"FAKE"}')
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_BOOTSTRAP_ORIGINAL_CUT_ALREADY_COMMITTED"):
            self.admit_b()
        self.assertFalse(self.b_admission.exists())

    def test_current_B_admission_blocks_valid_committed_A_with_intent_residue(self):
        """Observed gap: B is scoped to unfinished A, even with valid commit."""
        receipt = {
            **self.intent,
            "status": "LAUNCHER_ATOMIC_SWAP_COMMITTED",
            "candidate_operator_sha256": hashlib.sha256(
                b"synthetic signed operator").hexdigest(),
        }
        self.launcher.write_bytes(self.new)
        path = self.pending / ("receipt-" + self.nonce + ".json")
        path.write_text(json.dumps(receipt))
        path.chmod(0o600)
        original_intent = self.intent_path.read_bytes()
        original_receipt = path.read_bytes()
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_BOOTSTRAP_ORIGINAL_CUT_ALREADY_COMMITTED"):
            self.admit_b()
        self.assertEqual(original_intent, self.intent_path.read_bytes())
        self.assertEqual(original_receipt, path.read_bytes())
        self.assertEqual(self.new, self.launcher.read_bytes())
        self.assertFalse(self.b_admission.exists())

    def test_current_B_admission_blocks_committed_A_after_intent_cleanup(self):
        """The clean committed case also lacks a recovery-B bootstrap path."""
        receipt = {
            **self.intent,
            "status": "LAUNCHER_ATOMIC_SWAP_COMMITTED",
            "candidate_operator_sha256": hashlib.sha256(
                b"synthetic signed operator").hexdigest(),
        }
        self.launcher.write_bytes(self.new)
        path = self.pending / ("receipt-" + self.nonce + ".json")
        path.write_text(json.dumps(receipt))
        path.chmod(0o600)
        self.intent_path.unlink()
        original_receipt = path.read_bytes()
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_A_EVIDENCE_MISSING_OR_UNREADABLE"):
            self.admit_b()
        self.assertEqual(original_receipt, path.read_bytes())
        self.assertEqual(self.new, self.launcher.read_bytes())
        self.assertFalse(self.b_admission.exists())

    def test_committed_A_gets_independent_B_after_A_expiry_with_residual(self):
        receipt = {
            **self.intent, "status": "LAUNCHER_ATOMIC_SWAP_COMMITTED",
            "candidate_operator_sha256": hashlib.sha256(
                b"synthetic signed operator").hexdigest()}
        self.launcher.write_bytes(self.new)
        target = self.pending / ("receipt-" + self.nonce + ".json")
        target.write_text(json.dumps(receipt))
        target.chmod(0o600)
        original = self.intent_path.read_bytes()
        old_A = self.admission.read_bytes()
        report = self.admit_b(committed=True)
        self.assertEqual(
            "QA525_COMMITTED_DUAL_SIGNED_B_PREPARED_NO_ACTION",
            report["status"])
        self.assertFalse(report["may_recover"])
        self.assertEqual(original, self.intent_path.read_bytes())
        self.assertEqual(old_A, self.admission.read_bytes())
        packet = json.loads(self.b_admission.read_text())
        self.assertEqual(
            "EXTERNAL_SIGSTORE_RECOVERY_B_COMMITTED_ADMISSION_ONLY",
            packet["status"])
        self.assertEqual(self.nonce, packet["cut_nonce"])
        self.assertEqual(hashlib.sha256(json.dumps(
            receipt, sort_keys=True, separators=(",", ":"),
            ensure_ascii=True).encode()).hexdigest(),
            packet["cut_receipt_sha256"])
        self.assertEqual(self.B, packet["source_sha"])
        self.assertEqual(SHA, packet["cut_source_sha"])

    def test_committed_A_after_intent_cleanup_gets_fresh_B(self):
        receipt = {
            **self.intent, "status": "LAUNCHER_ATOMIC_SWAP_COMMITTED",
            "candidate_operator_sha256": "e" * 64}
        self.launcher.write_bytes(self.new)
        target = self.pending / ("receipt-" + self.nonce + ".json")
        target.write_text(json.dumps(receipt))
        target.chmod(0o600)
        self.intent_path.unlink()  # fixture setup, not production algorithm
        result = self.admit_b(committed=True)
        self.assertEqual(
            "QA525_COMMITTED_DUAL_SIGNED_B_PREPARED_NO_ACTION",
            result["status"])
        self.assertFalse(self.intent_path.exists())
        self.assertEqual(receipt, json.loads(target.read_text()))

    def test_committed_A_tampered_receipt_or_old_backup_blocks_B(self):
        receipt = {
            **self.intent, "status": "LAUNCHER_ATOMIC_SWAP_COMMITTED",
            "candidate_operator_sha256": "e" * 64}
        self.launcher.write_bytes(self.new)
        target = self.pending / ("receipt-" + self.nonce + ".json")
        target.write_text(json.dumps(receipt))
        target.chmod(0o600)
        receipt["new_launcher_sha256"] = "f" * 64
        target.write_text(json.dumps(receipt))
        with self.assertRaises(m.Blocked):
            self.admit_b(committed=True)
        self.assertFalse(self.b_admission.exists())
        receipt["new_launcher_sha256"] = hashlib.sha256(self.new).hexdigest()
        target.write_text(json.dumps(receipt))
        self.backup.write_bytes(b"modified backup")
        with self.assertRaises(m.Blocked):
            self.admit_b(committed=True)
        self.assertFalse(self.b_admission.exists())

    def test_refuses_bad_B_sigstore_and_no_recovery_admission(self):
        failure = Mock(side_effect=subprocess.CalledProcessError(1, "gh"))
        with self.assertRaisesRegex(
                m.Blocked, "BOOTSTRAP_ATTESTATION_FAILED"):
            self.admit_b(verify=failure)
        self.assertFalse(self.b_admission.exists())
        self.assertFalse((self.stage / ("recovery-" + self.B)).exists())

    def test_refuses_reusing_A_source_as_B(self):
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_BOOTSTRAP_B_MUST_DIFFER_FROM_A"):
            self.admit_b(sha=SHA, digest=hashlib.sha256(
                (self.stage / ("qa-signed-" + SHA + ".zip")).read_bytes()
                ).hexdigest())
        self.assertFalse(self.b_admission.exists())

    def test_refuses_unrecognized_launcher_and_wrong_nonce(self):
        self.launcher.write_bytes(b"unexpected launcher")
        with self.assertRaisesRegex(
                m.Blocked, "RECOVERY_BOOTSTRAP_UNKNOWN_LIVE_LAUNCHER"):
            self.admit_b()
        self.launcher.write_bytes(self.original)
        with self.assertRaises(m.Blocked):
            self.admit_b(nonce="0" * 64)
        self.assertFalse(self.b_admission.exists())


if __name__ == "__main__":
    unittest.main()
