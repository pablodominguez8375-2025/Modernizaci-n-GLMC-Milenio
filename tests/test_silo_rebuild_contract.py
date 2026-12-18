"""Negative controls for the review-only rebuild pipeline, not S3 substitutes."""
import importlib.util
from pathlib import Path
from unittest.mock import patch
import unittest
import struct
import zlib
import test_silo_select_record_limit as select_limit

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('rebuild', ROOT / 'scripts/qa/rebuild-silo-candidate.py')
rebuild = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rebuild)


class SiloRebuildContractTests(unittest.TestCase):
    def setUp(self):
        self.addCleanup(patch.stopall)
        patch.object(rebuild, 'SERVER_BINARY', 'c' * 64).start()

    def test_unreviewed_server_hash_blocks_publication(self):
        with patch.object(rebuild, 'SERVER_BINARY', None), self.assertRaisesRegex(ValueError, 'review pending'):
            rebuild.fixed_component_vex({}, 'sha256:' + 'a' * 64)

    def test_scan_requires_known_main_module_and_correct_go_for_both_binaries(self):
        import copy
        inventory = {'Results': [
            {'Target': 'usr/bin/silo', 'Packages': [
                {'Name': 'stdlib', 'Version': 'v1.27.5'},
                {'Name': 'github.com/minio/minio', 'Version': rebuild.SERVER_PURL.rsplit('@', 1)[1]},
                {'Name': 'github.com/go-jose/go-jose/v4', 'Version': rebuild.SERVER_GO_JOSE_VERSION},
                {'Name': 'golang.org/x/net', 'Version': rebuild.XNET_SECURITY_FLOOR}]},
            {'Target': 'usr/bin/mcli', 'Packages': [
                {'Name': 'stdlib', 'Version': 'v1.27.5'},
                {'Name': 'golang.org/x/net', 'Version': rebuild.XNET_SECURITY_FLOOR}]},
        ]}
        rebuild.verify_go_inventory(inventory)
        for index, package in ((0, 0), (0, 1), (0, 2), (0, 3), (1, 0), (1, 1)):
            changed = copy.deepcopy(inventory)
            changed['Results'][index]['Packages'][package]['Version'] = '(devel)'
            with self.subTest(target=index, package=package), self.assertRaises(ValueError):
                rebuild.verify_go_inventory(changed)

    def test_xnet_security_floor_covers_both_binaries_without_scan_waiver(self):
        import copy
        inventory = {'Results': [
            {'Target': 'usr/bin/silo', 'Packages': [
                {'Name': 'stdlib', 'Version': 'v1.27.5'},
                {'Name': 'github.com/minio/minio', 'Version': rebuild.SERVER_VERSION},
                {'Name': 'github.com/go-jose/go-jose/v4', 'Version': rebuild.SERVER_GO_JOSE_VERSION},
                {'Name': 'golang.org/x/net', 'Version': 'v0.64.0'}]},
            {'Target': 'usr/bin/mcli', 'Packages': [
                {'Name': 'stdlib', 'Version': 'v1.27.5'},
                {'Name': 'golang.org/x/net', 'Version': 'v0.64.0'}]},
        ]}
        rebuild.verify_go_inventory(inventory)
        for target in (0, 1):
            for version in ('v0.61.0', '(devel)', 'v0.0.0'):
                bad = copy.deepcopy(inventory)
                bad['Results'][target]['Packages'][-1]['Version'] = version
                with self.subTest(target=target, version=version), self.assertRaisesRegex(
                        ValueError, 'unsafe or missing golang.org/x/net'):
                    rebuild.verify_go_inventory(bad)
            bad = copy.deepcopy(inventory)
            bad['Results'][target]['Packages'].pop()
            with self.subTest(target=target, version='missing'), self.assertRaises(ValueError):
                rebuild.verify_go_inventory(bad)
            bad = copy.deepcopy(inventory)
            bad['Results'][target]['Packages'].append(
                {'Name': 'golang.org/x/net', 'Version': 'v0.64.0'})
            with self.subTest(target=target, version='duplicate'), self.assertRaises(ValueError):
                rebuild.verify_go_inventory(bad)
        scan = {'Results': [{'Target': 'usr/bin/mcli', 'Vulnerabilities': [
            {'Severity': 'HIGH', 'VulnerabilityID': 'CVE-2026-78661',
             'PkgName': 'golang.org/x/net', 'InstalledVersion': 'v0.61.0',
             'FixedVersion': '0.64.0'}]}]}
        self.assertEqual(len(rebuild.blocking_findings(scan)), 1)

    def test_both_source_builds_require_pinned_authenticated_go_module_fix(self):
        docker = (ROOT / 'infrastructure/silo/Dockerfile.qa-rebuild').read_text()
        self.assertEqual(docker.count('go get golang.org/x/net@v0.64.0'), 2)
        self.assertEqual(docker.count('test "$(go env GOSUMDB)" = sum.golang.org'), 2)
        self.assertEqual(docker.count('go mod verify'), 2)
        self.assertEqual(
            docker.count("go list -m -f '{{.Version}}' golang.org/x/net"), 2)
        self.assertIn('go build -mod=readonly', docker)
        self.assertIn('FROM scratch', docker)
        self.assertNotIn('--ignore-unfixed', docker)

    def test_scanner_download_502_503_504_retries_only_twice(self):
        import urllib.error
        def transient(code):
            return urllib.error.HTTPError('https://scanner.invalid/private', code, 'gateway',
                                          {'Authorization': 'private'}, None)
        series = iter([transient(504), transient(503), b'pinned-scanner-bytes'])
        calls, waits = [], []
        def fetch(url, maximum):
            calls.append((url, maximum))
            result = next(series)
            if isinstance(result, Exception):
                raise result
            return result
        data = rebuild.fetch_pinned_scanner_bytes(
            fetch, 'https://scanner.invalid/download', sleeper=waits.append)
        self.assertEqual(data, b'pinned-scanner-bytes')
        self.assertEqual(len(calls), 3)
        self.assertEqual([1, 3], waits)
        self.assertEqual([128 * 1024 * 1024] * 3,
                         [maximum for _, maximum in calls])

    def test_scanner_download_non_transient_status_never_retries(self):
        import urllib.error
        for status in (400, 401, 403, 404, 409, 429, 500):
            calls, waits = [], []
            def fetch(url, maximum):
                calls.append(status)
                raise urllib.error.HTTPError('https://scanner.invalid/secret', status,
                                            'not allowed', None, None)
            with self.subTest(status=status), self.assertRaises(urllib.error.HTTPError):
                rebuild.fetch_pinned_scanner_bytes(fetch, 'https://scanner.invalid',
                                                  sleeper=waits.append)
            self.assertEqual(calls, [status])
            self.assertEqual(waits, [])

    def test_scanner_download_exhausted_504_is_still_failed_closed(self):
        import urllib.error
        calls, waits = [], []
        def fetch(url, maximum):
            calls.append(maximum)
            raise urllib.error.HTTPError('https://scanner.invalid/secret', 504,
                                        'upstream timeout', None, None)
        with self.assertRaises(urllib.error.HTTPError) as exc:
            rebuild.fetch_pinned_scanner_bytes(fetch, 'https://scanner.invalid',
                                              sleeper=waits.append)
        self.assertEqual(exc.exception.code, 504)
        self.assertEqual(len(calls), 3)
        self.assertEqual(waits, [1, 3])
        self.assertEqual(rebuild.failure_details(exc.exception),
                         {'type': 'HTTPError', 'http_status': 504})

    def test_failure_details_do_not_disclose_urls_or_headers(self):
        import urllib.error
        error = urllib.error.HTTPError('https://private.invalid/token', 403, 'secret', {'Authorization': 'secret'}, None)
        self.assertEqual({'type': 'HTTPError', 'http_status': 403}, rebuild.failure_details(error))

    def test_missing_fix_ancestry_blocks_before_binary_or_network_access(self):
        import subprocess
        with patch.object(rebuild, 'check_source'), patch.object(rebuild.subprocess, 'run',
                return_value=subprocess.CompletedProcess([], 1)), patch.object(rebuild.subprocess, 'check_output') as inspect:
            with self.assertRaisesRegex(ValueError, 'inherit the fix'):
                rebuild.server_patch_evidence('sha256:'+'a'*64, Path('/unused'), Path('/pinned'))
            inspect.assert_not_called()

    def test_offline_triage_binds_git_blob_and_rebuilt_binary(self):
        import hashlib, subprocess, tempfile
        content = b'const maxCharsPerRecord = 1 << 20; errOverMaxRecordSize'
        blob = hashlib.sha1(b'blob '+str(len(content)).encode()+b'\0'+content).hexdigest()
        with tempfile.TemporaryDirectory() as tmp, patch.object(rebuild, 'check_source'), \
                patch.object(rebuild, 'SERVER_BLOBS', {'internal/s3select/json/preader.go': blob}), \
                patch.object(rebuild.subprocess, 'run', return_value=subprocess.CompletedProcess([], 0)), \
                patch.object(rebuild.subprocess, 'check_output', side_effect=[content, rebuild.VENDOR_SERVER_BINARY+'  /usr/bin/silo', 'c'*64+'  /usr/bin/silo']):
            output = Path(tmp)
            (output/'vendor-attestation.json').write_text(rebuild.VENDOR_SOURCE)
            evidence = rebuild.server_patch_evidence('sha256:'+'a'*64, output, Path('/pinned'))
            self.assertEqual('c'*64, evidence['server_binary_sha256'])
            self.assertFalse(evidence['server_binary_preserved'])
            self.assertTrue(evidence['fix_ancestry_verified'])

    def test_export_builds_only_immutable_git_archive(self):
        import io, tarfile, tempfile, hashlib
        data = io.BytesIO()
        with tarfile.open(fileobj=data, mode='w') as archive:
            item = tarfile.TarInfo('main.go')
            item.size = 6
            archive.addfile(item, io.BytesIO(b'pinned'))
        raw = data.getvalue()
        with tempfile.TemporaryDirectory() as tmp, patch.object(rebuild, 'check_source', return_value=hashlib.sha256(raw).hexdigest()), patch.object(rebuild.subprocess, 'check_output', return_value=raw):
            target = Path(tmp)/'source'
            rebuild.export_source(Path('/checkout'), 'a'*40, target)
            self.assertEqual(b'pinned', (target/'main.go').read_bytes())
            self.assertEqual(['main.go'], [p.name for p in target.iterdir()])

    def test_source_change_between_validation_and_export_blocks(self):
        import tempfile
        with tempfile.TemporaryDirectory() as tmp, patch.object(rebuild, 'check_source', return_value='a'*64), patch.object(rebuild.subprocess, 'check_output', return_value=b'changed'):
            with self.assertRaisesRegex(ValueError, 'archive changed'):
                rebuild.export_source(Path('/checkout'), 'a'*40, Path(tmp)/'source')

    def test_ignored_checkout_file_never_enters_build_context(self):
        import subprocess, tempfile
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp)/'repo'
            source.mkdir()
            def git(*args):
                return subprocess.check_output(['git', '-C', str(source), *args], stderr=subprocess.DEVNULL)
            git('init')
            git('config', 'user.name', 'Synthetic test')
            git('config', 'user.email', 'test@example.invalid')
            (source/'.gitignore').write_text('local-only.txt\n')
            (source/'main.go').write_text('package main\n')
            git('add', '.')
            git('commit', '-m', 'synthetic pinned source')
            commit = git('rev-parse', 'HEAD').decode().strip()
            (source/'local-only.txt').write_text('synthetic local data')
            target = Path(tmp)/'export'
            rebuild.export_source(source, commit, target)
            self.assertTrue((target/'main.go').is_file())
            self.assertFalse((target/'local-only.txt').exists())
            self.assertFalse((target/'.git').exists())

    def test_wrong_or_dirty_client_source_is_rejected_before_build(self):
        with patch.object(rebuild.subprocess, 'check_output', return_value='bad-sha'):
            with self.assertRaises(ValueError):
                rebuild.check_source(Path('/synthetic'))
        with patch.object(rebuild.subprocess, 'check_output', side_effect=[rebuild.CLIENT_SOURCE, b' M go.mod']):
            with self.assertRaises(ValueError):
                rebuild.check_source(Path('/synthetic'))

    def test_scan_is_fail_closed_and_retains_high_without_fixed_version(self):
        for data in ({}, {'Results': []}, {'Results': None}):
            with self.assertRaises(ValueError):
                rebuild.blocking_findings(data)
        scan = {'Results': [{'Target': 'server', 'Vulnerabilities': [
            {'VulnerabilityID': 'CVE-synthetic', 'Severity': 'HIGH', 'FixedVersion': None},
            {'VulnerabilityID': 'CVE-low', 'Severity': 'LOW'}]}]}
        rows = rebuild.blocking_findings(scan)
        self.assertEqual(1, len(rows))
        self.assertIsNone(rows[0]['FixedVersion'])

    def test_select_event_parser_verifies_crc_and_error_headers(self):
        headers = bytearray()
        for key, value in ((':message-type', 'error'), (':error-code', 'OverMaxRecordSize')):
            name, data = key.encode(), value.encode()
            headers.extend(bytes([len(name)]) + name + bytes([7]) + struct.pack('!H', len(data)) + data)
        prelude = struct.pack('!II', 16 + len(headers), len(headers))
        frame = prelude + struct.pack('!I', zlib.crc32(prelude)) + headers
        frame += struct.pack('!I', zlib.crc32(frame))
        self.assertEqual('OverMaxRecordSize', select_limit.select_events(frame)[0][':error-code'])
        for invalid in (b'', frame[:-1], frame[:-4] + bytes(4)):
            with self.assertRaises(ValueError):
                select_limit.select_events(invalid)

    def test_fixed_vex_rejects_unbound_binary_image_source_or_missing_regression(self):
        image = 'sha256:' + 'a' * 64
        evidence = {'vulnerability': 'CVE-2026-39414', 'source_commit': rebuild.SERVER_SOURCE,
                    'fix_commit': rebuild.SERVER_FIX, 'fix_ancestry_verified': True,
                    'server_binary_sha256': rebuild.SERVER_BINARY, 'candidate_image_id': image,
                    'server_binary_preserved': False,
              'vendor_server_binary_sha256': rebuild.VENDOR_SERVER_BINARY,
              'server_build_toolchain': 'go1.27.5', 'server_source_rebuilt': True,
                    'binary_regression': 'CSV_AND_JSON_LINES_COUNT_OVERSIZED_RECORDS_REJECTED',
                    'source_files': {k: {'git_blob': v} for k, v in rebuild.SERVER_BLOBS.items()}}
        vex = rebuild.fixed_component_vex(evidence, image)
        self.assertEqual('fixed', vex['statements'][0]['status'])
        self.assertEqual(rebuild.SERVER_PURL, vex['statements'][0]['products'][0]['@id'])
        self.assertEqual(1, len(vex['statements']))
        for field in ('source_commit', 'fix_commit', 'fix_ancestry_verified', 'server_binary_sha256',
                      'candidate_image_id', 'server_binary_preserved', 'binary_regression', 'source_files',
                      'vendor_server_binary_sha256', 'server_build_toolchain', 'server_source_rebuilt'):
            changed = dict(evidence)
            changed.pop(field)
            with self.subTest(field=field), self.assertRaises(ValueError):
                rebuild.fixed_component_vex(changed, image)
        with self.assertRaises(ValueError):
            rebuild.fixed_component_vex(evidence, 'latest')

    def test_rebuild_does_not_publish_or_override_active_compose(self):
        dockerfile = (ROOT / 'infrastructure/silo/Dockerfile.qa-rebuild').read_text()
        workflow = (ROOT / '.github/workflows/qa-silo-rebuild.yml').read_text()
        script = (ROOT / 'scripts/qa/rebuild-silo-candidate.py').read_text()
        self.assertIn('go build -mod=readonly', dockerfile)
        self.assertIn('GOTOOLCHAIN=local', dockerfile)
        self.assertIn('go1.27.5', dockerfile)
        self.assertIn('COPY --from=silo-build /out/silo', dockerfile)
        self.assertIn(rebuild.SERVER_SOURCE, dockerfile)
        self.assertIn(rebuild.SERVER_VERSION, dockerfile)
        self.assertIn('ref: ' + rebuild.SERVER_SOURCE, workflow)
        self.assertIn('--server-source artifacts/silo-source', workflow)
        self.assertIn('upgrade glibc glibc-common glibc-minimal-langpack pcre2 pcre2-syntax', dockerfile)
        self.assertIn('FROM scratch', dockerfile)
        self.assertNotIn('--push', script)
        self.assertNotIn('packages: write', workflow)
        self.assertNotIn('secrets.', workflow)
        self.assertNotIn('docker-compose.srv01', script)
        self.assertIn('--ignorefile', script)
        self.assertNotIn('--ignore-unfixed', script)
        self.assertIn('--vex', script)
        self.assertIn('unexpected VEX filtering', script)
        self.assertIn('test_silo_dotnet_sdk', script)


if __name__ == '__main__':
    unittest.main()