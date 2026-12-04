#!/usr/bin/env python3
"""Mint the QA525 UAT credential file on the host, interactively, as root.

V2 for the manual cut driver (qa525-manual-cut-e5c40d3a-v2.py): obtains ONE
Keycloak access token (platform operator, superuser) with the password grant of
the public client pmgm-web and writes /root/.qa525-uat-credential (root:root
0600) atomically in the shape read by the driver's read_uat_token:
{"exp": <int epoch of the token>, "operator_token": "<jwt>"}.  The v1 mint
(two tokens, no exp) is NOT compatible with the driver and with
qa525-vnext-root-schema-uat.py only the v1 shape is valid; do not mix them.

Security properties:
- passwords are read only from the controlling terminal without echo; they are
  never accepted as arguments, environment or stdin, never written, logged or
  printed;
- tokens are never printed; output is fixed status lines and minutes of validity;
- TLS is always verified; HTTP error bodies are discarded; the optional
  --via-loopback-port N only changes WHERE the TCP connection goes (127.0.0.1:N,
  e.g. an ssh -R forward when the host has no Internet): the handshake, chain
  and hostname check are still against sistema.granlogiamixta.cl;
- the target is created with O_EXCL|O_NOFOLLOW in a root-only directory and
  replaced by atomic rename only with --replace; a write that makes no progress
  stops (UATMINT_WRITE_INCOMPLETE); failed directory sync after placement is
  UATMINT_PLACED_DURABILITY_UNCERTAIN; failed cleanup of a credential-bearing
  temporary file is UATMINT_TEMP_CLEANUP_UNCERTAIN (or combined with placement
  uncertainty). Inspect only metadata/hash; never print file contents;
- the token is checked for issuer, expiry (> MIN_REMAINING seconds), claims
  and distinctness BEFORE anything is written; on any failure before the
  target is placed nothing is written.  After placement two states are NOT
  "nothing written": UATMINT_PLACED_DURABILITY_UNCERTAIN (directory sync failed,
  or a failed rollback could not prove the target was removed): the target may
  exist; check its mode/hash and decide, never assume it is absent.

Modes: default (mint), --check-only (same logins and checks, plus GET
/api/session/me with each token; writes nothing, needs no root, 60 s minimum
validity so it works with the current 300 s lifespan) and --remove (deletes the
credential file after the cut).

Run manually by the Sponsor in the host terminal. It is not part of the signed
cut and performs no GO, deployment or Keycloak change.
"""
import argparse
import base64
import datetime as dt
import getpass
import http.client
import json
import os
import re
import socket
import ssl
import stat
import sys
import urllib.parse

HOST = "sistema.granlogiamixta.cl"
TOKEN_PATH = "/identity/realms/pmgm/protocol/openid-connect/token"
ISSUER = "https://" + HOST + "/identity/realms/pmgm"
CLIENT_ID = "pmgm-web"
TARGET = "/root/.qa525-uat-credential"
MIN_REMAINING = 2400  # script rejects below 40 min; the UAT itself requires > 1800 s
CHECK_MIN_REMAINING = 60  # --check-only: only proves claims and API authorization
SESSION_PATH = "/api/session/me"
MAX_FILE = 4096  # the driver reads at most 8192 bytes
MAX_TOKEN = 2048
JWT = re.compile(r"[A-Za-z0-9_-]+[.][A-Za-z0-9_-]+[.][A-Za-z0-9_-]+\Z")
USERNAME = re.compile(r"[A-Za-z0-9._@+-]{1,128}\Z")


class Stop(Exception):
    """Fixed code only; never carries secrets."""


def claims_of(token):
    try:
        if type(token) is not str or len(token) > MAX_TOKEN or JWT.fullmatch(token) is None:
            raise ValueError()
        payload = token.split(".")[1]
        claims = json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))
        if type(claims) is not dict:
            raise ValueError()
        return claims
    except Exception:
        raise Stop("UATMINT_TOKEN_MALFORMED") from None


def _as_list(value):
    return value if type(value) is list else [value]


def check_token(token, role, now, min_remaining=MIN_REMAINING):
    """role: 'master' or 'operator'. Mirrors the UAT reader plus the API's role claims."""
    claims = claims_of(token)
    if claims.get("iss") != ISSUER:
        raise Stop("UATMINT_ISSUER_INVALID")
    exp = claims.get("exp")
    if type(exp) is not int or exp <= now.timestamp() + min_remaining:
        raise Stop("UATMINT_LIFESPAN_TOO_SHORT")
    aud = claims.get("aud")
    if "pmgm-api" not in (aud if type(aud) is list else [aud]):
        raise Stop("UATMINT_AUDIENCE_INVALID")
    if claims.get("azp") != CLIENT_ID:
        raise Stop("UATMINT_CLIENT_INVALID")
    nbf = claims.get("nbf")
    if nbf is not None and (type(nbf) is not int or nbf > now.timestamp() + 60):
        raise Stop("UATMINT_NOT_YET_VALID")
    if claims.get("pmgm_scope") != "order":
        raise Stop("UATMINT_CLAIM_SCOPE_MISSING")
    roles = [str(x).lower() for x in _as_list(claims.get("pmgm_role", []))]
    master = "platform_superadmin" in roles
    if role == "master":
        if not master:
            raise Stop("UATMINT_NOT_MASTER")
    else:
        kind = str(claims.get("pmgm_account_kind", "")).lower()
        if master or kind != "superuser":
            raise Stop("UATMINT_NOT_OPERATOR")
    return int((exp - now.timestamp()) // 60)


def request_token(username, password, post):
    form = urllib.parse.urlencode({"grant_type": "password", "client_id": CLIENT_ID,
                                   "username": username, "password": password,
                                   "scope": "openid"})
    status, body = post(form.encode("ascii"))
    try:
        if status != 200:
            raise Stop("UATMINT_AUTH_REJECTED")
        data = json.loads(body)
        token = data["access_token"]
    except Stop:
        raise
    except Exception:
        raise Stop("UATMINT_AUTH_RESPONSE_INVALID") from None
    return token


LOOPBACK_PORT = None  # --via-loopback-port: reach HOST through a local forward (e.g. ssh -R); TLS still verifies HOST


class _LoopbackTLS(http.client.HTTPSConnection):
    """Connect to 127.0.0.1:<port> only; the TLS handshake and certificate check are still against HOST."""

    def __init__(self, port, **kw):
        super().__init__(HOST, 443, **kw)
        self._loopback_port = port

    def connect(self):
        sock = socket.create_connection(("127.0.0.1", self._loopback_port), self.timeout)
        self.sock = self._context.wrap_socket(sock, server_hostname=HOST)


def _connection():
    ctx = ssl.create_default_context()  # verifies chain and hostname; never relaxed
    if LOOPBACK_PORT is None:
        return http.client.HTTPSConnection(HOST, 443, timeout=15, context=ctx)
    return _LoopbackTLS(LOOPBACK_PORT, timeout=15, context=ctx)


def http_post(body):
    conn = _connection()
    try:
        conn.request("POST", TOKEN_PATH, body=body, headers={
            "Content-Type": "application/x-www-form-urlencoded", "Accept": "application/json",
            "Cache-Control": "no-store"})
        resp = conn.getresponse()
        return resp.status, resp.read(65536)
    except Exception:
        raise Stop("UATMINT_NETWORK_FAILED") from None
    finally:
        conn.close()


def http_get(path, token):
    conn = _connection()
    try:
        conn.request("GET", path, headers={"Authorization": "Bearer " + token,
                     "Accept": "application/json", "Cache-Control": "no-store"})
        resp = conn.getresponse()
        resp.read(65536)
        return resp.status
    except Exception:
        raise Stop("UATMINT_NETWORK_FAILED") from None
    finally:
        conn.close()


def _require_safe_directory(directory, uid):
    """The parent must be a real directory owned by root and not writable by group/other."""
    try:
        st = os.lstat(directory)
    except OSError:
        raise Stop("UATMINT_DIRECTORY_UNSAFE") from None
    if not stat.S_ISDIR(st.st_mode) or st.st_uid != uid or (st.st_mode & 0o022):
        raise Stop("UATMINT_DIRECTORY_UNSAFE")


def _require_plain_file(target, uid):
    """--replace and --remove act only on a regular, non-linked, root-owned 0600 file in a safe directory."""
    _require_safe_directory(os.path.dirname(target), uid)
    try:
        st = os.lstat(target)
    except OSError:
        raise Stop("UATMINT_TARGET_UNSAFE") from None
    if (not stat.S_ISREG(st.st_mode) or st.st_nlink != 1 or st.st_uid != uid
            or (st.st_mode & 0o777) != 0o600):
        raise Stop("UATMINT_TARGET_UNSAFE")


def remove_credential(target=TARGET, uid=0, euid=None, out=print):
    if (os.geteuid() if euid is None else euid) != uid:
        raise Stop("UATMINT_ROOT_REQUIRED")
    if not os.path.lexists(target):
        out("OK no existe %s; nada que borrar." % target)
        return
    _require_plain_file(target, uid)
    try:
        os.unlink(target)
    except OSError:
        raise Stop("UATMINT_REMOVE_FAILED") from None
    out("OK credencial borrada: %s" % target)
    out("AVISO: borrar el archivo NO revoca los tokens ya emitidos; siguen validos hasta su expiracion. "
        "Revertir el lifespan no los invalida; la invalidacion de sesiones requiere autorizacion separada.")


def write_atomic(data, target, replace, uid=0):
    """Create target root-only; never follows links; atomic rename; never leaves a temp."""
    directory = os.path.dirname(target)
    _require_safe_directory(directory, uid)
    if os.path.lexists(target):
        if not replace:
            raise Stop("UATMINT_TARGET_EXISTS")
        _require_plain_file(target, uid)
    tmp = os.path.join(directory, ".qa525-uat-credential.tmp-" + str(os.getpid()))
    fd = None
    placed = False
    try:
        fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, 0o600)
        st = os.fstat(fd)
        if st.st_uid != uid or (st.st_mode & 0o777) != 0o600:
            raise Stop("UATMINT_FILE_MODE_INVALID")
        view = memoryview(data)
        while view:
            written = os.write(fd, view)
            if type(written) is not int or written <= 0 or written > len(view):
                raise Stop("UATMINT_WRITE_INCOMPLETE")
            view = view[written:]
        os.fsync(fd)
        os.close(fd)
        fd = None
        if replace:
            os.replace(tmp, target)
            placed = True
        else:
            os.link(tmp, target)  # fails if target appeared meanwhile: no overwrite
            placed = True  # from here on the target exists until proven removed
            try:
                os.unlink(tmp)
            except OSError:
                os.unlink(target)  # never leave a second name for the credential
                placed = False  # rollback proven: the target is gone
                raise
        tmp = None
        dfd = os.open(directory, os.O_RDONLY | os.O_DIRECTORY)
        try:
            os.fsync(dfd)
        finally:
            os.close(dfd)
    except Stop:
        raise
    except FileExistsError:
        raise Stop("UATMINT_TARGET_EXISTS") from None
    except OSError:
        if placed:
            # The target exists, or its removal could not be proven; its state is uncertain, not "nothing written".
            raise Stop("UATMINT_PLACED_DURABILITY_UNCERTAIN") from None
        raise Stop("UATMINT_WRITE_FAILED") from None
    finally:
        close_failed = False
        if fd is not None:
            try:
                os.close(fd)
            except OSError:
                close_failed = True
        temp_cleanup_failed = False
        if tmp is not None:
            try:
                os.unlink(tmp)
            except OSError:
                temp_cleanup_failed = True
        if temp_cleanup_failed:
            code = ("UATMINT_PLACEMENT_AND_TEMP_CLEANUP_UNCERTAIN" if placed
                    else "UATMINT_TEMP_CLEANUP_UNCERTAIN")
            raise Stop(code) from None
        if close_failed:
            raise Stop("UATMINT_FILE_CLOSE_UNCERTAIN") from None


def run(operator_user, *, ask, post, clock, target=TARGET, replace=False,
        uid=0, euid=None, out=print, check_only=False, get=None):
    if not check_only and (os.geteuid() if euid is None else euid) != uid:
        raise Stop("UATMINT_ROOT_REQUIRED")
    if get is None or (check_only and replace):
        raise Stop("UATMINT_CHECK_ONLY_INVALID")
    if type(operator_user) is not str or USERNAME.fullmatch(operator_user) is None:
        raise Stop("UATMINT_USERNAME_INVALID")
    if not check_only and os.path.lexists(target) and not replace:
        raise Stop("UATMINT_TARGET_EXISTS")
    minimum = CHECK_MIN_REMAINING if check_only else MIN_REMAINING
    password = ask("Clave de %s (no se muestra): " % operator_user)
    if type(password) is not str or not password:
        raise Stop("UATMINT_PASSWORD_EMPTY")
    token = request_token(operator_user, password, post)
    password = None
    minutes = check_token(token, "operator", clock(), minimum)
    out("OK operator: claims correctas, vigencia %d min" % minutes)
    # The API verifies signature and authorization; the credential is never
    # written from claims alone (the script only decodes the payload).
    status = get(SESSION_PATH, token)
    if status != 200:
        raise Stop("UATMINT_API_REJECTED_%d" % status if type(status) is int and 100 <= status <= 599
                   else "UATMINT_API_REJECTED")
    out("OK operator: la API acepta el token (GET %s = 200)" % SESSION_PATH)
    tokens = {"operator_token": token, "exp": claims_of(token)["exp"]}
    if check_only:
        out("OK verificacion completa. No se escribio ningun archivo ni se cambio nada.")
        return
    data = json.dumps(tokens, sort_keys=True, separators=(",", ":")).encode("ascii")
    if len(data) > MAX_FILE:
        raise Stop("UATMINT_FILE_TOO_LARGE")
    write_atomic(data, target, replace, uid)
    out("OK credencial escrita en %s (root 0600). No se imprimio ningun token." % target)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--operator-user")
    parser.add_argument("--replace", action="store_true")
    parser.add_argument("--check-only", action="store_true")
    parser.add_argument("--remove", action="store_true")
    parser.add_argument("--via-loopback-port", type=int)
    args = parser.parse_args(argv)
    global LOOPBACK_PORT
    try:
        os.umask(0o077)
        if args.via_loopback_port is not None:
            if args.remove or not 1024 <= args.via_loopback_port <= 65535:
                raise Stop("UATMINT_ARGUMENTS_INVALID")
            LOOPBACK_PORT = args.via_loopback_port
        if args.remove:
            if args.check_only or args.replace or args.operator_user:
                raise Stop("UATMINT_ARGUMENTS_INVALID")
            remove_credential()
            return 0
        if not args.operator_user:
            raise Stop("UATMINT_ARGUMENTS_INVALID")
        if not sys.stdin.isatty() or not sys.stdout.isatty():
            raise Stop("UATMINT_TTY_REQUIRED")
        run(args.operator_user, ask=getpass.getpass, post=http_post,
            clock=lambda: dt.datetime.now(dt.timezone.utc), replace=args.replace,
            check_only=args.check_only, get=http_get)
    except Stop as e:
        print("ERROR " + str(e), file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
