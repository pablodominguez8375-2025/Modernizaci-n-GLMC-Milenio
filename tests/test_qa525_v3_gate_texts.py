import importlib.util, pathlib, tempfile, unittest, os
P = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa/operators/qa525-v3-gate-texts-build.py"
sp = importlib.util.spec_from_file_location("g", P); g = importlib.util.module_from_spec(sp); sp.loader.exec_module(g)
C = "cb41b58122f8d11cae39f9ccc6d1b301896637b0"
CUT = dict(go_name="go-cut-aabbccdd.json", go_size=250, go_sha="a"*64, sig_size=314, sig_sha="b"*64, nonce="aabbccdd"+"0"*24,
           op_sha="c"*64, extra_sha="d"*64, plan_sha="7789e031"+"e"*56, epoch_from=1796300000, epoch_to=1796300900,
           clt_from="08:00:00 del 4 de diciembre de 2026", clt_to="08:15:00 del 4 de diciembre de 2026", dictamen=111)

class T(unittest.TestCase):
    def all(self):
        return [g.build("INSTALL-V3", commit=C, dictamen=1), g.build("A0-V3"), g.build("OPSHA", commit=C),
                g.build("MINT", operator_user="op@example.org"), g.build("CUT", cut_values=CUT)]
    def test_shape(self):
        for t in self.all():
            self.assertTrue(t.isascii()); self.assertNotIn("\n", t); self.assertNotIn("`", t); self.assertFalse(t.endswith(" "))
    def test_pins_present(self):
        for t in self.all()[:3]: self.assertIn(g.V3_SHA, t)
        self.assertIn(g.PINS, self.all()[1])
    def test_repo_hashes_are_computed(self):
        h, _ = g.fsha("qa525-driver-install-v3.py"); self.assertIn(h, g.build("INSTALL-V3", commit=C, dictamen=1))
    def test_rejects(self):
        for kw in (dict(gate="INSTALL-V3", commit="x", dictamen=1), dict(gate="INSTALL-V3", commit=C), dict(gate="MINT", operator_user="x"),
                   dict(gate="NOPE"), dict(gate="CUT", cut_values=dict(CUT, epoch_to=CUT["epoch_from"]+901)),
                   dict(gate="CUT", cut_values=dict(CUT, plan_sha="f"*64)), dict(gate="CUT", cut_values=dict(CUT, go_name="go-cut-00000000.json"))):
            with self.assertRaises(g.BuildError): g.build(**kw)
    def test_reloj_cut_matches_its_template_via_the_text_verifier(self):
        import subprocess, sys
        d = tempfile.mkdtemp(); o = os.path.join(d, "r.txt")
        self.assertEqual(g.main(["RELOJ", "--opsha", "e"*64, "--dictamen", "7410627057", "--out", o]), 0)
        v = pathlib.Path(__file__).resolve().parents[1] / "scripts/qa/operators/qa525-gate-text-verify.py"
        tpl = pathlib.Path(__file__).resolve().parents[1] / "docs/qa/templates/CUT-RELOJ.tpl"
        r = subprocess.run([sys.executable, "-I", str(v), str(tpl), o], capture_output=True, text=True)
        self.assertTrue(r.stdout.startswith("TEXT_PASS"), r.stdout + r.stderr)
        text = open(o).read()
        self.assertIn("date -u +%s", text); self.assertNotIn("FIN-CMD", text)
        self.assertEqual(g.main(["RELOJ", "--opsha", "zz", "--dictamen", "7410627057", "--out", o + "2"]), 1)

    def test_cli_exclusive(self):
        d = tempfile.mkdtemp(); o = os.path.join(d, "a.txt")
        self.assertEqual(g.main(["A0-V3", "--out", o]), 0)
        with self.assertRaises(FileExistsError): g.main(["A0-V3", "--out", o])
        self.assertFalse(open(o, "rb").read().endswith(b"\n"))
if __name__ == "__main__": unittest.main()
