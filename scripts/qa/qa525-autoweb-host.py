#!/usr/bin/env python3
"""QA525 auto-web REAL host adapter for `qa525-autoweb-engine.tick` (#1010 Fase A).  INACTIVE until installed.

Built on the mechanism that actually worked on the real cut of 2026-12-04 (driver v5 `HostFlightIO`): docker argv
from a pinned layout, container found with `ps -aq` by compose labels, image-only compose override (no pull, no build,
no deps, single service), HTTP straight to the container IP (glmdch does not resolve its own domain).  The vNext
switch/containment path was never exercised on the host, so it is NOT used here; the single-use WEB-only guarantees of
`autoweb-port` are kept by `WebOnly` below (apply once, rollback once and only after apply, never the API).

Injected (hermetic tests): `runner(argv, timeout) -> (rc, stdout)`, `http(ip, port, path) -> (status, body)`,
`read_file(path) -> bytes`, `write_override(service, image) -> path`, `clock() -> float`, `sleep(s)`, `fetcher`,
`policy_loader` (ChatGPT: qa525-autoweb-fetch / policy verifier), `plane_factory` (the five locks + lease),
`store` (state, intent and receipts).  Closed codes only; never host text.
"""
import hashlib
import json
import re
import tarfile

DOCKER = "/usr/bin/docker"
HEX40 = re.compile(r"[0-9a-f]{40}\Z")
DIGEST = re.compile(r"sha256:[0-9a-f]{64}\Z")
CID = re.compile(r"[0-9a-f]{64}\Z")
DEADLINE_S, POLL_S = 180, 2
REPO = "pablodominguez8375-2025/Modernizaci-n-GLMC-Milenio"
WORKFLOW_PATH, WORKFLOW_REF = ".github/workflows/qa-release-envelope.yml", "refs/heads/dev"


def expect_from_policy(policy):
    """Contract v1.3 §3: the host-owned `expect`, derived ONLY from the verified Sponsor policy (#1010 7431944593)."""
    wf = policy["allowed_workflow_ref"]
    if wf["workflow"] != WORKFLOW_PATH + "@" + WORKFLOW_REF:
        raise Stop("AUTOWEB_POLICY_WORKFLOW_UNEXPECTED")
    return {"repository": REPO, "source_repository_id": wf["source_repository_id"],
            "classifier_sha256": policy["classifier_sha256"], "workflow": WORKFLOW_PATH, "workflow_ref": WORKFLOW_REF,
            "subject": "repo:%s:ref:%s" % (REPO, WORKFLOW_REF),
            "allowed_base_image_digests": dict(policy["allowed_base_image_digests"]),
            "build_args_sha256": policy["build_args_sha256"], "oci_shape_sha256": policy["oci_shape_sha256"],
            "base_diff_ids_sha256": policy["base_diff_ids_sha256"],
            "content_layer_count": policy["content_layer_count"], "first_sequence": policy["first_sequence"],
            "last_sequence": policy["last_sequence"]}


class Stop(Exception):
    """Fixed UPPER_SNAKE code."""


class LockBusy(Exception):
    pass


class NetworkDown(Exception):
    pass


class Reject(Exception):
    def __init__(self, code):
        super().__init__(code)
        self.code = code


def image_refs(tar_path, config_digest, tag):
    """Tie Docker's loaded ID to the config and OCI manifest in this verified docker-save archive."""
    try:
        with tarfile.open(tar_path, "r:*") as tf:
            members = {}
            for member in tf.getmembers():
                if member.name in {"manifest.json", "index.json"} or member.name.startswith("blobs/sha256/"):
                    if member.name in members or not member.isfile():
                        raise ValueError("duplicate or non-file archive member")
                    members[member.name] = member

            def read(name, limit):
                member = members.get(name)
                if member is None or member.size > limit:
                    raise ValueError("missing or oversized archive member")
                stream = tf.extractfile(member)
                if stream is None:
                    raise ValueError("unreadable archive member")
                data = stream.read(limit + 1)
                if len(data) != member.size or len(data) > limit:
                    raise ValueError("invalid archive member size")
                return data

            manifest = json.loads(read("manifest.json", 1 << 20).decode("utf-8"))
            index = json.loads(read("index.json", 1 << 20).decode("utf-8"))
            descriptors = index.get("manifests") if type(index) is dict else None
            if (type(manifest) is not list or len(manifest) != 1 or type(manifest[0]) is not dict
                    or manifest[0].get("Config") != "blobs/sha256/" + config_digest[7:]
                    or manifest[0].get("RepoTags") != [tag]
                    or type(descriptors) is not list or len(descriptors) != 1
                    or type(descriptors[0]) is not dict):
                raise ValueError("archive metadata mismatch")
            manifest_digest = descriptors[0].get("digest")
            if type(manifest_digest) is not str or not DIGEST.fullmatch(manifest_digest):
                raise ValueError("invalid OCI manifest digest")
            manifest_path = "blobs/sha256/" + manifest_digest[7:]
            manifest_bytes = read(manifest_path, 4 << 20)
            if hashlib.sha256(manifest_bytes).hexdigest() != manifest_digest[7:]:
                raise ValueError("OCI manifest digest mismatch")
            oci_manifest = json.loads(manifest_bytes.decode("utf-8"))
            config = oci_manifest.get("config") if type(oci_manifest) is dict else None
            if type(config) is not dict or config.get("digest") != config_digest:
                raise ValueError("OCI config digest mismatch")
            return {config_digest, manifest_digest}
    except Exception:  # noqa: BLE001 - archive defects use one closed rejection code
        raise Reject("LOADED_DIGEST_MISMATCH") from None


def served_sha(code, body):
    if code != 200 or type(body) is not bytes or len(body) > (1 << 16):
        return None
    try:
        doc = json.loads(body.decode("utf-8"))
    except (UnicodeError, ValueError):
        return None
    sha = doc.get("source_sha") if type(doc) is dict else None
    return sha if type(sha) is str and HEX40.fullmatch(sha) else None


class Docker:
    """Read and recreate primitives over the pinned layout (same argv shapes as driver v5 HostFlightIO)."""

    def __init__(self, layout, runner, http, read_file, write_override):
        self.lay, self.run, self.http_fn, self.read_file, self.write_override = layout, runner, http, read_file, \
            write_override

    def _argv(self, *rest):
        argv = (DOCKER,) + tuple(rest)
        if any(type(a) is not str or "\x00" in a for a in argv):
            raise Stop("AUTOWEB_ARGV_INVALID")
        return argv

    def container(self, service):
        rc, out = self.run(self._argv("ps", "-aq", "--filter", "label=com.docker.compose.project=" + self.lay["project"],
                                      "--filter", "label=com.docker.compose.service=" + self.lay["services"][service],
                                      "--no-trunc"), 30)
        ids = out.decode("ascii", "replace").split()
        if rc != 0 or len(ids) != 1 or not CID.fullmatch(ids[0]):
            raise Stop("AUTOWEB_CONTAINER_AMBIGUOUS")
        return ids[0]

    def inspect(self, service):
        cid = self.container(service)
        fmt = ("{\"cid\":{{json .Id}},\"image\":{{json .Image}},\"state\":{{json .State.Status}},"
               "\"restarting\":{{json .State.Restarting}},\"restarts\":{{json .RestartCount}},"
               "\"ip\":{{json (index .NetworkSettings.Networks \"" + self.lay["network"] + "\").IPAddress}}}")
        rc, out = self.run(self._argv("inspect", "--format", fmt, cid), 30)
        try:
            st = json.loads(out.decode("ascii"))
        except (UnicodeError, ValueError):
            raise Stop("AUTOWEB_INSPECT_INVALID") from None
        if rc != 0 or type(st) is not dict or st.get("cid") != cid or set(st) != {"cid", "image", "state", "restarting",
                                                                                 "restarts", "ip"}:
            raise Stop("AUTOWEB_INSPECT_INVALID")
        return st

    def image_of(self, service):
        """Image id only (services that may not be on the QA network, e.g. Keycloak/Silo)."""
        cid = self.container(service)
        rc, out = self.run(self._argv("inspect", "--format", "{{json .Image}}", cid), 30)
        try:
            image = json.loads(out.decode("ascii"))
        except (UnicodeError, ValueError):
            raise Stop("AUTOWEB_INSPECT_INVALID") from None
        if rc != 0 or type(image) is not str or not DIGEST.fullmatch(image):
            raise Stop("AUTOWEB_INSPECT_INVALID")
        return image

    def http(self, ip, service, path):
        return self.http_fn(ip, self.lay["ports"][service], path)

    def compose_bytes_sha256(self):
        h = hashlib.sha256()
        for f in self.lay["config_files_by_service"]["web"]:
            data = self.read_file(f["path"])
            if hashlib.sha256(data).hexdigest() != f["sha256"]:
                raise Stop("AUTOWEB_COMPOSE_FILE_PIN_MISMATCH")
            h.update(data)
        return "sha256:" + h.hexdigest()

    def up_web(self, image):
        if not DIGEST.fullmatch(image or ""):
            raise Stop("AUTOWEB_IMAGE_INVALID")
        args = ["compose", "-p", self.lay["project"], "--project-directory", self.lay["project_dir"]]
        if self.lay["env_file"] is not None:
            args += ["--env-file", self.lay["env_file"]]
        self.compose_bytes_sha256()  # every compose input re-verified immediately before use
        for f in self.lay["config_files_by_service"]["web"]:
            args += ["-f", f["path"]]
        args += ["-f", self.write_override("web", image), "up", "-d", "--no-deps", "--no-build", "--pull", "never",
                 "--force-recreate", self.lay["services"]["web"]]
        rc, _ = self.run(self._argv(*args), 300)
        return rc == 0

    def load(self, tar_path, expected_digest, expected_tag):
        allowed_ids = image_refs(tar_path, expected_digest, expected_tag)
        rc, _ = self.run(self._argv("load", "--quiet", "--input", tar_path), 600)
        if rc != 0:
            raise Reject("LOADED_DIGEST_MISMATCH")
        # Inspect by the archive-pinned tag; Docker 29/containerd may expose the OCI manifest digest as Id.
        rc, out = self.run(self._argv("image", "inspect", "--format", "{{json .}}", expected_tag), 30)
        try:
            doc = json.loads(out.decode("utf-8"))
        except (UnicodeError, ValueError):
            raise Reject("LOADED_DIGEST_MISMATCH") from None
        tags = doc.get("RepoTags") if type(doc) is dict else None
        if (rc != 0 or type(doc) is not dict or doc.get("Id") not in allowed_ids
                or type(tags) is not list or expected_tag not in tags):
            raise Reject("LOADED_DIGEST_MISMATCH")
        return doc


class WebOnly:
    """apply(target) once; rollback(baseline) once and only after apply; the API is never an argument."""

    __slots__ = ("_d", "_target", "_baseline", "_state")

    def __init__(self, docker, target, baseline):
        if not (DIGEST.fullmatch(target or "") and DIGEST.fullmatch(baseline or "")) or target == baseline:
            raise Stop("AUTOWEB_WEB_IMAGES_INVALID")
        self._d, self._target, self._baseline, self._state = docker, target, baseline, {"applied": False, "rb": False}

    def apply(self):
        if self._state["applied"] or self._state["rb"]:
            raise Stop("AUTOWEB_APPLY_SPENT")
        self._state["applied"] = True
        return self._d.up_web(self._target)

    def expected_image(self):
        """Image the WEB container must run now: the target after apply, the baseline after a rollback."""
        return self._baseline if self._state["rb"] else self._target

    def rollback(self):
        if not self._state["applied"]:
            raise Stop("AUTOWEB_ROLLBACK_BEFORE_APPLY")
        if self._state["rb"]:
            raise Stop("AUTOWEB_ROLLBACK_SPENT")
        self._state["rb"] = True
        return self._d.up_web(self._baseline)


class Host:
    """The `host` object of the engine.  One instance per tick."""

    LockBusy, NetworkDown, Reject = LockBusy, NetworkDown, Reject

    def __init__(self, *, layout, store, plane_factory, policy_loader, fetcher, runner, http, read_file, write_override,
                 clock, sleep, measure_identity=None):
        self.d = Docker(layout, runner, http, read_file, write_override)
        self.store, self.plane_factory = store, plane_factory
        self.policy_loader, self.fetcher = policy_loader, fetcher
        self.measure_identity = measure_identity or self._identity
        self.clock, self.sleep = clock, sleep
        self.web, self._api0, self._expect = None, None, None

    # ---- engine interface -------------------------------------------------------------------------------------
    def state(self):
        return self.store.state()

    def lock(self):
        return self.plane_factory()

    def policy(self):
        return self.policy_loader()

    def fetch(self, policy):
        return self.fetcher(policy)

    def expect(self, policy):
        if self._expect is None:
            api, installed = self.measure()
            last = self.store.last_applied_sequence()
            if last is None:  # first release under this policy: the Sponsor-signed seed (#1010 7431944593)
                last = policy["seed"]["sequence"]
            exp = expect_from_policy(policy)
            exp.update(installed=installed, last_applied_sequence=last)
            self._api0, self._expect = api, exp
        return json.loads(json.dumps(self._expect))

    def invariants(self):
        """API untouched (same container, image, running, 0 restarts, ready) and compose bytes unchanged."""
        try:
            api = self.d.inspect("api")
            ok = (self._api0 is not None and api["cid"] == self._api0["cid"] and api["image"] == self._api0["image"]
                  and api["state"] == "running" and api["restarting"] is False
                  and api["restarts"] == self._api0["restarts"]
                  and self.d.http(api["ip"], "api", "/health/ready")[0] == 200
                  and self.d.compose_bytes_sha256() == self._expect["installed"]["compose_bytes_sha256"])
        except Exception:  # noqa: BLE001 - any doubt is drift
            return False
        return ok

    def load_image(self, image_tar, decision):
        tag = "pmgm-web:autoweb-" + decision["candidate_sha"]
        cfg = self.d.load(image_tar, decision["web_image_digest"], tag)
        self.web = WebOnly(self.d, decision["web_image_digest"], decision["rollback_web_image_digest"])
        return cfg

    def spend(self, decision):
        self.store.write_intent(decision["release_id"], decision["sequence"])

    def mark(self, phase):
        self.store.mark(phase)

    def apply_web(self):
        return self.web.apply()

    def rollback_web(self):
        return self.web.rollback()

    def healthy(self, target_sha):
        """Bounded wait: WEB runs the expected image (target, or baseline after rollback) with 0 restarts, /health/web 200
        and serves `target_sha`."""
        if self.web is None:
            return False
        image = self.web.expected_image()
        end = self.clock() + DEADLINE_S
        while True:
            try:
                st = self.d.inspect("web")
                if (st["state"] == "running" and st["restarting"] is False and st["restarts"] == 0
                        and st["image"] == image
                        and self.d.http(st["ip"], "web", "/health/web")[0] == 200
                        and self._served(st) == target_sha):
                    return True
            except Exception:  # noqa: BLE001 - keep polling until the deadline
                pass
            if self.clock() >= end:
                return False
            self.sleep(POLL_S)

    def finish(self, state, receipt):
        self.store.finish(state, receipt)

    def measure(self):
        """Read-only: the `installed` record (also printed by `--measure` to build the policy seed)."""
        api, web = self.d.inspect("api"), self.d.inspect("web")
        identity = self.measure_identity()
        return api, {"sha": self._served(web), "web_image_digest": web["image"], "api_image_digest": api["image"],
                     "compose_bytes_sha256": self.d.compose_bytes_sha256(),
                     "identity_digest": identity["identity_digest"],
                     "silo_image_digest": identity["silo_image_digest"]}

    def _identity(self):
        """identity = image of the Keycloak service container, silo = image of the Silo service container, both found
        by the PINNED layout's compose labels (never compose base/overlay files).  Auto-web never changes them."""
        out = {}
        for key, service in (("identity_digest", "identity"), ("silo_image_digest", "silo")):
            out[key] = self.d.image_of(service)
        return out

    # ---- helpers ----------------------------------------------------------------------------------------------
    def _served(self, web):
        code, body = self.d.http(web["ip"], "web", "/qa-version.json")
        return served_sha(code, body) or ""


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_HOST_LIBRARY_ONLY_ENTRYPOINT_NOT_INSTALLED")
