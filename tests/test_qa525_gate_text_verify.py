"""Hermetic tests of the template verifier, including the real approved REVIEW text turned into a template."""
import hashlib
import importlib.util
import io
import os
import pathlib
import re
import tempfile
import unittest
from contextlib import redirect_stdout

ROOT = pathlib.Path(__file__).resolve().parent.parent
spec = importlib.util.spec_from_file_location("gtv", ROOT / "scripts/qa/operators/qa525-gate-text-verify.py")
gtv = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gtv)


def run(tpl, txt):
    with tempfile.TemporaryDirectory() as d:
        pathlib.Path(d, "t").write_bytes(tpl)
        pathlib.Path(d, "x").write_bytes(txt)
        buf = io.StringIO()
        with redirect_stdout(buf):
            rc = gtv.main([d + "/t", d + "/x"])
        return rc, buf.getvalue()


class Verify(unittest.TestCase):
    TPL = b"Autorizo GO <<NONCE:[0-9a-f]{8}>> epoch <<EPOCH:[0-9]{10}>>; repito <<NONCE:[0-9a-f]{8}>>."

    def test_pass_extracts_values_and_hashes_the_text(self):
        txt = b"Autorizo GO 90ec5ab7 epoch 1795994078; repito 90ec5ab7."
        rc, out = run(self.TPL, txt)
        self.assertEqual(rc, 0)
        self.assertEqual(out, "TEXT_PASS sha256:%s bytes:%d EPOCH=1795994078 NONCE=90ec5ab7\n" % (hashlib.sha256(txt).hexdigest(), len(txt)))

    def test_every_deviation_stops(self):
        cases = {
            b"Autorizo GO 90ec5ab7 epoch 1795994078; repito 11111111.": "TEXT_DIFFERS_FROM_TEMPLATE",  # reused name must match
            b"Autorizo GO 90ec5ab7 epoch 17959940; repito 90ec5ab7.": "TEXT_DIFFERS_FROM_TEMPLATE",
            b"Autorizo GO 90ec5ab7 epoch 1795994078; repito 90ec5ab7. EXTRA": "TEXT_DIFFERS_FROM_TEMPLATE",
            b"Autorizo GO 90ec5ab7 epoch 1795994078; repito 90ec5ab7.\n": "TEXT_FORBIDDEN_CHAR_OR_TRAILING_NEWLINE",
            b"Autorizo `GO` 90ec5ab7 epoch 1795994078; repito 90ec5ab7.": "TEXT_FORBIDDEN_CHAR_OR_TRAILING_NEWLINE",
            "Autorizo GO ñ".encode(): "TEXT_NOT_ASCII",
        }
        for txt, code in cases.items():
            self.assertEqual(run(self.TPL, txt)[1], "TEXT_STOP %s\n" % code, txt)

    def test_template_defects_and_args(self):
        self.assertEqual(run(b"x <<A:[>>", b"x 1")[1], "TEXT_STOP TEMPLATE_BAD_REGEX\n")
        self.assertEqual(run(b"x <<A", b"x <<A")[1], "TEXT_STOP TEMPLATE_MALFORMED_TOKEN\n")
        self.assertEqual(run(b"<<A:[0-9]>> <<A:[a-z]>>", b"1 a")[1], "TEXT_STOP TEMPLATE_NAME_REUSED_WITH_OTHER_REGEX\n")
        self.assertEqual(gtv.main([]), 1)
        self.assertEqual(gtv.main(["/nonexistent", "/nonexistent2"]), 1)

    def test_real_approved_review_text_matches_its_own_template(self):
        real = (ROOT / "docs/qa/QA525-G6-REVIEW-AUTORIZACION.txt").read_bytes().rstrip(b"\n")
        text = real.decode("ascii")
        # Turn the per-GO values of the approved text into tokens: nonce, op hash, epochs, GO/sig hashes, hash placeholder stays literal.
        tpl = text
        tpl = re.sub(r"GO 90ec5ab7", "GO <<NONCE8:[0-9a-f]{8}>>", tpl)
        tpl = tpl.replace("1795994078", "<<E0:[0-9]{10}>>").replace("1795994978", "<<E1:[0-9]{10}>>")  # every occurrence, same names
        tpl = tpl.replace("6b5b2604860cc9e85e04537187c6a4ced83fdb5d3475e606057ff01d27201a8d", "<<GOSHA:[0-9a-f]{64}>>")
        tpl = tpl.replace("420657e4b7c9508249867a23aafe0a5f96e838a505b8894a2c8e513f04f4d4dc", "<<SIGSHA:[0-9a-f]{64}>>")
        rc, out = run(tpl.encode(), real)
        self.assertEqual(rc, 0, out)
        self.assertIn("E0=1795994078", out)
        # Every occurrence of E1 changed consistently passes; changing only ONE occurrence is a deviation (backreference).
        self.assertEqual(run(tpl.encode(), real.replace(b"1795994978", b"1795994979"))[0], 0)
        self.assertEqual(run(tpl.encode(), real.replace(b"1795994978", b"1795994979", 1))[1], "TEXT_STOP TEXT_DIFFERS_FROM_TEMPLATE\n")
        tampered = real.replace(b"sin red, sin Docker", b"con red, sin Docker")
        self.assertEqual(run(tpl.encode(), tampered)[1], "TEXT_STOP TEXT_DIFFERS_FROM_TEMPLATE\n")


if __name__ == "__main__":
    unittest.main()
