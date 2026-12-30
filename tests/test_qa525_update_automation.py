"""Repeated-update and explicit migration guards; no real host operations."""
import contextlib
import copy
import importlib.util
from pathlib import Path
import tempfile
import types
import unittest
from unittest.mock import patch

OPS = Path(__file__).resolve().parents[1] / 'scripts/qa/operators'


def load(name, filename):
    spec = importlib.util.spec_from_file_location(name, OPS / filename)
    value = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(value)
    return value


update = load('update_automation_test', 'qa525-update.py')
migration = load('migration_automation_test', 'qa525-support00-migration.py')
entry = load('entry_automation_test', 'qa525-supervised-dual-entrypoint.py')
core = load('core_automation_test', 'qa525-supervised-dual-transaction.py')
SHA = 'a' * 40
DIGEST = 'sha256:' + 'b' * 64
NOW = 1800000000


def packet():
    return {'schema_mode': 'support00_postdb',
            'review': {'source_sha': SHA, 'release_asset_sha256': DIGEST, 'reviewed_at': NOW - 5},
            'post_db': {'source_sha': SHA, 'release_asset_sha256': DIGEST, 'approved_at': NOW - 10}}


class ReviewPacketTests(unittest.TestCase):
    def test_cli_diagnostics_preserve_static_codes_but_never_arbitrary_details(self):
        import sys
        with patch.dict(sys.modules, {'qa525_update_entry': entry}):
            for module, fallback in ((update, 'UPDATE_NOT_COMPLETED'),
                    (migration, 'MIGRATION_NOT_CONFIRMED_RECONCILE_REQUIRED')):
                for code in ('GITHUB_API_RATE_LIMITED', 'GITHUB_API_RETRY_LATER',
                             'GITHUB_API_HTTP_ERROR', 'GITHUB_API_UNAVAILABLE'):
                    self.assertEqual(code, module.public_error_code(RuntimeError(code)))
                self.assertEqual('G6_CHECKPOINT_TOO_OLD',
                    module.public_error_code(entry.Blocked('G6_CHECKPOINT_TOO_OLD')))
                self.assertEqual('LOCAL_STATIC_BLOCK',
                    module.public_error_code(module.Blocked('LOCAL_STATIC_BLOCK')))
                for exc in (RuntimeError('password=DO_NOT_EMIT_TOKEN'),
                            entry.Blocked('not a static code: secret'),
                            module.Blocked('not a static code: secret')):
                    self.assertEqual(fallback, module.public_error_code(exc))
        with patch.dict(sys.modules, {'qa525_update_entry': None}):
            self.assertEqual('UPDATE_NOT_COMPLETED', update.public_error_code(RuntimeError('secret')))

    def test_github_review_must_bind_owner_exact_sha_digest_and_explicit_ai_kind(self):
        import json
        source = {'source_sha': SHA, 'release_asset_sha256': DIGEST}
        body = dict(schema='qa525-reviewed-cut-v1', **source,
                    review_kind='automated_ai', review_mode='single_operator_qa',
                    reviewed_sections=sorted(entry.REVIEWED), status='REVIEWED_FOR_QA_UPDATE')
        reference = 'https://github.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario/issues/525#issuecomment-123'
        def fetch(path):
            self.assertEqual('/issues/comments/123', path)
            return {'user': {'login': 'pablodominguez8375-2025'}, 'body': json.dumps(body)}
        update.verify_technical_reference(fetch, reference, source, entry.REVIEWED)
        for key, value in (('source_sha', 'c' * 40), ('release_asset_sha256', 'sha256:' + 'f' * 64),
                           ('review_kind', 'independent_human_dba'), ('status', 'REVOKED')):
            previous = body[key]; body[key] = value
            with self.assertRaises(update.Blocked):
                update.verify_technical_reference(fetch, reference, source, entry.REVIEWED)
            body[key] = previous
        with self.assertRaises(update.Blocked):
            update.verify_technical_reference(lambda _: {'user': {'login': 'other'},
                'body': json.dumps(body)}, reference, source, entry.REVIEWED)
        with self.assertRaises(update.Blocked):
            update.verify_technical_reference(fetch, 'https://evil.invalid/', source, entry.REVIEWED)

    def test_single_operator_cannot_enable_account_flags_through_package_defaults(self):
        import json
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / 'backend/src/PMGM.Api'
            folder.mkdir(parents=True)
            file = folder / 'appsettings.json'
            file.write_text('{}')
            entry.validate_package_account_defaults(Path(tmp))
            for key in ('EnableLifecycleMutations', 'RequireLiveTokenIntrospection'):
                file.write_text(json.dumps({'UserAccounts': {'Identity': {key: True}}}))
                with self.assertRaises(entry.Blocked):
                    entry.validate_package_account_defaults(Path(tmp))

    def test_packet_expiry_is_not_renewed_by_running_again(self):
        p = packet()
        self.assertEqual(NOW + 1790, update.packet_contract(p, NOW))
        self.assertEqual(NOW + 1790, update.packet_contract(p, NOW + 100))
        with self.assertRaises(update.Blocked):
            update.packet_contract(p, NOW + 1791)

    def test_expired_future_mismatched_and_unknown_review_are_blocked(self):
        variants = []
        p = packet(); p['review']['reviewed_at'] = NOW - 1800; variants.append(p)
        p = packet(); p['post_db']['approved_at'] = NOW + 1; variants.append(p)
        p = packet(); p['post_db']['source_sha'] = 'c' * 40; variants.append(p)
        p = packet(); p['schema_mode'] = 'auto_migrate_anything'; variants.append(p)
        p = packet(); p['auto_approve'] = True; variants.append(p)
        for p in variants:
            with self.assertRaises(update.Blocked):
                update.packet_contract(p, NOW)

    def test_prior_success_requires_both_images_live(self):
        prepared = {'source_sha': SHA, 'status': 'PREPARED_API_WEB_SIGNATURE_VERIFIED_NO_DEPLOYMENT',
                    'api_image_id': DIGEST, 'web_image_id': 'sha256:' + 'c' * 64}
        journal = {'source_sha': SHA, 'status': 'APPLIED',
                   'new_images': {'api': prepared['api_image_id'], 'web': prepared['web_image_id']}}
        live = {n: ['id', prepared[n + '_image_id'], 'running'] for n in ('api', 'web')}
        update.previous_prepared_is_applied(prepared, journal, live)
        for status in ('PENDING', 'ROLLED_BACK', 'FAILED', None):
            with self.assertRaises(update.Blocked):
                update.previous_prepared_is_applied(prepared, dict(journal, status=status), live)
        live['web'][1] = 'sha256:' + 'd' * 64
        with self.assertRaises(update.Blocked):
            update.previous_prepared_is_applied(prepared, journal, live)

    def test_run_reviewed_orders_prepare_before_apply_and_stops_on_failure(self):
        fake = types.SimpleNamespace(STATE=Path('/unused'), MODULES=list(range(8)),
            trusted=lambda *a, **k: None, private_json=lambda *a, **k: packet())
        modules = [None, types.SimpleNamespace(exclusive=contextlib.nullcontext), None,
                   None, None, None, None, None]
        fake.load = lambda name, index: modules[index]
        with patch.object(update, 'load_entry', return_value=fake), \
             patch.object(update.stat, 'S_IMODE', return_value=0o700), \
             patch.object(Path, 'stat', return_value=types.SimpleNamespace(st_mode=0o700)), \
             patch.object(update.os, 'geteuid', return_value=0), \
             patch.object(update.socket, 'gethostname', return_value='glmdch'), \
             patch.object(update, 'install_review_packet', return_value=True), \
             patch.object(update, 'invoke', side_effect=[
                 {'status': 'PREPARED_REVIEWED_API_WEB_NO_DEPLOYMENT'},
                 {'status': 'DUAL_API_WEB_APPLIED'}]) as invoke:
            result = update.main(['--run-reviewed', '/root/review.json'])
            self.assertEqual('DUAL_API_WEB_APPLIED', result['status'])
            self.assertEqual(['--prepare-reviewed', '--apply-supervised'],
                             [call.args[1] for call in invoke.call_args_list])
            invoke.reset_mock()
            invoke.side_effect = update.Blocked('PREPARE_FAILED')
            with self.assertRaises(update.Blocked):
                update.main(['--run-reviewed', '/root/review.json'])
            self.assertEqual(1, invoke.call_count)



class ExpiredPreparedArchiveTests(unittest.TestCase):
    """No Docker/SSH/network: pure expired-prepared preconditions and archive."""
    def setUp(self):
        self.sha = SHA
        self.digest = DIGEST
        self.baseline = {'api': {'image_id': 'sha256:' + 'd' * 64},
                         'web': {'image_id': 'sha256:' + 'e' * 64}}
        self.prepared = dict(
            status='PREPARED_API_WEB_SIGNATURE_VERIFIED_NO_DEPLOYMENT',
            source_sha=SHA, source_asset_sha256=DIGEST,
            schema_mode='support00_postdb', review_mode='single_operator_qa',
            images_built=True, services_unchanged=True, may_apply=False,
            baseline=self.baseline, api_image_id='sha256:' + 'f' * 64,
            web_image_id='sha256:' + 'b' * 64)
        self.review = dict(source_sha=SHA, release_asset_sha256=DIGEST,
                           reviewed_at=NOW - 2000)
        self.post = dict(source_sha=SHA, release_asset_sha256=DIGEST,
                         approved_at=NOW - 2000, review_mode='single_operator_qa')
        self.cut = dict(target_sha=SHA, release_asset_sha256=DIGEST,
                        nonce='c' * 64, issued_at=NOW - 2000,
                        expires_at=NOW - 200, operator_reviewed=True,
                        scope='LOCAL_SUPERVISION_MATCH_ONLY_NO_APPLY',
                        action='first-qa-api-web-supervised',
                        environment='QA_SYNTHETIC')
        self.journals = [{'status': 'APPLIED', 'source_sha': 'd' * 40}]

    def contract(self, **changes):
        params = dict(sha=SHA, digest=DIGEST, baseline=self.baseline,
                      now=NOW, journals=self.journals, nonce_consumed=False)
        params.update(changes)
        return update.expired_prepared_archive_contract(
            self.prepared, self.review, self.post, self.cut, **params)

    def test_unfinished_archive_marker_blocks_all_followup_actions(self):
        with tempfile.TemporaryDirectory() as td:
            state = Path(td)
            e = types.SimpleNamespace(STATE=state)
            marker = state / 'expired-prepared-archive-pending.json'
            marker.write_text('{"status":"ARCHIVE_INCOMPLETE_NO_DEPLOYMENT"}')
            with self.assertRaisesRegex(update.Blocked,
                                        'RECOVERY_ARCHIVE_PARTIAL_REQUIRES_RECONCILIATION'):
                update.require_reconciled_archive(e)
            marker.unlink()
            marker.symlink_to(state / 'missing-intent')
            with self.assertRaisesRegex(update.Blocked,
                                        'RECOVERY_ARCHIVE_PARTIAL_REQUIRES_RECONCILIATION'):
                update.require_reconciled_archive(e)
            marker.unlink()
            update.require_reconciled_archive(e)

    def test_only_fully_expired_target_with_unconsumed_nonce_is_archivable(self):
        self.assertTrue(self.contract())
        self.cut['expires_at'] = NOW + 1
        with self.assertRaises(update.Blocked):
            self.contract()
        self.cut['expires_at'] = NOW - 200
        self.review['reviewed_at'] = NOW - 1799
        with self.assertRaises(update.Blocked):
            self.contract()
        self.review['reviewed_at'] = NOW - 2000
        with self.assertRaises(update.Blocked):
            self.contract(nonce_consumed=True)

    def test_foreign_sha_digest_unexpected_mode_and_baseline_are_blocked(self):
        for key, bad in [('source_sha', 'd' * 40),
                         ('source_asset_sha256', 'sha256:' + 'e' * 64),
                         ('schema_mode', 'member_history_postdb'),
                         ('review_mode', 'independent_dba'),
                         ('status', 'APPLIED'),
                         ('images_built', False),
                         ('services_unchanged', False),
                         ('may_apply', True),
                         ('baseline', {})]:
            original = self.prepared[key]
            self.prepared[key] = bad
            with self.subTest(key=key), self.assertRaises(update.Blocked):
                self.contract()
            self.prepared[key] = original
        for object_, key, bad in [
                (self.review, 'source_sha', 'd' * 40),
                (self.review, 'release_asset_sha256', 'sha256:' + 'e' * 64),
                (self.post, 'approved_at', NOW - 1),
                (self.post, 'review_mode', 'automatic'),
                (self.cut, 'nonce', 'unsafe'),
                (self.cut, 'operator_reviewed', False),
                (self.cut, 'action', 'apply_everything'),
                (self.cut, 'environment', 'PRODUCTION')]:
            previous = object_[key]
            object_[key] = bad
            with self.subTest(field=key), self.assertRaises(update.Blocked):
                self.contract()
            object_[key] = previous

    def test_pending_or_target_journal_is_never_treated_as_completed(self):
        for journal in ({'status': 'PENDING', 'source_sha': 'd' * 40},
                        {'status': 'ROLLED_BACK', 'source_sha': 'd' * 40},
                        {'status': 'APPLIED', 'source_sha': SHA}):
            with self.subTest(journal=journal), self.assertRaises(update.Blocked):
                self.contract(journals=[journal])

    def test_archive_preserves_bytes_and_never_runs_deployment(self):
        import json
        from unittest.mock import Mock
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            state = root / 'state'
            state.mkdir()
            sensitive = root / 'review.json'
            post = root / 'post.json'
            approval_path = root / 'approval.json'
            self.prepared['source_sha'] = SHA
            for path, value in ((state / 'prepared.json', self.prepared),
                                (sensitive, self.review), (post, self.post),
                                (approval_path, self.cut),
                                (state / ('dual-' + 'd' * 40 + '.json'), self.journals[0])):
                path.write_text(json.dumps(value, sort_keys=True))
            before = {p.name: p.read_bytes() for p in
                      (state / 'prepared.json', sensitive, post, approval_path)}
            live = {name: ['id', self.baseline[name]['image_id'], 'running',
                           None, None, None, None, 'base-compose.json']
                    for name in ('api', 'web')}
            def docker(cmd):
                if cmd[0:2] != ['image', 'inspect']:
                    raise AssertionError('unexpected docker command')
                if cmd[2:4] == ['--format', '{{.Id}}']:
                    return cmd[-1]
                if 'org.opencontainers.image.revision' in cmd[3]:
                    return SHA if cmd[-1] in (self.prepared['api_image_id'],
                                              self.prepared['web_image_id']) else 'd' * 40
                raise AssertionError('unknown inspect format')
            adapter = types.SimpleNamespace(docker=docker, metadata=lambda: live)
            build = types.SimpleNamespace(snapshot=lambda _: self.baseline)
            approval_mod = types.SimpleNamespace(APPROVAL=approval_path)
            core_mod = types.SimpleNamespace(TARGETS=['api', 'web'])
            e = types.SimpleNamespace(
                STATE=state, REVIEW=sensitive, SINGLE_OPERATOR_REVIEW=post,
                WORKDIR=root,
                single_operator_runtime=lambda _: None,
                reviewed_layers=lambda *args: None,
                private_json=lambda p: json.loads(p.read_text()),
                health=lambda source: source == 'd' * 40)
            args = types.SimpleNamespace(source=SHA, digest=DIGEST,
                                         operator_name='soporte@glmdch')
            modules = [core_mod, build, approval_mod, None, None, adapter, None, None]
            with patch.object(update, 'invoke', side_effect=AssertionError('must not apply')), \
                 patch.object(update.time, 'time', return_value=NOW):
                result = update.archive_expired_prepared(e, args, modules)
            self.assertEqual('EXPIRED_PREPARED_ARCHIVED_NO_DEPLOYMENT', result['status'])
            archives = list(state.glob('review-archive-*'))
            self.assertEqual(len(archives), 1)
            self.assertEqual('EXPIRED_PREPARED_ARCHIVED_NO_DEPLOYMENT',
                json.loads((archives[0] / 'expired-prepared-archive.json').read_text())['status'])
            for name, bytes_before in before.items():
                self.assertEqual(bytes_before, (archives[0] / name).read_bytes())
            self.assertFalse((state / 'prepared.json').exists())
            self.assertFalse((state / 'expired-prepared-archive-pending.json').exists())
            self.assertTrue((state / ('dual-' + 'd' * 40 + '.json')).exists())

            # Recreate the same expired prepared for an adversarial failed
            # second rename. A normal Python exception must restore all
            # original bytes and journals without leaving a fake receipt.
            archive = archives[0]
            (archive / 'expired-prepared-archive.json').unlink()
            originals = (state / 'prepared.json', sensitive, post, approval_path)
            for path in originals:
                (archive / path.name).rename(path)
            archive.rmdir()
            normal_rename = Path.rename
            failure = {'injected': False}

            def fail_second_move(path, destination):
                if path == sensitive and not failure['injected']:
                    failure['injected'] = True
                    raise OSError('synthetic archive rename failure')
                return normal_rename(path, destination)

            with patch.object(Path, 'rename', new=fail_second_move), \
                 patch.object(update.time, 'time', return_value=NOW), \
                 patch.object(update, 'invoke', side_effect=AssertionError('must not apply')):
                with self.assertRaisesRegex(OSError, 'synthetic archive rename failure'):
                    update.archive_expired_prepared(e, args, modules)
            self.assertTrue(failure['injected'])
            self.assertFalse(list(state.glob('review-archive-*')))
            self.assertFalse((state / 'expired-prepared-archive-pending.json').exists())
            for path in originals:
                self.assertEqual(before[path.name], path.read_bytes())
            self.assertTrue((state / ('dual-' + 'd' * 40 + '.json')).exists())

            # Failure on the FINAL state-directory fsync, after a durable
            # receipt and intent-marker unlink, is *past the commit boundary*.
            # Do not roll four already-archived approvals back or delete
            # their archived proof. The reported result must be fail-closed.
            normal_sync = update.os.fsync
            post_commit_injected = {'yes': False}

            def fail_final_state_sync(fd):
                if (not (state / 'expired-prepared-archive-pending.json').exists()
                        and list(state.glob('review-archive-*/expired-prepared-archive.json'))):
                    post_commit_injected['yes'] = True
                    raise OSError('synthetic power-loss durability uncertainty')
                return normal_sync(fd)

            with patch.object(update.os, 'fsync', side_effect=fail_final_state_sync), \
                 patch.object(update.time, 'time', return_value=NOW), \
                 patch.object(update, 'invoke', side_effect=AssertionError('must not apply')):
                with self.assertRaisesRegex(
                        update.Blocked, 'RECOVERY_ARCHIVE_COMMIT_SYNC_UNCERTAIN'):
                    update.archive_expired_prepared(e, args, modules)
            self.assertTrue(post_commit_injected['yes'])
            archives = list(state.glob('review-archive-*'))
            self.assertEqual(1, len(archives))
            self.assertEqual('EXPIRED_PREPARED_ARCHIVED_NO_DEPLOYMENT',
                json.loads((archives[0] / 'expired-prepared-archive.json').read_text())['status'])
            for path in originals:
                self.assertFalse(path.exists())
                self.assertEqual(before[path.name],
                                 (archives[0] / path.name).read_bytes())
            self.assertFalse((state / 'expired-prepared-archive-pending.json').exists())
            self.assertTrue((state / ('dual-' + 'd' * 40 + '.json')).exists())


class InterruptedArchiveInspectionTests(unittest.TestCase):
    """No Docker/SSH: inspect a durable crash marker and 4 preserved records."""

    def setUp(self):
        import hashlib
        import json
        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        self.state = root / 'state'
        self.state.mkdir(mode=0o700)
        self.paths = (self.state / 'prepared.json', root / 'review.json',
                      root / 'post.json', root / 'approval.json')
        self.approval = types.SimpleNamespace(APPROVAL=self.paths[3])
        self.entry = types.SimpleNamespace(
            STATE=self.state, REVIEW=self.paths[1],
            SINGLE_OPERATOR_REVIEW=self.paths[2],
            trusted=lambda path, directory=False: (
                self.assertTrue(path.is_dir()) if directory else None),
            private_json=lambda p: json.loads(p.read_text()))
        for index, p in enumerate(self.paths):
            p.write_text(json.dumps({'ordinal': index}, sort_keys=True))
        self.before = {p.name: p.read_bytes() for p in self.paths}
        self.hashes = {name: hashlib.sha256(data).hexdigest()
                       for name, data in self.before.items()}
        self.archive = self.state / ('review-archive-' + 'e' * 24)
        self.archive.mkdir(mode=0o700)
        self.archive.chmod(0o700)
        self.marker = self.state / 'expired-prepared-archive-pending.json'
        self.marker.write_text(json.dumps({
            'status': 'ARCHIVE_INCOMPLETE_NO_DEPLOYMENT',
            'source_sha': SHA, 'source_asset_sha256': DIGEST,
            'archive_name': self.archive.name,
            'files_sha256': self.hashes}, sort_keys=True))

    def tearDown(self):
        self.tmp.cleanup()

    def inspect(self):
        return update.inspect_pending_archive(self.entry, self.approval)

    def assert_immutable(self, result, expected, originals, archives):
        self.assertEqual(expected, result['status'])
        self.assertIs(result['may_apply'], False)
        self.assertIs(result['may_reconcile_automatically'], False)
        self.assertEqual(originals, result['original_files'])
        self.assertEqual(archives, result['archived_files'])
        self.assertTrue(self.marker.is_file())
        for path in self.paths:
            stored = path if path.exists() else self.archive / path.name
            self.assertEqual(self.before[path.name], stored.read_bytes())

    def move(self, *indexes):
        for index in indexes:
            self.paths[index].rename(self.archive / self.paths[index].name)

    def receipt(self):
        import json
        receipt = {'status': 'EXPIRED_PREPARED_ARCHIVED_NO_DEPLOYMENT',
                   'source_sha': SHA, 'source_asset_sha256': DIGEST,
                   'files_sha256': self.hashes, 'operator': 'soporte@glmdch'}
        (self.archive / 'expired-prepared-archive.json').write_text(
            json.dumps(receipt, sort_keys=True))

    def test_absent_marker_does_not_claim_archive_complete(self):
        self.marker.unlink()
        result = self.inspect()
        self.assertEqual('NO_PENDING_ARCHIVE_NOT_A_RECOVERY_AUTHORIZATION',
                         result['status'])
        self.assertIs(result['may_apply'], False)

    def test_before_first_move_is_blocked_for_manual_reconciliation(self):
        self.assert_immutable(self.inspect(),
                              'ARCHIVE_NOT_MOVED_MANUAL_RECONCILIATION', 4, 0)

    def test_partial_move_is_classified_without_restoring_or_deploying(self):
        self.move(0, 1)
        self.assert_immutable(self.inspect(),
                              'ARCHIVE_PARTIALLY_MOVED_MANUAL_RECONCILIATION', 2, 2)
        with self.assertRaises(update.Blocked):
            update.require_reconciled_archive(self.entry)

    def test_all_moved_but_receipt_not_persisted(self):
        self.move(0, 1, 2, 3)
        self.assert_immutable(self.inspect(),
                              'ARCHIVE_ALL_MOVED_NO_RECEIPT_MANUAL_RECONCILIATION',
                              0, 4)

    def test_all_moved_with_valid_receipt_and_stale_marker(self):
        self.move(0, 1, 2, 3)
        self.receipt()
        self.assert_immutable(self.inspect(),
                              'ARCHIVE_RECORDED_PENDING_MARKER_MANUAL_RECONCILIATION',
                              0, 4)

    def test_receipt_in_incomplete_archive_blocks(self):
        self.move(0, 1)
        self.receipt()
        with self.assertRaisesRegex(update.Blocked,
                                    'RECOVERY_RECEIPT_WITH_PARTIAL_FILES'):
            self.inspect()

    def test_tampered_files_missing_files_and_collisions_fail_closed(self):
        self.paths[0].write_text('{"tampered":true}')
        with self.assertRaisesRegex(update.Blocked, 'RECOVERY_ARCHIVE_HASH_MISMATCH'):
            self.inspect()
        self.paths[0].write_bytes(self.before[self.paths[0].name])
        self.paths[0].unlink()
        with self.assertRaisesRegex(update.Blocked,
                                    'RECOVERY_DUPLICATE_OR_MISSING_EVIDENCE'):
            self.inspect()
        self.paths[0].write_bytes(self.before[self.paths[0].name])
        self.move(0)
        self.paths[0].write_bytes(self.before[self.paths[0].name])
        with self.assertRaisesRegex(update.Blocked,
                                    'RECOVERY_DUPLICATE_OR_MISSING_EVIDENCE'):
            self.inspect()

    def test_marker_symlink_or_bad_archive_and_forged_receipt_fail_closed(self):
        self.marker.unlink()
        self.marker.symlink_to(self.archive / 'absent')
        with self.assertRaises((ValueError, OSError, update.Blocked)):
            self.inspect()
        self.marker.unlink()
        import json
        marker = {'status': 'ARCHIVE_INCOMPLETE_NO_DEPLOYMENT',
                  'source_sha': SHA, 'source_asset_sha256': DIGEST,
                  'archive_name': '../bad', 'files_sha256': self.hashes}
        self.marker.write_text(json.dumps(marker))
        with self.assertRaisesRegex(update.Blocked, 'RECOVERY_PENDING_MARKER_INVALID'):
            self.inspect()
        marker['archive_name'] = self.archive.name
        self.marker.write_text(json.dumps(marker))
        self.move(0, 1, 2, 3)
        self.receipt()
        receipt_path = self.archive / 'expired-prepared-archive.json'
        claim = json.loads(receipt_path.read_text())
        claim['operator'] = 'untrusted'
        receipt_path.write_text(json.dumps(claim))
        with self.assertRaisesRegex(update.Blocked, 'RECOVERY_ARCHIVE_RECEIPT_INVALID'):
            self.inspect()


class RepeatedLayersTests(unittest.TestCase):
    def setUp(self):
        self.root = entry.WORKDIR
        self.layers = {'api': [str(self.root / 'compose.recovery.json'),
            '/opt/centenario/qa-api-refresh/api-' + 'f' * 40 + '.json',
            '/etc/pmgm/qa754-identity-overlay.stage.json'],
            'web': [str(self.root / 'compose.recovery.json'),
                    '/opt/centenario/qa-auto-lite/web-' + 'e' * 64 + '.json']}
        self.records = {}
        for sha, image in (('a' * 40, 'b' * 64), ('c' * 40, 'd' * 64)):
            images = {}
            for n in ('api', 'web'):
                path = entry.STATE / ('qa525-' + n + '-' + sha + '-' + image + '.json')
                self.layers[n].append(str(path))
                images[n] = 'sha256:' + image
                self.records[path] = {'services': {n: {'image': images[n]}}}
            self.records[entry.STATE / ('dual-' + sha + '.json')] = {
                'source_sha': sha, 'status': 'APPLIED', 'new_images': images}

    def test_two_successive_updates_preserve_all_identity_layers(self):
        with patch.object(entry, 'private_json', side_effect=lambda p: self.records[p]):
            answer = entry.reviewed_layers(core, self.layers, self.root)
        self.assertEqual(tuple(self.layers['api']), answer['api'])
        args = core.compose_args(str(self.root), answer['api'], '/tmp/new-image.json', 'api')
        self.assertIn('/etc/pmgm/qa754-identity-overlay.stage.json', args)
        self.assertEqual(len(self.layers['api']) + 1, args.count('--file'))

    def test_extra_non_image_config_and_incomplete_journal_are_rejected(self):
        p = Path(self.layers['api'][-1])
        self.records[p]['services']['api']['environment'] = {'unsafe': 'true'}
        with patch.object(entry, 'private_json', side_effect=lambda p: self.records[p]):
            with self.assertRaises(entry.Blocked):
                entry.reviewed_layers(core, self.layers, self.root)
        del self.records[p]['services']['api']['environment']
        self.records[entry.STATE / ('dual-' + 'c' * 40 + '.json')]['status'] = 'PENDING'
        with patch.object(entry, 'private_json', side_effect=lambda p: self.records[p]):
            with self.assertRaises(entry.Blocked):
                entry.reviewed_layers(core, self.layers, self.root)

    def test_unknown_overlay_or_removed_identity_is_rejected(self):
        for changed in ({**self.layers, 'api': self.layers['api'] + ['/tmp/evil.json']},
                        {**self.layers, 'api': self.layers['api'][:2] + self.layers['api'][3:]}):
            with patch.object(entry, 'private_json', side_effect=lambda p: self.records[p]):
                with self.assertRaises(Exception):
                    entry.reviewed_layers(core, changed, self.root)


class MigrationTests(unittest.TestCase):
    def record(self):
        return dict(source_sha=SHA, release_asset_sha256=DIGEST, reviewed_at=NOW - 10,
            expires_at=NOW + 1000, nonce='c' * 64, operator_reviewed=True,
            review_mode='single_operator_qa', technical_review_reference=migration.SPONSOR_REFERENCE,
            sponsor_approval_reference=migration.SPONSOR_REFERENCE,
            scope=migration.SCOPE, g6={'g6_offhost_sha256_verified': True})

    def test_only_exact_cut_scope_fresh_authority_and_recovery_are_accepted(self):
        source = {'source_sha': SHA, 'release_asset_sha256': DIGEST}
        migration.approval_contract(self.record(), source, NOW)
        for changes in ({'source_sha': 'd' * 40}, {'scope': 'all_migrations'},
                        {'review_mode': 'automatic'}, {'operator_reviewed': False},
                        {'expires_at': NOW - 1}, {'reviewed_at': NOW + 1},
                        {'nonce': 'not-a-nonce'}, {'g6': {'g6_offhost_sha256_verified': False}}):
            record = dict(self.record(), **changes)
            with self.assertRaises(migration.Blocked):
                migration.approval_contract(record, source, NOW)

    def test_container_has_no_ports_mounts_privileges_or_secrets_in_argv(self):
        args = migration.run_arguments(DIGEST, 'c' * 64, '/root/private/migration.env', 'd' * 64)
        self.assertIn('--read-only', args)
        self.assertIn('no-new-privileges', args)
        self.assertIn('--rm', args)
        self.assertNotIn('--privileged', args)
        self.assertNotIn('-p', args)
        self.assertNotIn('--volume', args)
        self.assertNotIn('--env', args)
        self.assertEqual(DIGEST, args[-1])

    def test_journal_is_private_exclusive_and_does_not_silently_overwrite(self):
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp) / 'journal.json'
            migration.write_new(p, {'status': 'PENDING'})
            self.assertEqual(0o600, p.stat().st_mode & 0o777)
            with self.assertRaises(FileExistsError):
                migration.write_new(p, {'status': 'APPLIED'})
            self.assertIn('PENDING', p.read_text())

    def test_wrong_host_never_imports_transport_or_starts_migration(self):
        with patch.object(migration.socket, 'gethostname', return_value='other'):
            with self.assertRaises(migration.Blocked):
                migration.main(['--migrate-reviewed'])


if __name__ == '__main__':
    unittest.main()
