import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VERIFY = ROOT / "scripts/qa/operators/qa525-gate-text-verify.py"
NAMES = ["COPYOUT", "COPYIN", "PREFLIGHT-IMG", "RESTORE", "REVIEW"]


class GateTemplates(unittest.TestCase):
    def test_committed_templates_accept_approved_texts(self):
        for n in NAMES:
            r = subprocess.run([sys.executable, str(VERIFY), str(ROOT / ("docs/qa/templates/G6-%s.tpl" % n)),
                                str(ROOT / ("docs/qa/QA525-G6-%s-AUTORIZACION.txt" % n))], capture_output=True, text=True)
            self.assertTrue(r.stdout.startswith("TEXT_PASS"), (n, r.stdout))

    def test_template_rejects_changed_pinned_value(self):
        for n in NAMES:
            txt = (ROOT / ("docs/qa/QA525-G6-%s-AUTORIZACION.txt" % n)).read_text()
            bad = txt.replace("Autorizo", "Autorizo ", 1)
            with tempfile.TemporaryDirectory() as d:
                p = Path(d) / "t.txt"
                p.write_text(bad)
                r = subprocess.run([sys.executable, str(VERIFY), str(ROOT / ("docs/qa/templates/G6-%s.tpl" % n)), str(p)],
                                   capture_output=True, text=True)
                self.assertTrue(r.stdout.startswith("TEXT_STOP"), (n, r.stdout))


if __name__ == "__main__":
    unittest.main()
