import importlib.util
import io
import pathlib
import tarfile
import tempfile
import unittest

PATH = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa/qa525-autoweb-fetch.py"
SPEC = importlib.util.spec_from_file_location("qa525_autoweb_fetch_phase_a", PATH)
fetcher = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(fetcher)


class Qa525AutowebFetchPhaseATests(unittest.TestCase):
    def make_tar(self, entries):
        temp = tempfile.NamedTemporaryFile(delete=False)
        temp.close()
        with tarfile.open(temp.name, "w:") as archive:
            for name, payload in entries:
                info = tarfile.TarInfo(name)
                info.size = len(payload)
                info.mode = 0o600
                archive.addfile(info, io.BytesIO(payload))
        return pathlib.Path(temp.name)

    def test_qa525_autoweb_fetch_phase_a_accepts_exact_four_file_asset(self):
        p = self.make_tar([(n, (n + "\n").encode()) for n in sorted(fetcher.EXPECTED)])
        with tempfile.TemporaryDirectory() as cache:
            pathlib.Path(cache).chmod(0o700)
            members = fetcher._read_archive(str(p), cache)
            self.assertEqual(set(members), fetcher.EXPECTED)
            image_temp, image_sha = members["web-image.tar"]
            self.assertEqual(pathlib.Path(image_temp).read_bytes(), b"web-image.tar\n")
            pathlib.Path(image_temp).unlink()
            self.assertEqual(len(image_sha), 64)
        p.unlink()

    def test_qa525_autoweb_fetch_phase_a_rejects_extra_asset_member(self):
        p = self.make_tar([(n, b"x") for n in sorted(fetcher.EXPECTED)] + [("unexpected", b"x")])
        with tempfile.TemporaryDirectory() as cache:
            with self.assertRaisesRegex(fetcher.Stop, "FETCH_ASSET_CONTENTS_INVALID"):
                fetcher._read_archive(str(p), cache)
        p.unlink()

    def test_qa525_autoweb_fetch_phase_a_rejects_non_github_redirect_target(self):
        with self.assertRaisesRegex(fetcher.Stop, "FETCH_URL_HOST_INVALID"):
            fetcher._request(lambda *_: {}, "https://attacker.example/file")

    def test_qa525_autoweb_fetch_phase_a_requires_offline_verifier_before_network(self):
        class NoVerifier:
            def __call__(self, *_args, **_kwargs):
                raise AssertionError("network should not be called")
        policy = {"allowed_workflow_ref": {"workflow": fetcher.WORKFLOW,
                                            "source_repository_id": 123456}}
        with tempfile.TemporaryDirectory() as cache:
            pathlib.Path(cache).chmod(0o700)
            with self.assertRaisesRegex(fetcher.Stop, "FETCH_OFFLINE_VERIFIER_UNAVAILABLE"):
                fetcher.fetch(policy, cache, http=NoVerifier(), now=__import__("datetime").datetime.now(
                    __import__("datetime").timezone.utc))


if __name__ == "__main__":
    unittest.main()
