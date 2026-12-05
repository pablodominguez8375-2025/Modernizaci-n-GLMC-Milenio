#!/usr/bin/env python3
"""Build qa525-driver-install-v4.py = template + EMBEDDED v4 driver + 11 library pins (reproducible)."""
import base64
import hashlib
import importlib.util
import pathlib

# FROZEN bytes of the driver installed on the host as v4 (the cut of 2026-12-04 ran with them).  The live source
# (qa525-manual-cut-e5c40d3a-v2.py) keeps evolving; a changed driver ships with a NEW installer, never by moving v4.
DRIVER_FILE = "qa525-manual-cut-e5c40d3a-v4.frozen.py"
INSTALLED_NAME = "qa525-manual-cut-e5c40d3a-v4.py"
EVIDENCE_FILE = "qa525-vnext-g6-v2-evidence.py"
EVIDENCE_SRC = "../qa525-vnext-g6-v2-evidence.py"
MARK_B = "BLOBS = {}  # @@BLOBS@@"
MARK_L = "LIBS = {}  # @@LIBS@@"


def lib_pins(driver_path):
    spec = importlib.util.spec_from_file_location("drv_v2_for_pins", driver_path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    pins = {**mod.LIB_PINS, **mod.G6_PINS}
    if len(pins) != 11 or any(type(v) is not str or len(v) != 64 for v in pins.values()):
        raise SystemExit("driver pins invalid")
    return pins, mod.G6_PIN


def _entry(name, data):
    b64 = base64.b64encode(data).decode()
    lines = ",\n".join("        %r" % b64[i:i + 76] for i in range(0, len(b64), 76))
    return "    %r: (%r, %d, (\n%s,\n    ))" % (name, hashlib.sha256(data).hexdigest(), len(data), lines)


def build(template, driver_path, evidence_path):
    drv = pathlib.Path(driver_path).read_bytes()
    ev = pathlib.Path(evidence_path).read_bytes()
    pins, ev_pin = lib_pins(driver_path)
    if hashlib.sha256(ev).hexdigest() != ev_pin:
        raise SystemExit("evidence lib does not match the driver pin")
    blobs = "BLOBS = {\n" + _entry(INSTALLED_NAME, drv) + ",\n}"
    libs = "LIBS = {\n" + "".join("    %r: %r,\n" % (n, h) for n, h in sorted(pins.items())) + "}"
    if template.count(MARK_B) != 1 or template.count(MARK_L) != 1:
        raise SystemExit("template marker missing")
    return template.replace(MARK_B, blobs).replace(MARK_L, libs)


if __name__ == "__main__":
    here = pathlib.Path(__file__).resolve().parent
    tpl = (here / "qa525-driver-install-v4.template.py").read_text()
    out = build(tpl, here / DRIVER_FILE, here / EVIDENCE_SRC)
    (here / "qa525-driver-install-v4.py").write_text(out)
    print("built", hashlib.sha256(out.encode()).hexdigest())
