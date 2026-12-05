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
    def test_install_v4_and_rehearsal_literals(self):
        t = g.build("INSTALL-V4", commit=C, dictamen=1)
        h, n = g.fsha("qa525-driver-install-v4.py")
        self.assertIn(h, t); self.assertIn("%d bytes" % n, t)
        self.assertIn("qa525-manual-cut-e5c40d3a-v4.py", t); self.assertIn(g.V4_SHA, t)
        self.assertNotIn("V3DI", t); self.assertNotIn("install-v3", t)
        r = t[t.index("(6) Readback"):]  # readback must target the NEW v4 file, never v3
        self.assertIn("-v4.py", r); self.assertNotIn("-v3.py", r); self.assertNotIn(g.V3_SHA, r)
        self.assertIn("Ante cualquier STOP, AssertionError, RC distinto de cero o divergencia: ejecutar sudo -k inmediatamente", t)
        e = g.build("ENSAYO")
        self.assertIn("Ante cualquier STOP o RC distinto de cero, ejecutar sudo -k inmediatamente", e)
        self.assertIn("--cut-rehearsal --pins-sha256 " + g.PINS + " --extra-sha256 " + g.REHEARSAL_EXTRA, e)
        self.assertIn(g.V4_SHA, e)
        for x in (t, e):
            self.assertTrue(x.isascii()); self.assertNotIn("\n", x); self.assertNotIn("`", x)
        with self.assertRaises(g.BuildError): g.build("INSTALL-V4", commit=C)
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

    def test_cutint_form_pins_order_scope_and_reproducible_hash(self):
        import hashlib
        a, b = g.build("CUTINT"), g.build("CUTINT")
        self.assertEqual(a, b)
        self.assertTrue(a.isascii()); self.assertNotIn("\n", a); self.assertNotIn("`", a); self.assertFalse(a.endswith(" "))
        for pin in (g.V3_SHA, g.PINS, g.GO_INSTALL[1], "aee7f39f31f45d8dcad082287b1150f9085598859c0826c85d9abc1a7a221089",
                    "e0d4b92928a53e5d17c97ff6658b58704b57c6a8425a2aa83a351fab88d7d657",
                    "89a68ba673e1a59aa51142e298fb8566fc9ee84a8566e05226c8225b26389a4a",
                    "sha256:7789e0317bfee162570d640e6c2a9f89b0ea20b3e3fc6e3c814699ec8e01f040", "73ec2f16204b22b176f96cb52589d3c873dca10c"):
            self.assertIn(pin, a)
        pos = [a.index(m) for m in ("(1) En Termux", "(2) En Termux", "(3) En glmdch", "(4) Tras sudo -v", "(5) Con la misma sesion sudo", "(6) sudo -k")]
        self.assertEqual(pos, sorted(pos))
        self.assertIn("EPOCH=$(ssh -p 22107 soporte@sistema.granlogiamixta.cl 'date -u +%s')", a)
        self.assertIn('--host-epoch "$EPOCH"', a)
        self.assertIn("[EPOCH, EPOCH+600)", a)
        for scope in ("restaurar el lifespan de Keycloak", "borrar la credencial UAT", "APPLY de datos", "QA_DEPLOY sigue NO_GO",
                      "no se repite el corte", "<HASH_DE_ESTE_TEXTO>"):
            self.assertIn(scope, a)
        self.assertEqual(hashlib.sha256(a.encode()).hexdigest(), "e31d3994e074505494c54991ae9c60e4163bf8110cc9a52f707f2f34d38ad609")

    def test_cli_exclusive(self):
        d = tempfile.mkdtemp(); o = os.path.join(d, "a.txt")
        self.assertEqual(g.main(["A0-V3", "--out", o]), 0)
        with self.assertRaises(FileExistsError): g.main(["A0-V3", "--out", o])
        self.assertFalse(open(o, "rb").read().endswith(b"\n"))
if __name__ == "__main__": unittest.main()
