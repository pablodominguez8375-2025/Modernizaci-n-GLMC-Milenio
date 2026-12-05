import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VERIFY = ROOT / "scripts/qa/operators/qa525-gate-text-verify.py"
NAMES = ["COPYOUT", "COPYIN", "PREFLIGHT-IMG", "RESTORE", "REVIEW", "RELOJ", "WATCHDOG", "BACKUP"]
TOKEN = re.compile(r"<<([A-Z][A-Z0-9_]*):(.*?)>>")
FRESH = {
    "ARCHIVE_NAME": "centenario-qa-g6-v2-CIFRADO-20271231T235959Z.tar.gz",
    "STAMP": "20271231T235959Z",
    "ARCHIVE_SHA": "a" * 64, "SNAPSHOT": "b" * 64, "MANIFEST_SHA": "c" * 64, "OPSHA": "d" * 64,
    "GOH1": "e" * 64, "GOH2": "f" * 64, "NONCE": "1234abcd" * 4, "GO8": "1234abcd",
    "ARCHIVE_SIZE": "123456", "GOSZ1": "249", "GOSZ2": "314",
    "DRIVE_ID": "FRESHdriveIDfreshDRIVEid12345",
    "EPOCH_FROM": "1900000000", "EPOCH_TO": "1900000900",
    "CLT_WINDOW": "01:02:03 a 01:17:03 hora Chile del 5 de enero de 2030",
    "DICTAMEN": "9999999999", "OPNAME": "RESTORE",
}


def verify(tpl, text):
    with tempfile.TemporaryDirectory() as d:
        p = Path(d) / "t.txt"
        p.write_text(text, newline="")
        return subprocess.run([sys.executable, str(VERIFY), str(tpl), str(p)], capture_output=True, text=True).stdout


def tpl_path(n):
    return ROOT / ("docs/qa/templates/G6-%s.tpl" % n)


def fill(tpl_text, mutate=None):
    count = {}

    def rep(m):
        name = m.group(1)
        count[name] = count.get(name, 0) + 1
        v = FRESH[name]
        if mutate == name and count[name] == 2:
            v = v[:-1] + ("0" if v[-1] != "0" else "1")
        return v
    return TOKEN.sub(rep, tpl_text)


class GateTemplates(unittest.TestCase):
    def test_accept_approved_texts(self):
        for n in NAMES:
            text = (ROOT / ("docs/qa/QA525-G6-%s-AUTORIZACION.txt" % n)).read_text()
            if n in ("PREFLIGHT-IMG", "RESTORE", "REVIEW"):  # templates put GO8 in the GO file names (no collision with old files)
                go8 = re.search(r"con el GO ([0-9a-f]{8})", text).group(1)
                text = re.sub(r"\bgo-(pf-img|restore|review)\.json", lambda m: "go-%s-%s.json" % (m.group(1), go8), text)
            out = verify(tpl_path(n), text)
            self.assertTrue(out.startswith("TEXT_PASS"), (n, out))

    def test_accept_fresh_values(self):
        for n in NAMES:
            t = fill(tpl_path(n).read_text())
            out = verify(tpl_path(n), t)
            self.assertTrue(out.startswith("TEXT_PASS"), (n, out))

    def test_no_per_go_literal_survives(self):
        for n in NAMES:
            t = tpl_path(n).read_text()
            # every 64-hex literal left must be a pin used by all GOs of this stage
            pins = {"0ff26bf6c0637e9ea45e05086ba7744395c090aee3030d45018983e03f1fdccb", "bfcd599ac6ff537713c6ec977c5fa01350645e91076dd9491a1079be5f9573c1",
                    "e0ba8fd58a7cb76707cbc064abb4ac72d5a91aa26041b9c4f763405684d00a41", "9136b39f0230c6131e15511b550fd03d4138636e76ce7de010b17c18faac037b",
                    "2d2b8998d31037bf721cfdf764d76ba74171b4fab3431b7f72c27c56ddbdf9e3",
                    "6187548e51dc40306b910545a5f71aa914b4c1eec5160eaae3dd2d98bc30c128", "e02035f9c5f7fae77490ff9bbab13d3a106ca056da7a023500186d2bf392eeac"}
            for h in re.findall(r"(?<![0-9a-f])[0-9a-f]{64}(?![0-9a-f])", TOKEN.sub("", t)):
                self.assertIn(h, pins, (n, h))

    def test_reject_inconsistent_repeated_value(self):
        for n in ("PREFLIGHT-IMG", "RESTORE", "REVIEW", "BACKUP"):
            t = fill(tpl_path(n).read_text(), mutate="GOH1")
            self.assertTrue(verify(tpl_path(n), t).startswith("TEXT_STOP"), n)

    def test_reject_change_outside_tokens(self):
        for n in NAMES:
            txt = (ROOT / ("docs/qa/QA525-G6-%s-AUTORIZACION.txt" % n)).read_text().replace("Autorizo", "Autorizo ", 1)
            self.assertTrue(verify(tpl_path(n), txt).startswith("TEXT_STOP"), n)


if __name__ == "__main__":
    unittest.main()
