"""Servidor SMTP mínimo para el e2e: acepta todo y guarda cada mensaje en un archivo (#1155)."""
import socketserver, sys, pathlib

SALIDA = pathlib.Path(sys.argv[2])

class Manejador(socketserver.StreamRequestHandler):
    def handle(self):
        w = lambda t: self.wfile.write(t.encode() + b"\r\n")
        w("220 sumidero")
        datos = False; cuerpo = []
        for linea in self.rfile:
            l = linea.decode(errors="replace").rstrip("\r\n")
            if datos:
                if l == ".":
                    datos = False
                    SALIDA.mkdir(parents=True, exist_ok=True)
                    n = len(list(SALIDA.iterdir()))
                    (SALIDA / f"correo-{n}.eml").write_text("\n".join(cuerpo))
                    cuerpo = []; w("250 OK")
                else:
                    cuerpo.append(l)
                continue
            c = l.upper()
            if c.startswith("RCPT TO:"): cuerpo.append("X-Sumidero-Rcpt: " + l[8:].strip().strip("<>"))
            if c.startswith(("EHLO", "HELO")): w("250 sumidero")
            elif c.startswith("DATA"): datos = True; w("354 fin con .")
            elif c.startswith("QUIT"): w("221 adios"); return
            else: w("250 OK")

socketserver.TCPServer.allow_reuse_address = True
with socketserver.ThreadingTCPServer(("127.0.0.1", int(sys.argv[1])), Manejador) as s:
    s.serve_forever()
