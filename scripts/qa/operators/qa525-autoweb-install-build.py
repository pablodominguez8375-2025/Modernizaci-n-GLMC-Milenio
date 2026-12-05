#!/usr/bin/env python3
"""Build qa525-autoweb-install.py = template + EMBEDDED auto-web modules, unit/timer and Sigstore trusted root
(reproducible; tests/test_qa525_autoweb_install.py checks the generated file equals this builder's output)."""
import base64
import hashlib
import pathlib

HERE = pathlib.Path(__file__).resolve().parent
QA = HERE.parent
REPO = QA.parent.parent
MODULES = ("qa525-autoweb-engine.py", "qa525-autoweb-host.py", "qa525-autoweb-tick.py", "qa525-autoweb-github.py", "qa525-autoweb-bridge.py",
           "qa525-autoweb-fetch.py", "qa525-vnext-autoweb-policy-verify.py", "qa525-vnext-release-envelope.py",
           "qa525-vnext-release-classifier.py")
OPS = ("pmgm-qa525-autoweb.service", "pmgm-qa525-autoweb.timer", "sigstore-trusted-root.jsonl")


def _entry(name, data):
    b = base64.b64encode(data).decode()
    chunks = ",\n".join('        "%s"' % b[i:i + 100] for i in range(0, len(b), 100))
    return '    "%s": ("%s", %d, (\n%s,\n    ))' % (name, hashlib.sha256(data).hexdigest(), len(data), chunks)


def build(template):
    files = [(n, (QA / n).read_bytes()) for n in MODULES]
    files += [(n, (REPO / "ops" / "qa525" / "autoweb" / n).read_bytes()) for n in OPS]
    blobs = "BLOBS = {\n" + ",\n".join(_entry(n, d) for n, d in files) + ",\n}"
    if template.count("BLOBS = {}\n") != 1:
        raise SystemExit("template placeholder")
    return template.replace("BLOBS = {}\n", blobs + "\n", 1)


if __name__ == "__main__":
    out = build((HERE / "qa525-autoweb-install.template.py").read_text())
    (HERE / "qa525-autoweb-install.py").write_text(out)
    print(hashlib.sha256(out.encode()).hexdigest())
