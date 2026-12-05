#!/usr/bin/env python3
"""QA525 auto-web ENGINE: one real oneshot tick (#1010, Fase A).  INACTIVE until installed and its timer enabled.

The F1 simulator (`qa525-vnext-autoweb-simulator.tick`) is the NORM: for the same situation this engine must return
the same {outcome, code, state, spent, critical} (tests/test_qa525_autoweb_engine.py replays every F1 row against both).
The difference is that here every situation is MEASURED through an injected `host` instead of scripted:

    host.state()                  -> "IDLE" | "BLOCKED"        persisted engine state (BLOCKED is sticky)
    host.lock()                   -> context manager           the five locks + lease; raises host.LockBusy if taken
    host.policy()                 -> dict                      Sponsor policy, signature verified; raises on any defect
    host.fetch(policy)            -> {"envelope_raw": bytes, "image_tar": str, "attestation_ok": True}
                                     raises host.NetworkDown (no-op) or host.Reject(code) (asset count/size/attestation)
    host.expect(policy)           -> dict                      policy pins + FRESH read-only `installed` measurement
    host.load_image(image_tar, d) -> OCI config dict           docker load of the cached tar; raises host.Reject(code)
    host.invariants()             -> bool                      API/compose/identity/Silo did not drift
    host.spend(decision)          -> None                      durable APPLYING intent (journal slot) - point of no return
    host.mark(phase)              -> None                      durable VERIFYING / ROLLING_BACK markers
    host.apply_web() / host.rollback_web() -> bool             ONLY through autoweb-port.web_only_port (no switcher)
    host.healthy(target_sha)      -> bool                      bounded wait, container IP (never public DNS), version
    host.finish(state, receipt)   -> None                      persist state + ONE receipt (copy to GitHub/Drive is async)

Non-eligible releases (API, DB, migrations, active frontend content) are `manual`: nothing is spent and the receipt
says PENDING_SPONSOR so the prepared candidate can be applied with ONE literal authorization (qa525-qa-update-simple).
Fail-closed: an exception the engine does not understand BEFORE spending is `reject ENGINE_UNEXPECTED`; AFTER spending
it is `BLOCKED RECOVERY_REQUIRED_<phase>` and never retried.
"""
import importlib.util
from pathlib import Path

_HERE = Path(__file__).resolve().parent
SCHEMA = "pmgm-qa525-autoweb-receipt-v1"


def _load(name):
    spec = importlib.util.spec_from_file_location("awe_" + name.replace("-", "_"), _HERE / (name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def _out(outcome, code, state, spent=False, critical=False, **extra):
    return dict({"schema": SCHEMA, "outcome": outcome, "code": code, "state": state, "spent": spent,
                 "critical": critical}, **extra)


def tick(host, now, *, envelope_module=None, classifier_module=None):
    envelope = envelope_module or _load("qa525-vnext-release-envelope")
    classifier = classifier_module or _load("qa525-vnext-release-classifier")
    try:
        lock = host.lock()
        lock.__enter__()
    except host.LockBusy:
        return _out("no-op", "LOCK_BUSY", host.state())
    try:
        out = _locked(host, now, envelope, classifier)
    finally:
        lock.__exit__(None, None, None)
    if out["outcome"] != "no-op" or out["code"] != "LOCK_BUSY":
        host.finish(out["state"], out)
    return out


def _locked(host, now, envelope, classifier):
    state = host.state()
    if state == "BLOCKED":
        return _out("no-op", "BLOCKED_STICKY", "BLOCKED")
    if state != "IDLE":
        return _out("BLOCKED", "STATE_UNKNOWN", "BLOCKED", critical=True)
    # ---- prepare: nothing below may spend -------------------------------------------------------------------
    try:
        policy = host.policy()
    except Exception:  # noqa: BLE001 - any policy defect is a reject, never a host text
        return _out("reject", "POLICY_INVALID", "IDLE")
    try:
        asset = host.fetch(policy)
    except host.NetworkDown:
        return _out("no-op", "DOWNLOAD_INTERRUPTED", "IDLE")
    except host.Reject as exc:
        return _out("reject", exc.code, "IDLE")
    if type(asset) is not dict or asset.get("attestation_ok") is not True:
        return _out("reject", "ATTESTATION_INVALID", "IDLE")
    try:
        expect = host.expect(policy)  # ONE fresh measurement, reused for the whole tick (rollback target included)
        decision = envelope.check(asset["envelope_raw"], expect=expect, classifier_module=classifier, now=now)
    except envelope.Stop as exc:
        return _out("reject", str(exc), "IDLE")
    except Exception:  # noqa: BLE001
        return _out("reject", "ENGINE_UNEXPECTED", "IDLE")
    if decision["decision"] == envelope.MANUAL:
        return _out("manual", ",".join(decision["reasons"]), "IDLE", next_action="PENDING_SPONSOR",
                    release_id=decision.get("release_id"))
    if decision["decision"] == envelope.NO_OP_NOT_BEFORE:
        return _out("no-op", "NOT_BEFORE", "IDLE")
    if decision["decision"] != envelope.AUTO_WEB_CANDIDATE:
        return _out("reject", "DECISION_UNKNOWN", "IDLE")
    try:
        if host.invariants() is not True:
            return _out("reject", "INVARIANT_DRIFT_PRE", "IDLE")
        config = host.load_image(asset["image_tar"], decision)
        envelope.verify_loaded_image(decision, config, expect["content_layer_count"])
    except host.Reject as exc:
        return _out("reject", exc.code, "IDLE")
    except envelope.Stop as exc:
        return _out("reject", str(exc), "IDLE")
    except Exception:  # noqa: BLE001
        return _out("reject", "ENGINE_UNEXPECTED", "IDLE")
    # ---- point of no return: the durable APPLYING intent spends the sequence and one release slot ----------------
    try:
        host.spend(decision)
    except Exception:  # noqa: BLE001 - a failed intent write may or may not be durable: never guess
        return _out("BLOCKED", "RECOVERY_REQUIRED_INTENT", "BLOCKED", spent=True)
    phase = "APPLYING"
    try:
        applied = host.apply_web() is True
        phase = "VERIFYING"
        host.mark(phase)
        ok = applied and host.healthy(decision["candidate_sha"]) is True and host.invariants() is True
        if ok:
            return _out("auto-web", "ACTIVE", "IDLE", spent=True, release_id=decision.get("release_id"))
        phase = "ROLLING_BACK"
        host.mark(phase)
        if host.rollback_web() is True and host.healthy(expect["installed"]["sha"]) is True:
            return _out("BLOCKED", "ROLLED_BACK_ONCE", "BLOCKED", spent=True, release_id=decision.get("release_id"))
        return _out("BLOCKED", "ROLLBACK_FAILED", "BLOCKED", spent=True, critical=True)
    except BaseException:  # noqa: BLE001 - crash/interrupt after spending: sticky, no automatic retry
        return _out("BLOCKED", "RECOVERY_REQUIRED_" + phase, "BLOCKED", spent=True, critical=phase == "ROLLING_BACK")


if __name__ == "__main__":
    raise SystemExit("QA525_AUTOWEB_ENGINE_LIBRARY_ONLY_ENTRYPOINT_NOT_INSTALLED")
