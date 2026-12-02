#!/usr/bin/env python3
"""Builds gate TEMPLATES (<<NAME:REGEX>> tokens) from approved G6 authorization texts.  Offline, repo only.
Usage: qa525-gate-templates-build.py <input-text> <output-template>
Pinned values (driver, scripts, installer, restic, image, repo-id, key-epoch, paths) stay literal.
Per-GO / per-archive values become tokens; the same literal always maps to the same token."""
import re
import sys

H64, H32, H8, EP = "[0-9a-f]{64}", "[0-9a-f]{32}", "[0-9a-f]{8}", "[0-9]{10}"
CLT = r"[0-9:]{8} a [0-9:]{8} hora Chile del [0-9]{1,2} de [a-z]+ de [0-9]{4}"
ARCH = r"centenario-qa-g6-v2-CIFRADO-[0-9]{8}T[0-9]{6}Z\.tar\.gz"
# (token name, regex locating the literal in the ORIGINAL text, token value regex)
FINDERS = [
    ("ARCHIVE_NAME", ARCH, ARCH),
    ("ARCHIVE_SHA", r"(?<=--archive-sha256 )[0-9a-f]{64}", H64),
    ("ARCHIVE_SHA", r"(?<=G6_ARCHIVE_SHA256 igual a )[0-9a-f]{64}", H64),
    ("ARCHIVE_SIZE", r"(?<=--archive-size )[0-9]+", "[0-9]{1,12}"),
    ("SNAPSHOT", r"(?<=--snapshot-id )[0-9a-f]{64}", H64),
    ("MANIFEST_SHA", r"(?<=--manifest-sha256 )[0-9a-f]{64}", H64),
    ("DRIVE_ID", r"(?<=--drive-file-id )[A-Za-z0-9_-]{20,60}", "[A-Za-z0-9_-]{20,60}"),
    ("NONCE", r"(?<=nonce )[0-9a-f]{32}", H32),
    ("OPSHA", r"(?<=op_sha256 )[0-9a-f]{64}", H64),
    ("OPSHA", r"(?<=g6_operation_sha256 )[0-9a-f]{64}", H64),
    ("EPOCH_FROM", r"(?<=epochs )[0-9]{10}", EP),
    ("EPOCH_FROM", r"(?<=entre )[0-9]{10}(?= y [0-9]{10},)", EP),
    ("EPOCH_TO", r"(?<= y )[0-9]{10}(?= del reloj)", EP),
    ("EPOCH_TO", r"(?<= y )[0-9]{10}(?=, [0-9:]{8} a )", EP),
    ("DICTAMEN", r"(?<=comentario )[0-9]{9,12}", "[0-9]{9,12}"),
    ("OPNAME", r"(?<=construir el GO de G6 )[A-Z]+(?= \()", "(?:BACKUP|PREFLIGHT|RESTORE|REVIEW)"),
    ("GO8", r"(?<=GO de backup )[0-9a-f]{8}", H8),
    ("CLT_WINDOW", CLT, CLT),
]


def build(text):
    out = text
    for i, (sz, h) in enumerate(re.findall(r"\(([0-9]{2,4}) bytes, sha256 ([0-9a-f]{64})\)", text), 1):
        out = out.replace("(%s bytes, sha256" % sz, "(<<GOSZ%d:[0-9]{2,4}>> bytes, sha256" % i)
        out = out.replace(h, "<<GOH%d:%s>>" % (i, H64))
    seen = {}
    for name, rx, _ in FINDERS:
        for m in re.finditer(rx, text):
            seen.setdefault(m.group(0), name)
    vals = {n: v for n, _, v in FINDERS}
    for lit, name in sorted(seen.items(), key=lambda kv: -len(kv[0])):
        out = out.replace(lit, "<<%s:%s>>" % (name, vals[name]))
    nonce = next((l for l, n in seen.items() if n == "NONCE"), None)
    if nonce:
        out = out.replace(nonce[:8], "<<GO8:%s>>" % H8)
    # fixed GO file names collide with the 2026-11-29 files (O_EXCL): the name carries the GO8, like the backup's
    out = re.sub(r"\bgo-(pf-img|restore|review)\.json", lambda m: "go-%s-<<GO8:%s>>.json" % (m.group(1), H8), out)
    arch = next((l for l, n in seen.items() if n == "ARCHIVE_NAME"), None)
    if arch:
        stamp = re.search(r"[0-9]{8}T[0-9]{6}Z", arch).group(0)
        out = out.replace(stamp, "<<STAMP:[0-9]{8}T[0-9]{6}Z>>")
    return out


def main(argv):
    if len(argv) != 3:
        print("usage: qa525-gate-templates-build.py <input-text> <output-template>", file=sys.stderr)
        return 2
    with open(argv[1], "rb") as f:
        text = f.read().decode("ascii")
    with open(argv[2], "x", newline="") as f:
        f.write(build(text))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
