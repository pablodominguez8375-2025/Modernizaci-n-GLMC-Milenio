#!/usr/bin/env python3
"""Fetch and seal one QA525 auto-web candidate. Inactive library; never applies."""
import hashlib
import base64
import datetime as dt
import json
import os
import re
import stat
import tarfile
import tempfile
import urllib.parse
import urllib.error

REPO = "pablodominguez8375-2025/Modernizacion-GLMC-Centenario"
WORKFLOW = ".github/workflows/qa-release-envelope.yml@refs/heads/dev"
EXPECTED = {"envelope.json", "f4b-shadow.json", "sbom.json", "web-image.tar"}
SHA = re.compile(r"[0-9a-f]{40}\Z")
MAX_ASSET = 2 * 1024 * 1024 * 1024
MAX_ENVELOPE = 2 * 1024 * 1024
MAX_SBOM = 32 * 1024 * 1024
MAX_SHADOW = 4 * 1024 * 1024
REDIRECTS = frozenset({301, 302, 303, 307, 308})
ALLOWED_HOSTS = frozenset({"api.github.com", "github.com", "objects.githubusercontent.com",
                           "release-assets.githubusercontent.com"})


class Stop(Exception):
    """Closed public rejection code; response bodies and host paths stay private."""


def _validate_url(url):
    try:
        p = urllib.parse.urlsplit(url)
        port = p.port
    except (TypeError, ValueError):
        raise Stop("FETCH_URL_INVALID") from None
    if (p.scheme != "https" or p.hostname not in ALLOWED_HOSTS or p.username is not None
            or p.password is not None or port not in (None, 443) or p.fragment):
        raise Stop("FETCH_URL_INVALID")
    return url


def _close(response):
    stream = response.get("stream") if type(response) is dict else None
    close = getattr(stream, "close", None)
    if callable(close):
        try:
            close()
        except Exception:
            pass


def _request(http, url, headers=None):
    """HTTP port must not follow redirects; each hop is revalidated here."""
    headers = dict(headers or {})
    for _ in range(4):
        _validate_url(url)
        try:
            response = http(url, headers)
        except Exception:
            raise Stop("FETCH_NETWORK_FAILED") from None
        if type(response) is not dict or type(response.get("status")) is not int:
            raise Stop("FETCH_HTTP_RESPONSE_INVALID")
        response["headers"] = {str(k).lower(): str(v) for k, v in
                               (response.get("headers") or {}).items()}
        if response["status"] not in REDIRECTS:
            if getattr(response.get("stream"), "read", None) is None:
                raise Stop("FETCH_HTTP_RESPONSE_INVALID")
            return response
        location = response["headers"].get("location")
        _close(response)
        if type(location) is not str or not location:
            raise Stop("FETCH_REDIRECT_INVALID")
        try:
            url = urllib.parse.urljoin(url, location)
        except ValueError:
            raise Stop("FETCH_REDIRECT_INVALID") from None
        _validate_url(url)
    raise Stop("FETCH_REDIRECT_LIMIT")


def _read_limited(stream, maximum):
    data = bytearray()
    while True:
        chunk = stream.read(min(65536, maximum + 1 - len(data)))
        if not chunk:
            return bytes(data)
        data.extend(chunk)
        if len(data) > maximum:
            raise Stop("FETCH_RESPONSE_TOO_LARGE")


def _json(response, code, maximum=2 * 1024 * 1024):
    if response["status"] != 200:
        _close(response)
        raise Stop(code)
    try:
        value = json.loads(_read_limited(response["stream"], maximum).decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError):
        raise Stop(code) from None
    finally:
        _close(response)
    if type(value) is not dict:
        raise Stop(code)
    return value


def _cache_root(path):
    try:
        st = os.lstat(path)
    except OSError:
        raise Stop("FETCH_CACHE_UNAVAILABLE") from None
    if (not stat.S_ISDIR(st.st_mode) or stat.S_ISLNK(st.st_mode)
            or st.st_uid != os.geteuid() or stat.S_IMODE(st.st_mode) != 0o700):
        raise Stop("FETCH_CACHE_PERMISSIONS_INVALID")
    return os.path.realpath(path)


def _sha_file(path, maximum):
    digest = hashlib.sha256()
    size = 0
    with open(path, "rb") as source:
        while True:
            chunk = source.read(1024 * 1024)
            if not chunk:
                break
            size += len(chunk)
            if size > maximum:
                raise Stop("FETCH_ASSET_TOO_LARGE")
            digest.update(chunk)
    return digest.hexdigest(), size


def _read_archive(path, cache_root):
    try:
        if os.path.getsize(path) > MAX_ASSET:
            raise Stop("FETCH_ASSET_TOO_LARGE")
        with tarfile.open(path, "r:") as archive:
            members = archive.getmembers()
            if len(members) != 4 or {m.name for m in members} != EXPECTED:
                raise Stop("FETCH_ASSET_CONTENTS_INVALID")
            out = {}
            limits = {"envelope.json": MAX_ENVELOPE, "f4b-shadow.json": MAX_SHADOW,
                      "sbom.json": MAX_SBOM, "web-image.tar": MAX_ASSET}
            for member in members:
                if (member.issym() or member.islnk() or not member.isfile()
                        or member.size < 0 or member.size > limits[member.name]):
                    raise Stop("FETCH_ASSET_MEMBER_INVALID")
                stream = archive.extractfile(member)
                if stream is None:
                    raise Stop("FETCH_ASSET_MEMBER_INVALID")
                if member.name == "web-image.tar":
                    fd, image_temp = tempfile.mkstemp(prefix=".image-", dir=cache_root)
                    digest = hashlib.sha256()
                    seen = 0
                    try:
                        with os.fdopen(fd, "wb") as target:
                            while True:
                                chunk = stream.read(1024 * 1024)
                                if not chunk:
                                    break
                                seen += len(chunk)
                                if seen > member.size:
                                    raise Stop("FETCH_ASSET_MEMBER_INVALID")
                                digest.update(chunk)
                                target.write(chunk)
                            if seen != member.size:
                                raise Stop("FETCH_ASSET_MEMBER_INVALID")
                            target.flush()
                            os.fsync(target.fileno())
                        os.chmod(image_temp, 0o400)
                    except Exception:
                        try:
                            os.unlink(image_temp)
                        except OSError:
                            pass
                        raise
                    out[member.name] = (image_temp, digest.hexdigest())
                else:
                    data = stream.read(member.size + 1)
                    if len(data) != member.size:
                        raise Stop("FETCH_ASSET_MEMBER_INVALID")
                    out[member.name] = data
    except Stop:
        raise
    except (OSError, tarfile.TarError, EOFError):
        raise Stop("FETCH_ASSET_ARCHIVE_INVALID") from None
    return out


def fetch(policy, cache_dir, *, http, now):
    """Download candidate for current dev HEAD, validate signature offline, then seal.

    The HTTP adapter must implement callable `(url, headers) -> {status, headers,
    stream}` and must not follow redirects. Workflow identity and source repository ID come only from the
    verified Sponsor policy. The Sigstore adapter must verify offline against
    locally pinned trust roots.
    """
    if type(policy) is not dict:
        raise Stop("FETCH_POLICY_INVALID")
    workflow = policy.get("allowed_workflow_ref")
    if type(workflow) is not dict or workflow.get("workflow") != WORKFLOW:
        raise Stop("FETCH_WORKFLOW_PIN_INVALID")
    if type(workflow.get("source_repository_id")) is not int or workflow["source_repository_id"] < 1:
        raise Stop("FETCH_REPOSITORY_PIN_INVALID")
    if not callable(http) or not callable(getattr(http, "verify_sigstore_offline", None)):
        raise Stop("FETCH_OFFLINE_VERIFIER_UNAVAILABLE")
    if type(now) is not dt.datetime or now.tzinfo is None or now.utcoffset() != dt.timedelta(0):
        raise Stop("FETCH_TIME_INVALID")
    try:
        start = dt.datetime.fromisoformat(policy["valid_from"].replace("Z", "+00:00"))
        end = dt.datetime.fromisoformat(policy["expires_at"].replace("Z", "+00:00"))
    except (KeyError, AttributeError, TypeError, ValueError):
        raise Stop("FETCH_POLICY_TIME_INVALID") from None
    if not start <= now < end:
        raise Stop("FETCH_POLICY_NOT_CURRENT")
    root = _cache_root(cache_dir)
    head = _json(_request(http, f"https://api.github.com/repos/{REPO}/commits/dev"),
                 "FETCH_HEAD_UNAVAILABLE")
    sha = head.get("sha")
    if type(sha) is not str or SHA.fullmatch(sha) is None:
        raise Stop("FETCH_HEAD_INVALID")
    release = _json(_request(http, f"https://api.github.com/repos/{REPO}/releases/tags/qa-autoweb-{sha}"),
                    "FETCH_RELEASE_UNAVAILABLE")
    assets = release.get("assets")
    if type(assets) is not list or len(assets) != 1:
        raise Stop("FETCH_ASSET_CARDINALITY_INVALID")
    asset = assets[0]
    if (type(asset) is not dict or asset.get("name") != f"qa-autoweb-{sha}.tar"
            or type(asset.get("digest")) is not str
            or not re.fullmatch(r"sha256:[0-9a-f]{64}", asset["digest"])
            or type(asset.get("size")) is not int or not 0 < asset["size"] <= MAX_ASSET
            or type(asset.get("browser_download_url")) is not str):
        raise Stop("FETCH_ASSET_METADATA_INVALID")
    url = asset["browser_download_url"]
    _validate_url(url)
    digest = asset["digest"].split(":", 1)[1]
    final = os.path.join(root, digest + ".tar")
    if os.path.exists(final):
        try:
            if not stat.S_ISREG(os.lstat(final).st_mode) or os.path.islink(final):
                raise Stop("FETCH_CACHE_OBJECT_INVALID")
            observed, size = _sha_file(final, MAX_ASSET)
            if size != asset["size"] or observed != digest:
                raise Stop("FETCH_CACHE_OBJECT_INVALID")
            orphan = os.path.join(root, "." + digest + ".part")
            if os.path.lexists(orphan):
                st = os.lstat(orphan)
                if (not stat.S_ISREG(st.st_mode) or st.st_uid != os.geteuid() or st.st_nlink != 1):
                    raise Stop("FETCH_RESUME_OBJECT_INVALID")
                os.unlink(orphan)
        except OSError:
            raise Stop("FETCH_CACHE_OBJECT_INVALID") from None
    else:
        part = os.path.join(root, "." + digest + ".part")
        offset = 0
        if os.path.exists(part):
            try:
                st = os.lstat(part)
                if (not stat.S_ISREG(st.st_mode) or stat.S_ISLNK(st.st_mode)
                        or st.st_uid != os.geteuid() or st.st_nlink != 1):
                    raise Stop("FETCH_RESUME_OBJECT_INVALID")
                offset = st.st_size
                if offset > MAX_ASSET:
                    raise Stop("FETCH_RESUME_TOO_LARGE")
            except OSError:
                raise Stop("FETCH_RESUME_OBJECT_INVALID") from None
        if offset == asset["size"]:
            observed, size = _sha_file(part, MAX_ASSET)
            if size != asset["size"] or observed != digest:
                raise Stop("FETCH_DIGEST_MISMATCH")
            try:
                os.link(part, final, follow_symlinks=False)
                os.unlink(part)
            except OSError:
                raise Stop("FETCH_CACHE_WRITE_FAILED") from None
        else:
            headers = {"Range": f"bytes={offset}-"} if offset else {}
            response = _request(http, url, headers)
            if offset:
                content_range = response["headers"].get("content-range")
                if (response["status"] != 206 or type(content_range) is not str
                        or not content_range.startswith(f"bytes {offset}-")):
                    _close(response)
                    raise Stop("FETCH_RESUME_UNSUPPORTED")
            elif response["status"] != 200:
                _close(response)
                raise Stop("FETCH_DOWNLOAD_FAILED")
            try:
                fd = os.open(part, os.O_WRONLY | os.O_CREAT | os.O_APPEND | getattr(os, "O_NOFOLLOW", 0), 0o600)
                with os.fdopen(fd, "ab") as f:
                    written = offset
                    while True:
                        chunk = response["stream"].read(1024 * 1024)
                        if not chunk:
                            break
                        written += len(chunk)
                        if written > MAX_ASSET or written > asset["size"]:
                            raise Stop("FETCH_DOWNLOAD_INVALID")
                        f.write(chunk)
                    f.flush()
                    os.fsync(f.fileno())
                digest_actual, part_size = _sha_file(part, MAX_ASSET)
                if digest_actual != digest or part_size != asset["size"]:
                    raise Stop("FETCH_DIGEST_MISMATCH")
                os.link(part, final, follow_symlinks=False)
                os.unlink(part)
                dfd = os.open(root, os.O_DIRECTORY)
                try:
                    os.fsync(dfd)
                finally:
                    os.close(dfd)
            except Stop:
                raise
            except FileExistsError:
                raise Stop("FETCH_CACHE_COLLISION") from None
            except OSError:
                raise Stop("FETCH_CACHE_WRITE_FAILED") from None
            finally:
                _close(response)
    # Attestation is independently fetched as a bundle and verified locally.
    att = _json(_request(http, f"https://api.github.com/repos/{REPO}/attestations/sha256:{digest}"),
                "FETCH_ATTESTATION_UNAVAILABLE")
    # Real GitHub shape: {"attestations": [{"bundle": {<Sigstore bundle JSON object>}, ...}, ...]} (a bundle is an
    # OBJECT, not base64).  Accept when ANY listed bundle verifies offline against the pinned identity.
    listed = att.get("attestations")
    if type(listed) is not list or not 1 <= len(listed) <= 16:
        raise Stop("FETCH_ATTESTATION_INVALID")
    verified = False
    for item in listed:
        candidate = item.get("bundle") if type(item) is dict else None
        if type(candidate) is not dict:
            continue
        bundle = json.dumps(candidate, sort_keys=True, separators=(",", ":")).encode("utf-8")
        try:
            verified = http.verify_sigstore_offline(bundle=bundle, subject_path=final,
                identity_workflow=WORKFLOW, source_repository_id=workflow["source_repository_id"]) is True
        except Exception:
            verified = False
        if verified:
            break
    if verified is not True:
        raise Stop("FETCH_ATTESTATION_INVALID")
    members = _read_archive(final, root)
    image_temp, image_sha = members["web-image.tar"]
    image_path = os.path.join(root, image_sha + ".image.tar")
    try:
        os.link(image_temp, image_path, follow_symlinks=False)
    except FileExistsError:
        try:
            existing = os.lstat(image_path)
            if (not stat.S_ISREG(existing.st_mode) or stat.S_ISLNK(existing.st_mode)
                    or existing.st_uid != os.geteuid() or existing.st_size != os.path.getsize(image_temp)):
                raise Stop("FETCH_CACHE_OBJECT_INVALID")
        except OSError:
            raise Stop("FETCH_CACHE_OBJECT_INVALID") from None
    except OSError:
        raise Stop("FETCH_CACHE_WRITE_FAILED") from None
    finally:
        try:
            os.unlink(image_temp)
        except OSError:
            pass
    return {"envelope_raw": members["envelope.json"], "image_tar": image_path,
            "attestation_ok": True, "asset_sha256": digest, "candidate_sha": sha}


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_FETCH_LIBRARY_ONLY_NO_EXECUTION")
