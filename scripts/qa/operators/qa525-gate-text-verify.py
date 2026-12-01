#!/usr/bin/env python3
"""QA525 gate text verifier (offline, no host).  Checks that an authorization TEXT equals an approved TEMPLATE plus only the permitted values.

Template syntax: literal text with tokens `<<NAME:REGEX>>` (REGEX full-matches the value; the same NAME must carry the same value everywhere).
Text rules (same as the canonical texts): ASCII only, no backticks, no trailing newline, no CR, no tabs, <= 16384 bytes.
Usage: qa525-gate-text-verify.py <template-file> <text-file>
Output: `TEXT_PASS sha256:<hex> bytes:<n> NAME=value ...` or `TEXT_STOP <CODE>`.  Never executes anything and never reads anything but the two files.
"""
import hashlib
import re
import sys

TOKEN = re.compile(r"<<([A-Z][A-Z0-9_]{0,31}):(.{1,200}?)>>")
MAX = 16384


class Stop(Exception):
    pass


def _read(path):
    try:
        with open(path, "rb") as f:
            data = f.read(MAX + 1)
    except OSError:
        raise Stop("TEXT_FILE_UNREADABLE") from None
    if len(data) > MAX:
        raise Stop("TEXT_TOO_LARGE")
    return data


def check_text_rules(data):
    try:
        text = data.decode("ascii")
    except UnicodeError:
        raise Stop("TEXT_NOT_ASCII") from None
    if "`" in text or "\r" in text or "\t" in text or text.endswith("\n") or "\x00" in text:
        raise Stop("TEXT_FORBIDDEN_CHAR_OR_TRAILING_NEWLINE")
    return text


def compile_template(template):
    pieces, names, pos = [], {}, 0
    for m in TOKEN.finditer(template):
        pieces.append(re.escape(template[pos:m.start()]))
        name, rx = m.group(1), m.group(2)
        try:
            re.compile(rx)
        except re.error:
            raise Stop("TEMPLATE_BAD_REGEX") from None
        if name in names:
            if names[name] != rx:
                raise Stop("TEMPLATE_NAME_REUSED_WITH_OTHER_REGEX")
            pieces.append("(?P=%s)" % name)
        else:
            names[name] = rx
            pieces.append("(?P<%s>%s)" % (name, rx))
        pos = m.end()
    pieces.append(re.escape(template[pos:]))
    if "<<" in template[pos:] or ">>" in template[pos:]:
        raise Stop("TEMPLATE_MALFORMED_TOKEN")
    return re.compile("".join(pieces), re.DOTALL), names


def verify(template_bytes, text_bytes):
    template = check_text_rules(template_bytes)
    text = check_text_rules(text_bytes)
    rx, names = compile_template(template)
    m = rx.fullmatch(text)
    if not m:
        raise Stop("TEXT_DIFFERS_FROM_TEMPLATE")
    return hashlib.sha256(text_bytes).hexdigest(), len(text_bytes), {n: m.group(n) for n in names}


def main(argv=None):
    a = sys.argv[1:] if argv is None else argv
    try:
        if len(a) != 2:
            raise Stop("TEXT_ARGS_INVALID")
        digest, size, values = verify(_read(a[0]), _read(a[1]))
        sys.stdout.write("TEXT_PASS sha256:%s bytes:%d %s\n" % (digest, size, " ".join("%s=%s" % kv for kv in sorted(values.items()))))
        return 0
    except Stop as exc:
        sys.stdout.write("TEXT_STOP %s\n" % exc)
        return 1
    except Exception:  # noqa: BLE001
        sys.stdout.write("TEXT_STOP TEXT_UNEXPECTED\n")
        return 1


if __name__ == "__main__":
    sys.exit(main())
