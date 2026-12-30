#!/usr/bin/env python3
"""QA525 corte v3: genera, de forma reproducible y SIN escribir a mano, los textos literales de autorizacion (ASCII, un solo parrafo,
sin backticks ni salto final) de los gates INSTALL-V3, A0-V3, OPSHA, MINT y CORTE.  Offline, repo only: no toca glmdch ni GitHub.
Los hashes y tamanos de los archivos del repo se CALCULAN de la copia local (no se teclean); los pines fijos (driver, pins, GO installer)
son constantes revisadas.  El texto NO es una autorizacion: la da el Sponsor al pegarlo, tras cotejo (cmp+sha256) y registro.
Usage: qa525-v3-gate-texts-build.py GATE --commit SHA40 [--dictamen ID] [--operator-user U] [--cut-json FILE] --out FILE
  GATE in INSTALL-V3 | A0-V3 | OPSHA | MINT | RELOJ | CUTINT | CUT ;  --cut-json = valores del GO (ver CUT_KEYS).
"""
import argparse
import hashlib
import json
import os
import pathlib
import re
import sys

OPS = pathlib.Path(__file__).resolve().parent
REPO_URL = "https://raw.githubusercontent.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario"
DIR = "/opt/centenario/qa525-manual-cut-e5c40d3a/"
V3 = DIR + "qa525-manual-cut-e5c40d3a-v3.py"
V2 = DIR + "qa525-manual-cut-e5c40d3a-v2.py"
V3_SHA, V3_SIZE = "0bae36fd8d04b26671245544bfa42aa1a3e4dcdf55eedbac61584e30dc4a511a", 90135
V4 = DIR + "qa525-manual-cut-e5c40d3a-v4.py"
V4_SHA, V4_SIZE = "3d30be0d520145c4b0dfeb0ca2b6542034ae3ab87d8cdb6b4798a5b084ceb8a4", 95120
REHEARSAL_EXTRA = "89a68ba673e1a59aa51142e298fb8566fc9ee84a8566e05226c8225b26389a4a"
V2_SHA = "f1d87d84691946611890f42b6175ecf0beadafb6dfda07613a10efccdd8f95f7"
PINS = "a336e3a71789e7e87c4ea7e25eb7ccaab1121d65d723a5b1768c20053e851e34"
PLAN_PREFIX = "7789e031"
GO_DIR = "/var/lib/pmgm-qa525-manual-cut-e5c40d3a"
GO_INSTALL = ("/home/soporte/qa525-go-install-v1.py", "bfcd599ac6ff537713c6ec977c5fa01350645e91076dd9491a1079be5f9573c1")
MINT = ("/home/soporte/qa525-uat-credential-mint-v2b.py", "3f786c1842f1fadfe3d70fe8999a436b853649e79deb859a944f31ae9e16d2fa", 15287)
CRED = "/root/.qa525-uat-credential"
WRAP = ("python3 -I -c 'import hashlib,sys;p=sys.argv[1];d=open(p,\"rb\").read();assert hashlib.sha256(d).hexdigest()==sys.argv[2];"
        "sys.argv=[p]+sys.argv[3:];exec(compile(d,p,\"exec\"),{\"__file__\":p,\"__name__\":\"__main__\"})'")
STAT = "stat -c '%F %U %a %s %h %n'"
HEX64, HEX32, HEX8 = re.compile(r"[0-9a-f]{64}\Z"), re.compile(r"[0-9a-f]{32}\Z"), re.compile(r"[0-9a-f]{8}\Z")
CUT_KEYS = ("go_name", "go_size", "go_sha", "sig_size", "sig_sha", "nonce", "op_sha", "extra_sha", "plan_sha",
            "epoch_from", "epoch_to", "clt_from", "clt_to", "dictamen")


class BuildError(Exception):
    pass


def fsha(name):
    data = (OPS / name).read_bytes()
    return hashlib.sha256(data).hexdigest(), len(data)


def raw(commit, name):
    return "%s/%s/scripts/qa/operators/%s" % (REPO_URL, commit, name)


def need(cond, code):
    if not cond:
        raise BuildError(code)


def common_end():
    return ("Cualquier STOP, AssertionError o divergencia cierra la operacion sin reintento y no se repite ni se limpia a mano; "
            "cada gate no mencionado aqui exige su propia autorizacion literal. Pego las salidas integras, que no contienen secretos")


def install_v3(commit, dictamen, _fsha=None, _n=None):
    sha, size = _fsha or fsha("qa525-driver-install-v3.py")
    n = _n or "qa525-driver-install-v3.py"
    return (
        "Autorizo, en glmdch, G6 INSTALL-V3 (DRIVER-INSTALL-V3, dictamen de ChatGPT en el comentario %s; instala el driver corregido del corte con el "
        "inventario de locks de solo lectura; efectos: copiar UN script a /home/soporte y, con apply, crear UN archivo NUEVO root 0644 nlink 1 de forma "
        "exclusiva, %s (%d bytes, sha256 %s), que NO existe hoy; el driver v2 %s, el driver G6, el superseded, las 11 librerias y la libreria de evidencia "
        "se verifican y NO se tocan; sin ejecutar el driver, sin Keycloak, sin credencial UAT, sin docker ni compose, sin parar ni reiniciar nada), sobre el "
        "commit %s del PR 1099, en este orden y de a un comando, UN unico intento por paso mutante: "
        "(1) En mi Termux: cd ~ && curl -fsSL -o %s %s && sha256sum %s && wc -c %s ; debe ser %s de %d bytes; si diverge, STOP. "
        "(2) UNA transferencia con creacion exclusiva (falla si existe): ssh -p 22107 soporte@sistema.granlogiamixta.cl 'set -C; cat > /home/soporte/%s' < %s . "
        "(3) Sin sudo, en glmdch: %s /home/soporte/%s && sha256sum /home/soporte/%s ; %d bytes, nlink 1, hash %s; si diverge, STOP. "
        "(4) Tras sudo -v mio, solo lectura: sudo %s /home/soporte/%s %s preflight ; salida esperada V3DI_PREFLIGHT_OK bind=<dev:ino> uid=0 libs=11 v2=%s v3=%s ; "
        "cualquier V3DI_STOP, STOP. "
        "(5) Con la misma sesion sudo y tras el visto bueno de Claude sobre esa salida, UN unico intento de instalar, copiando el valor bind EXACTO del preflight: "
        "sudo %s /home/soporte/%s %s apply <bind> ; salida esperada V3DI_APPLY_OK uid=0 v3=%s v2=%s ; si falla a mitad, el propio instalador aparta lo creado "
        "(.apply-failed-20261203) y no se limpia a mano. "
        "(6) Readback sin contenido: sudo %s %s && sudo sha256sum %s ; debe ser regular file root 644 %d 1 y hash %s. (7) sudo -k inmediatamente despues. "
        "Este gate no autoriza A0, credencial UAT, GO, corte, Keycloak, migrator, APPLY ni despliegues. %s"
        % (dictamen, V3, V3_SIZE, V3_SHA, V2_SHA, commit,
           n, raw(commit, n), n, n, sha, size, n, n, STAT, n, n, size, sha,
           WRAP, n, sha, V2_SHA, V3_SHA,
           WRAP, n, sha, V3_SHA, V2_SHA,
           STAT, V3, V3, V3_SIZE, V3_SHA, common_end()))


def install_v4(commit, dictamen):
    sha, size = fsha("qa525-driver-install-v4.py")
    n = "qa525-driver-install-v4.py"
    t = install_v3(commit, dictamen, _fsha=(sha, size), _n=n)
    for a, b in (("INSTALL-V3 (DRIVER-INSTALL-V3", "INSTALL-V4 (DRIVER-INSTALL-V4"),
                 ("V3DI_", "V4DI_"),
                 ("instala el driver corregido del corte con el inventario de locks de solo lectura",
                  "instala el driver corregido del corte con clasificacion de Stop y ensayo de solo lectura"),
                 ("el driver v2 %s" % V2_SHA, "el driver v2 %s, el driver v3 %s (%d bytes, sha256 %s)" % (V2_SHA, V3, V3_SIZE, V3_SHA))):
        need(a in t, "V4_TEXT_DERIVE")
        t = t.replace(a, b)
    # the new installed file is the v4 driver, not v3
    t = t.replace(V3 + " (%d bytes, sha256 %s)" % (V3_SIZE, V3_SHA), V4 + " (%d bytes, sha256 %s)" % (V4_SIZE, V4_SHA), 1)
    t = t.replace(" v3=%s" % V3_SHA, " v3=%s" % V4_SHA).replace("V4DI_APPLY_OK uid=0 v3=%s" % V3_SHA, "V4DI_APPLY_OK uid=0 v3=%s" % V4_SHA)
    i = t.index("(6) Readback")
    tail = t[i:].replace(V3 + " ", V4 + " ").replace(V3, V4).replace("%d 1" % V3_SIZE, "%d 1" % V4_SIZE).replace(V3_SHA, V4_SHA)
    t = t[:i] + tail
    stop_close = "Ante cualquier STOP, AssertionError, RC distinto de cero o divergencia: ejecutar sudo -k inmediatamente y cerrar; no continuar ni reintentar."
    t = t.replace("(7) sudo -k inmediatamente despues.", "(7) sudo -k inmediatamente despues. " + stop_close)
    return t


def ensayo():
    return (
        "Autorizo, en glmdch, G6 ENSAYO-RO, UNA ejecucion de SOLO LECTURA del modo --cut-rehearsal del driver v4 ya instalado y verificado (%s, sha256 %s, %d bytes): "
        "no usa GO ni clave OPS, no consume nonce, no toma locks, no escribe archivos, marcadores ni diario, no ejecuta migrator, grants, compose ni cambio alguno, "
        "no usa Keycloak ni la credencial UAT; solo ejecuta, mediante un ejecutor cerrado de solo lectura, docker image inspect y la consulta de historial EF, y "
        "revisa la evidencia G6; imprime solo codigos cerrados; en este orden y de a un comando: "
        "(1) Tras sudo -v mio, UN unico intento: sudo %s %s %s --cut-rehearsal --pins-sha256 %s --extra-sha256 %s ; salida esperada: "
        "QA525_REHEARSAL_PREFLIGHT=PASS o STOP <CODIGO> y QA525_REHEARSAL_VERIFY_BACKUP=PASS o STOP <CODIGO>; cualquier resultado se informa tal cual y no se reintenta. "
        "Ante cualquier STOP o RC distinto de cero, ejecutar sudo -k inmediatamente y cerrar; no continuar ni reintentar. "
        "(2) sudo -k inmediatamente despues. Este gate no autoriza GO, corte, credencial UAT, Keycloak, migrator, APPLY ni despliegues. %s"
        % (V4, V4_SHA, V4_SIZE, WRAP, V4, V4_SHA, PINS, REHEARSAL_EXTRA, common_end()))


def a0_v3():
    return (
        "Autorizo, en glmdch, G6 A0-V3, UNA ejecucion de SOLO LECTURA del modo --a0 del driver corregido ya instalado y verificado (%s, sha256 %s, %d bytes): "
        "no escribe ningun archivo, no crea marcadores ni diario, no usa GO ni la clave OPS, no ejecuta migrator, grants, compose ni cambio alguno, no imprime "
        "secretos ni el contenido de la credencial UAT (solo comprueba que sea root 0600); el chequeo de locks abre cada archivo de lock en solo lectura para leer "
        "sus metadatos y lee /proc/locks, SIN adquirir flock ni escribir nada; lee unicamente el plan, los pins (sha256 %s), el script de grants y el SQL de "
        "compuerta en /root y consulta docker en modo lectura mediante el ejecutor cerrado del driver; en este orden y de a un comando: "
        "(1) Tras sudo -v mio, UN unico intento: sudo %s %s %s --a0 --pins-sha256 %s ; salida esperada: lineas A0_<CHECK>=PASS para todos los chequeos "
        "(incluida A0_LOCKS_FREE) y A0_OVERALL=A0_PASS_READ_ONLY_EVIDENCE; cualquier STOP o A0_OVERALL distinto cierra la operacion sin reintento y se informa "
        "tal cual. (2) sudo -k inmediatamente despues. Si es PASS queda a la vista para la autorizacion del corte, que exige su propio GO firmado y su propia "
        "autorizacion literal; este gate no autoriza el corte, restaurar el lifespan de Keycloak, borrar la credencial UAT, migrator, APPLY ni despliegues. "
        "Pego la salida integra, que no contiene secretos" % (V3, V3_SHA, V3_SIZE, PINS, WRAP, V3, V3_SHA, PINS))


def opsha(commit):
    h, hs = fsha("qa525-cut-v2-op-sha-ro.py")
    b, bs = fsha("qa525-cut-go-build.py")
    hn, bn = "qa525-cut-v2-op-sha-ro-b.py", "qa525-cut-go-build-b.py"
    return (
        "Autorizo, en glmdch, G6 OPSHA-V3, calculo de SOLO LECTURA del hash de operacion (op_sha256) que el GO firmado del corte debe ligar, sobre el commit %s "
        "del PR 1099; unico efecto en glmdch: copiar UN script nuevo a /home/soporte (creacion exclusiva, no debe existir); el script, ejecutado como root, "
        "no escribe ningun archivo, no toma locks, no gasta marcadores, no usa GO ni la clave OPS, no ejecuta migrator, grants, compose ni cambio alguno, y solo "
        "imprime hashes (nunca contenido de archivos); lee unicamente, con las mismas funciones del driver v3 pinado, los archivos del plan, pins, grants, SQL de "
        "compuerta y extra en /root; en este orden y de a un comando: "
        "(1) En mi Termux: cd ~ && curl -fsSL -o %s %s && sha256sum %s && wc -c %s ; debe ser %s de %d bytes; si diverge, STOP. "
        "(2) En mi Termux, descargar tambien el constructor del GO (sin efectos en glmdch): curl -fsSL -o %s %s && sha256sum %s && wc -c %s ; debe ser %s de %d bytes; si diverge, STOP. "
        "(3) UNA transferencia con creacion exclusiva (falla si existe): ssh -p 22107 soporte@sistema.granlogiamixta.cl 'set -C; cat > /home/soporte/%s' < %s . "
        "(4) Sin sudo, en glmdch: %s /home/soporte/%s && sha256sum /home/soporte/%s ; %d bytes, nlink 1, hash %s; si diverge, STOP. "
        "(5) Tras sudo -v mio, UN unico intento, solo lectura: sudo %s /home/soporte/%s %s %s %s --pins-sha256 %s ; salida esperada, en orden alfabetico, "
        "OPSHA_DRIVER_SHA256=%s, OPSHA_EXTRA_SHA256=<64 hex>, OPSHA_OP_SHA256=<64 hex>, OPSHA_PINS_SHA256=%s, OPSHA_PLAN_SHA256=<64 hex que empieza con %s> y "
        "QA525_CUT_OPSHA=PASS ; cualquier STOP cierra la operacion sin reintento y se informa tal cual. (6) sudo -k inmediatamente despues. "
        "Este gate no autoriza el corte, el GO firmado, instalar archivos de GO, restaurar el lifespan de Keycloak, borrar la credencial UAT, migrator, APPLY ni "
        "despliegues; cada uno exige su propia autorizacion literal. Pego las salidas integras, que no contienen secretos"
        % (commit, hn, raw(commit, "qa525-cut-v2-op-sha-ro.py"), hn, hn, h, hs, bn, raw(commit, "qa525-cut-go-build.py"), bn, bn, b, bs,
           hn, hn, STAT, hn, hn, hs, h, WRAP, hn, h, V3, V3_SHA, PINS, V3_SHA, PINS, PLAN_PREFIX))


def mint(operator_user):
    need(operator_user and re.fullmatch(r"[A-Za-z0-9._%+-]{1,64}@[A-Za-z0-9.-]{1,120}", operator_user), "OPERATOR_USER_INVALID")
    p, s, n = MINT
    return (
        "Autorizo, en glmdch, G6 MINT-V3 (REEMPLAZO de la credencial UAT vencida), UNA sola ejecucion de mint, UNICO efecto en QA: reemplazar por rename atomico "
        "el archivo %s (regular, root 0600, nlink 1, de un mint anterior ya vencido) por uno nuevo con SOLO {exp, operator_token} del operador %s (cuenta "
        "Superusuario, NO Master) obtenido por el grant de password contra el Keycloak publico (https://sistema.granlogiamixta.cl/identity, realm pmgm, cliente "
        "pmgm-web), tras verificar emisor, vigencia, claims y GET /api/session/me = 200; glmdch no tiene salida a Internet, por lo que el trafico va por un "
        "reenvio temporal ssh -R de mi Termux hacia 127.0.0.1:18444 de glmdch (solo loopback, sin cambiar configuracion del servidor, firewall ni DNS) y el script "
        "sigue verificando el certificado contra sistema.granlogiamixta.cl; ningun otro archivo, valor de Keycloak, usuario ni servicio se cambia; la clave del "
        "operador la teclea el Sponsor SOLO en su terminal (prompt sin eco), nunca en este chat ni en argumentos, archivos ni salidas; el script no imprime tokens; "
        "el script %s ya esta en glmdch (%d bytes, sha256 %s, PR 1098 commit 523ff2b50cf15a68c6a95c3cfab45a7c5712a3e5); de a un comando: "
        "(1) Sin sudo, en glmdch: %s %s && sha256sum %s ; %d bytes, nlink 1, hash %s; si diverge, STOP. "
        "(2) En mi Termux, abrir y dejar abierta la sesion del reenvio: ssh -p 22107 -R 127.0.0.1:18444:sistema.granlogiamixta.cl:443 soporte@sistema.granlogiamixta.cl ; si no abre, STOP. "
        "(3) En otra sesion de glmdch, verificacion previa sin escritura ni root, interactiva (yo tecleo la clave): %s %s %s --operator-user %s --via-loopback-port 18444 --check-only ; "
        "salida esperada OK operator: claims correctas..., OK operator: la API acepta el token..., OK verificacion completa. No se escribio ningun archivo...; cualquier ERROR, STOP. "
        "(4) Tras sudo -v mio, UN unico intento, interactivo: sudo %s %s %s --operator-user %s --via-loopback-port 18444 --replace ; salida esperada OK operator..., "
        "OK operator: la API acepta..., OK credencial escrita en %s (root 0600). No se imprimio ningun token. ; cualquier ERROR o UATMINT_PLACED_DURABILITY_UNCERTAIN "
        "cierra la operacion sin reintento y se informa el estado exacto. (5) Readback sin contenido: sudo %s %s ; debe ser regular file root 600 nlink 1. "
        "(6) sudo -k y cerrar la sesion del reenvio (exit). Este gate no autoriza A0, el corte, borrar la credencial, restaurar el lifespan, migrator, APPLY, merge ni "
        "despliegue; el token vive unas 2 horas y el corte exige al menos 1800 s restantes, por lo que el corte se hace de inmediato despues. Pego las salidas integras, que no contienen secretos"
        % (CRED, operator_user, p, n, s, STAT, p, p, n, s, WRAP, p, s, operator_user, WRAP, p, s, operator_user, CRED, STAT, CRED))


def reloj(opsha, dictamen):
    """RELOJ-CUT: the read-only clock gate for the cut GO, built from docs/qa/templates/CUT-RELOJ.tpl (single source; verified by
    qa525-gate-text-verify.py).  Tokens: OPSHA (64 hex) and DICTAMEN (comment id of the OPSHA-V3 review)."""
    need(opsha and HEX64.fullmatch(opsha) is not None, "OPSHA_INVALID")
    need(type(dictamen) is int and 10**8 <= dictamen < 10**12, "DICTAMEN_REQUIRED")
    tpl = (OPS.parent.parent.parent / "docs/qa/templates/CUT-RELOJ.tpl").read_text()
    out = re.sub(r"<<OPSHA:[^>]*>>", opsha, tpl, count=1)
    return re.sub(r"<<DICTAMEN:[^>]*>>", str(dictamen), out, count=1)


def cutint():
    """CUTINT: ONE literal for clock read + GO build/sign (Termux) + exclusive transfer + GO install + the cut.  It contains NO value that
    exists only at run time (epoch, nonce, GO/signature hashes and sizes): those are named placeholders, computed by the commands
    themselves, and the glmdch-side commands must show Termux and glmdch values identical before anything mutating runs.  Because the text
    is fixed, its own sha256 (the --authorization-sha256 argument) is known in advance and ChatGPT can dictaminate it BEFORE the run."""
    gi, gis = GO_INSTALL
    op = "e0d4b92928a53e5d17c97ff6658b58704b57c6a8425a2aa83a351fab88d7d657"
    extra = "89a68ba673e1a59aa51142e298fb8566fc9ee84a8566e05226c8225b26389a4a"
    plan = "sha256:7789e0317bfee162570d640e6c2a9f89b0ea20b3e3fc6e3c814699ec8e01f040"
    gb = ("qa525-cut-go-build-b.py", "aee7f39f31f45d8dcad082287b1150f9085598859c0826c85d9abc1a7a221089")
    return (
        "Autorizo, en glmdch y en mi Termux, G6 CORTE-V3 INTEGRADO (dictamen de ChatGPT registrado en #1099 ANTES de que yo pegue esta autorizacion; regla fija del Sponsor: sin micro entregas, "
        "un solo gate para reloj, GO, transferencia, instalacion del GO y corte), UNA ejecucion del corte manual supervisado de e5c40d3a con el driver v3 "
        "ya instalado (%s, sha256 %s), con plan_sha256 %s, extra_sha256 %s y op_sha256 %s, pins %s y la credencial UAT vigente recien creada por MINT-V3; "
        "efectos autorizados, y SOLO estos: (a) UNA lectura del reloj de glmdch por ssh (date -u +%%s, sin sudo); (b) en mi Termux, construir con el constructor "
        "%s (copia local del archivo versionado qa525-cut-go-build.py del commit 73ec2f16204b22b176f96cb52589d3c873dca10c, ya descargado de su URL raw con ref fija y verificado: sha256 %s, 6048 bytes) y firmar con mi clave OPS (ssh-keygen -Y sign, namespace qa525-go-cut-v1@pmgm) UN unico GO de comando cut "
        "ligado a op_sha256 %s y al driver %s, con TTL de 900 s y nonce aleatorio de 32 hex generado por el constructor, nombre fijo qa525-go-cut-20261204.json "
        "y su firma .sig; (c) transferir esos dos archivos a /home/soporte con creacion exclusiva; (d) instalarlos como root 0600 en %s con %s (sha256 %s); "
        "(e) el corte que describe el driver (esquema EF 100->104 con el migrador pinado, grants del plan, reemplazo de API y WEB por las imagenes del plan y "
        "verificacion UAT de solo lectura). Valores que SOLO existen al ejecutar y no pueden estar en este texto: EPOCH (reloj de glmdch), NONCE, GO_SIZE, "
        "GO_SHA, SIG_SIZE, SIG_SHA; los calculan los propios comandos, Claude los copia sin alterarlos desde la salida de Termux a los comandos de glmdch, y el "
        "primer comando de glmdch debe mostrar stat y sha256 identicos a los de Termux y un date -u +%%s dentro de la ventana [EPOCH, EPOCH+600), es decir mayor o igual que EPOCH y menor que EPOCH+600 (se rechaza tambien un reloj anterior a EPOCH); si no, STOP sin ejecutar nada "
        "mas y el GO se descarta (un GO nuevo exige autorizacion nueva). Orden, de a un bloque y un unico intento por paso mutante: "
        "(1) En Termux, en un unico bloque encadenado con &&: cd ~ && EPOCH=$(ssh -p 22107 soporte@sistema.granlogiamixta.cl 'date -u +%%s') && "
        "case \"$EPOCH\" in [0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]) echo EPOCH=$EPOCH ;; *) false ;; esac && "
        "python3 qa525-cut-go-build-b.py --op-sha256 %s --driver-sha256 %s --host-epoch \"$EPOCH\" --ttl 900 --out qa525-go-cut-20261204.json && "
        "ssh-keygen -Y sign -f ~/.ssh/qa525-ops -n qa525-go-cut-v1@pmgm qa525-go-cut-20261204.json && "
        "sha256sum qa525-go-cut-20261204.json qa525-go-cut-20261204.json.sig && wc -c qa525-go-cut-20261204.json qa525-go-cut-20261204.json.sig FIN-CMD ; "
        "la lectura del reloj queda ligada al GO porque EPOCH se captura y valida en el mismo bloque y es el valor exacto que recibe --host-epoch. "
        "(2) En Termux, UNA transferencia exclusiva por archivo (falla si existe): ssh -p 22107 soporte@sistema.granlogiamixta.cl 'set -C; cat > /home/soporte/<NOMBRE>' < <NOMBRE> FIN-CMD, "
        "para qa525-go-cut-20261204.json y qa525-go-cut-20261204.json.sig. "
        "(3) En glmdch, sin sudo: stat -c '%%F %%U %%a %%s %%h %%n', sha256sum de ambos archivos y de %s, y date -u +%%s. "
        "(4) Tras sudo -v mio, UN unico intento: sudo %s %s %s install /home/soporte/qa525-go-cut-20261204.json GO_SHA /home/soporte/qa525-go-cut-20261204.json.sig SIG_SHA ; "
        "salida esperada G6GI_INSTALLED=2. "
        "(5) Con la misma sesion sudo, UN unico intento: sudo %s %s %s --cut --authorization-sha256 <HASH_DE_ESTE_TEXTO> --pins-sha256 %s --extra-sha256 %s "
        "--go %s/qa525-go-cut-20261204.json --go-sig %s/qa525-go-cut-20261204.json.sig ; salida esperada QA525_MANUAL_CUT=PASS UAT_PASS. "
        "(6) sudo -k inmediatamente despues. <HASH_DE_ESTE_TEXTO> es el sha256 del archivo de esta autorizacion, que Claude entrega junto con el comando del paso (5). "
        "Cualquier QA525_MANUAL_CUT=STOP <CODIGO>, G6GI_STOP, AssertionError o divergencia cierra la operacion sin reintento: no se repite el corte, no se reutiliza el "
        "nonce ni esta autorizacion, no se ejecuta migrator, down, compose ni limpieza a mano, y se actua solo segun el runbook de STOP con autorizacion nueva. "
        "Este gate no autoriza restaurar el lifespan de Keycloak, borrar la credencial UAT, P6 a P11, APPLY de datos, merge ni despliegue; QA_DEPLOY sigue NO_GO. "
        "Pego las salidas integras, que no contienen secretos"
        % (V3, V3_SHA, plan, extra, op, PINS, gb[0], gb[1], op, V3_SHA, GO_DIR, gi, gis,
           op, V3_SHA, gi, WRAP, gi, gis, WRAP, V3, V3_SHA, PINS, extra, GO_DIR, GO_DIR))


def cut(v):
    need(set(v) == set(CUT_KEYS), "CUT_JSON_KEYS")
    for k in ("go_sha", "sig_sha", "op_sha", "extra_sha", "plan_sha"):
        need(HEX64.fullmatch(v[k]) is not None, "CUT_%s_INVALID" % k.upper())
    need(HEX32.fullmatch(v["nonce"]) is not None, "CUT_NONCE_INVALID")
    need(v["plan_sha"].startswith(PLAN_PREFIX), "CUT_PLAN_PREFIX")
    need(re.fullmatch(r"go-cut-[0-9a-f]{8}\.json", v["go_name"]) and v["go_name"][7:15] == v["nonce"][:8], "CUT_GO_NAME_INVALID")
    for k in ("go_size", "sig_size", "epoch_from", "epoch_to", "dictamen"):
        need(type(v[k]) is int and v[k] > 0, "CUT_%s_INVALID" % k.upper())
    need(0 < v["epoch_to"] - v["epoch_from"] <= 900, "CUT_WINDOW_INVALID")
    need(all(type(v[k]) is str and re.fullmatch(r"[0-9:]{8} del [0-9]{1,2} de [a-z]+ de [0-9]{4}", v[k]) for k in ("clt_from", "clt_to")),
         "CUT_CLT_INVALID")
    g, sg = v["go_name"], v["go_name"] + ".sig"
    gi, gis = GO_INSTALL
    return (
        "Autorizo, en glmdch, G6 CORTE-V3 (dictamen de ChatGPT en el comentario %d), UNA ejecucion del corte manual supervisado de e5c40d3a con el driver v3 instalado "
        "(%s, sha256 %s): efectos autorizados, y solo estos: copia exclusiva del GO firmado y su firma a %s (root 0600), y el corte descrito por el driver "
        "(esquema EF 100->104 con el migrador pinado, grants del plan, reemplazo de API y WEB por las imagenes del plan, verificacion UAT de solo lectura con la "
        "credencial UAT vigente), con plan_sha256 %s, extra sha256 %s y op_sha256 %s; la clave OPS firmo el GO (namespace qa525-go-cut-v1@pmgm, comando cut, "
        "nonce %s, driver %s), valido solo entre los epochs %d y %d del reloj de glmdch (%s a %s hora Chile); no empezare antes de %s hora Chile. "
        "En este orden y de a un comando: (1) UNA transferencia desde mi Termux a /home/soporte de exactamente dos archivos, cada una con creacion exclusiva "
        "(falla si el destino existe): %s (%d bytes, sha256 %s) y %s (%d bytes, sha256 %s), con la forma ssh -p 22107 soporte@sistema.granlogiamixta.cl "
        "'set -C; cat > /home/soporte/<NOMBRE>' < <NOMBRE>. "
        "(2) Sin sudo, en una sola linea: stat -c '%%F %%U %%a %%s %%h %%n' y sha256sum de ambos archivos y de %s y date -u +%%s, que debe estar entre %d y %d; "
        "el instalador debe dar %s; si no, STOP sin ejecutar nada mas y el GO se descarta. "
        "(3) Tras sudo -v mio, UN unico intento: sudo %s %s %s install /home/soporte/%s %s /home/soporte/%s %s ; salida esperada G6GI_INSTALLED=2. "
        "(4) Dentro de la ventana y con la misma sesion sudo, UN unico intento: sudo %s %s %s --cut --authorization-sha256 <HASH_DE_ESTE_TEXTO> --pins-sha256 %s "
        "--extra-sha256 %s --go %s/%s --go-sig %s/%s ; salida esperada QA525_MANUAL_CUT=PASS UAT_PASS ; cualquier QA525_MANUAL_CUT=STOP <CODIGO> o divergencia "
        "cierra la operacion sin reintento: no se repite el corte, no se reutiliza el nonce ni esta autorizacion, no se ejecuta migrator, down, compose ni "
        "limpieza a mano, y se actua solo segun el runbook de STOP con autorizacion nueva. (5) sudo -k inmediatamente despues. "
        "<HASH_DE_ESTE_TEXTO> es el sha256 del archivo de esta autorizacion, que Claude entrega junto con la linea final del paso (4). "
        "Este gate no autoriza restaurar el lifespan de Keycloak, borrar la credencial UAT, P6 a P11, APPLY de datos, merge ni despliegue; QA_DEPLOY sigue NO_GO. "
        "Pego las salidas integras, que no contienen secretos"
        % (v["dictamen"], V3, V3_SHA, GO_DIR, v["plan_sha"], v["extra_sha"], v["op_sha"], v["nonce"], V3_SHA, v["epoch_from"], v["epoch_to"],
           v["clt_from"], v["clt_to"], v["clt_from"],
           g, v["go_size"], v["go_sha"], sg, v["sig_size"], v["sig_sha"], gi, v["epoch_from"], v["epoch_to"], gis,
           WRAP, gi, gis, g, v["go_sha"], sg, v["sig_sha"],
           WRAP, V3, V3_SHA, PINS, v["extra_sha"], GO_DIR, g, GO_DIR, sg))


def _mark_command_ends(text):
    """Make every command end unambiguous: a shell command copied from the literal must not swallow the prose that follows it
    (e.g. a trailing ' .' would become an argument).  The marker FIN-CMD is NOT part of the command."""
    out = re.sub(r" ; (?=(?:debe |salida |\d+ bytes|cualquier ))", " FIN-CMD ; ", text)
    out = re.sub(r" \. (?=\(\d\) )", " FIN-CMD. ", out)
    need(out != text and " FIN-CMD" in out or text.startswith(("Autorizo, en glmdch, G6 CORTE-V3", "Autorizo, en glmdch y en mi Termux, G6 CORTE-V3 INTEGRADO", "Autorizo, en glmdch, UNA lectura de solo lectura del reloj")),
         "FIN_CMD_MARKS_MISSING")
    return out.rstrip() + ". La marca FIN-CMD delimita el fin de cada comando y no forma parte de el" if " FIN-CMD" in out else out


def build(gate, commit=None, dictamen=None, operator_user=None, cut_values=None, opsha_hash=None):
    if gate in ("INSTALL-V3", "INSTALL-V4", "OPSHA"):
        need(commit and re.fullmatch(r"[0-9a-f]{40}", commit), "COMMIT_INVALID")
    if gate == "INSTALL-V3":
        need(type(dictamen) is int and dictamen > 0, "DICTAMEN_REQUIRED")
        text = install_v3(commit, dictamen)
    elif gate == "INSTALL-V4":
        need(type(dictamen) is int and dictamen > 0, "DICTAMEN_REQUIRED")
        text = install_v4(commit, dictamen)
    elif gate == "ENSAYO":
        text = ensayo()
    elif gate == "A0-V3":
        text = a0_v3()
    elif gate == "OPSHA":
        text = opsha(commit)
    elif gate == "MINT":
        text = mint(operator_user)
    elif gate == "RELOJ":
        text = reloj(opsha_hash, dictamen)
    elif gate == "CUTINT":
        text = cutint()
    elif gate == "CUT":
        text = cut(cut_values or {})
    else:
        raise BuildError("GATE_UNKNOWN")
    text = _mark_command_ends(text)
    need(text.isascii() and "\n" not in text and "`" not in text, "TEXT_INVALID")
    return text


def main(argv=None):
    ap = argparse.ArgumentParser(allow_abbrev=False)
    ap.add_argument("gate")
    ap.add_argument("--commit")
    ap.add_argument("--dictamen", type=int)
    ap.add_argument("--operator-user")
    ap.add_argument("--opsha")
    ap.add_argument("--cut-json")
    ap.add_argument("--out", required=True)
    a = ap.parse_args(argv)
    try:
        values = json.load(open(a.cut_json)) if a.cut_json else None
        text = build(a.gate, a.commit, a.dictamen, a.operator_user, values, a.opsha)
    except BuildError as exc:
        sys.stdout.write("QA525_V3_GATE_TEXT=STOP %s\n" % exc)
        return 1
    fd = os.open(a.out, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, 0o644)  # never overwrites; no trailing newline
    try:
        os.write(fd, text.encode("ascii"))
    finally:
        os.close(fd)
    sys.stdout.write("QA525_V3_GATE_TEXT=%s bytes=%d sha256=%s\n" % (a.gate, len(text), hashlib.sha256(text.encode()).hexdigest()))
    return 0


if __name__ == "__main__":
    sys.exit(main())
