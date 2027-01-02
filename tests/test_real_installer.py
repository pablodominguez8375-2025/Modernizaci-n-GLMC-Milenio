"""#1155: reglas del renderizador del perfil «servidor real» (sin Docker)."""
import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location("render_real", ROOT / "scripts/real/render-real.py")
render = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(render)

SUBJECT = "3f1c2a4b-5d6e-4f70-8a9b-0c1d2e3f4a5b"
ORIGIN = "https://192.168.2.133"


def base_env(**extra):
    env = {"PMGM_REAL_PUBLIC_URL": ORIGIN, "PMGM_REAL_MASTER_SUBJECT": SUBJECT, "PMGM_REAL_TLS": "internal"}
    env.update(extra)
    return env


class RealInstallerRenderTest(unittest.TestCase):
    def render(self, **extra):
        with tempfile.TemporaryDirectory() as tmp:
            render.main(base_env(**extra), Path(tmp))
            return (json.loads((Path(tmp) / "pmgm-realm.json").read_text(encoding="utf-8")),
                    (Path(tmp) / "Caddyfile").read_text(encoding="utf-8"))

    def test_real_server_has_only_the_master(self):
        realm, _ = self.render()
        self.assertEqual([u["username"] for u in realm["users"]], ["admin"])
        master = realm["users"][0]
        self.assertEqual(master["id"], SUBJECT)
        self.assertIn("platform_superadmin", master["realmRoles"])
        self.assertEqual(master["attributes"]["pmgm_scope"], ["order"])
        self.assertTrue(master["credentials"][0]["temporary"])
        self.assertEqual(master["requiredActions"], ["UPDATE_PASSWORD"])
        self.assertEqual(master["credentials"][0]["value"], "${PMGM_REAL_MASTER_PASSWORD}")
        self.assertEqual(realm["sslRequired"], "external")

    def test_synthetic_users_never_get_a_second_master(self):
        realm, _ = self.render(PMGM_REAL_SYNTHETIC_USERS="true", PMGM_REAL_MASTER_PASSWORD_TEMPORARY="false")
        masters = [u["username"] for u in realm["users"] if "platform_superadmin" in u.get("realmRoles", [])]
        self.assertEqual(masters, ["admin"])
        self.assertGreater(len(realm["users"]), 10)
        self.assertFalse(realm["users"][0]["credentials"][0]["temporary"])
        self.assertEqual(realm["users"][0]["requiredActions"], [])

    def test_web_client_only_accepts_public_origin(self):
        for synthetic, grants in (("false", False), ("true", True)):
            realm, _ = self.render(PMGM_REAL_SYNTHETIC_USERS=synthetic)
            client = next(c for c in realm["clients"] if c["clientId"] == "pmgm-web")
            self.assertEqual(client["redirectUris"], [ORIGIN + "/auth/callback"])
            self.assertEqual(client["webOrigins"], [ORIGIN])
            self.assertEqual(client["attributes"]["post.logout.redirect.uris"], ORIGIN + "/auth/logout")
            self.assertIs(client["directAccessGrantsEnabled"], grants)

    def test_caddy_tls_modes_and_admin_console_closed(self):
        _, internal = self.render()
        self.assertTrue(internal.startswith("{\n    default_sni 192.168.2.133\n}\n\n192.168.2.133 {\n    tls internal\n"))
        _, named = self.render(PMGM_REAL_PUBLIC_URL="https://sistema.ejemplo.cl")
        self.assertTrue(named.startswith("sistema.ejemplo.cl {\n    tls internal\n"))
        self.assertIn("respond @denyIdentityAdmin", internal)
        _, acme = self.render(PMGM_REAL_TLS="acme")
        self.assertNotIn("tls ", acme.split("encode")[0])
        _, archivo = self.render(PMGM_REAL_TLS="archivo")
        self.assertIn("tls /etc/caddy/tls/cert.pem /etc/caddy/tls/key.pem", archivo)

    def test_rejects_bad_inputs(self):
        for env in (base_env(PMGM_REAL_PUBLIC_URL="http://x.cl"), base_env(PMGM_REAL_PUBLIC_URL="https://x.cl/ruta"),
                    base_env(PMGM_REAL_MASTER_SUBJECT="no-uuid"), base_env(PMGM_REAL_TLS="otro"),
                    base_env(PMGM_REAL_SYNTHETIC_USERS="si")):
            with tempfile.TemporaryDirectory() as tmp, self.assertRaises(render.RenderError):
                render.main(env, Path(tmp))

    def test_compose_publishes_only_the_gateway(self):
        text = (ROOT / "infrastructure/real/docker-compose.real.yml").read_text(encoding="utf-8")
        self.assertEqual(text.count("    ports:"), 1)
        self.assertIn('DemoData__Enabled: "false"', text)
        self.assertNotIn('DemoData__Enabled: "true"', text)
        self.assertIn("Username=pmgm_runtime", text)
        self.assertIn("Authentication__Issuer: ${PMGM_REAL_PUBLIC_URL}/identity/realms/pmgm", text)

    def test_installer_provides_the_smtp_encryption_key_for_the_api(self):
        installer = (ROOT / "scripts/real/instalar.sh").read_text(encoding="utf-8")
        example = (ROOT / "infrastructure/real/real.env.example").read_text(encoding="utf-8")
        self.assertIn("PMGM_SMTP_ENCRYPTION_KEY=$(openssl rand -base64 32)", installer)
        self.assertIn('[ "$MODE" = verify ] || { ensure_smtp_key; ensure_account_admin; }', installer)
        self.assertIn("PMGM_SMTP_ENCRYPTION_KEY=\n", example)

    def test_offsite_copy_only_uploads_encrypted_backups_and_verifies_size(self):
        backup = (ROOT / "scripts/real/respaldar.sh").read_text(encoding="utf-8")
        self.assertIn("--conectar-drive", backup)
        self.assertIn("IFS= read -r -s token", backup)
        self.assertIn("IFS= read -r -s client_secret", backup)
        self.assertIn("respaldo NO está cifrado", backup)
        self.assertIn("COPIA_EXTERNA_OK", backup)
        self.assertIn("la copia externa no coincide en tamaño", backup)
        self.assertNotIn("echo \"$token\"", backup)

    def test_failed_backup_alert_reuses_the_software_mail_and_system_accounts(self):
        backup = (ROOT / "scripts/real/respaldar.sh").read_text(encoding="utf-8")
        alert = (ROOT / "scripts/real/alertar.sh").read_text(encoding="utf-8")
        self.assertIn("OnFailure=centenario-real-alerta@%n.service", backup)
        self.assertIn("--probar-alerta", backup)
        self.assertNotIn("--configurar-alerta", backup)
        self.assertNotIn("alerta.conf", alert)
        self.assertIn("system.mail.smtp_secret.protected", alert)
        self.assertIn("PMGM-SMTP-GOOGLE-V1", alert)
        self.assertIn("platform_superadmin", alert)
        self.assertIn("pmgm_account_kind", alert)
        self.assertIn("-K \"$tmpd/curl.cfg\"", alert)
        self.assertNotIn("--user", alert)

    def test_installer_passes_the_installed_release_version_to_the_api(self):
        installer = (ROOT / "scripts/real/instalar.sh").read_text(encoding="utf-8")
        compose = (ROOT / "infrastructure/real/docker-compose.real.yml").read_text(encoding="utf-8")
        dockerfile = (ROOT / "backend/Dockerfile").read_text(encoding="utf-8")
        self.assertIn("describe --tags --exact-match --match 'v[0-9]*'", installer)
        self.assertIn('v="dev-${PMGM_REAL_SOURCE_SHA:0:8}"', installer)
        self.assertIn("export PMGM_RELEASE_VERSION", installer)
        self.assertIn("PMGM_RELEASE_VERSION: ${PMGM_RELEASE_VERSION:-}", compose)
        self.assertIn("ARG PMGM_RELEASE_VERSION=", dockerfile)
        self.assertIn("-p:InformationalVersion=$PMGM_RELEASE_VERSION", dockerfile)

    def test_installer_configures_the_keycloak_account_admin_client(self):
        installer = (ROOT / "scripts/real/instalar.sh").read_text(encoding="utf-8")
        self.assertIn("PMGM_ACCOUNT_CLIENT_SECRET=$(secret)", installer)
        self.assertIn("ensure_account_admin", installer)
        self.assertIn("serviceAccountsEnabled=true", installer)
        self.assertIn("--rolename view-users --rolename manage-users --rolename view-realm", installer)
        self.assertIn("directAccessGrantsEnabled=false", installer)
        self.assertIn("CUENTAS_OK", installer)
        # Keycloak 26.8.2+: la Admin REST API exige el alcance kc-admin-api en el cliente de cuentas.
        self.assertIn("default-client-scopes/$sid", installer)
        self.assertIn("kc-admin-api", installer)
        self.assertIn("KC_ADMIN_API_SCOPE_OK", installer)
        self.assertIn("/identity/admin/realms/pmgm/users?max=1", installer)
        self.assertIn("ADMIN_API_OK", installer)

    def test_silo_uses_the_glibc_patched_image_built_from_the_vendor_digest(self):
        compose = (ROOT / "infrastructure/real/docker-compose.real.yml").read_text(encoding="utf-8")
        dockerfile = (ROOT / "infrastructure/real/silo/Dockerfile").read_text(encoding="utf-8")
        installer = (ROOT / "scripts/real/instalar.sh").read_text(encoding="utf-8")
        self.assertNotIn("pgsty/silo", compose)
        self.assertEqual(compose.count("image: centenario-real-silo:glibc-corregido"), 2)
        self.assertEqual(compose.count("context: ./silo"), 1)
        self.assertRegex(dockerfile, r"(?m)^FROM docker\.io/pgsty/silo@sha256:[0-9a-f]{64} AS vendor$")
        self.assertIn("upgrade glibc glibc-common glibc-minimal-langpack", dockerfile)
        self.assertIn("RUN ulimit -n 1024 && dnf -y", dockerfile)
        self.assertIn('build keycloak migrator web minio', installer)
        self.assertNotIn("pull --quiet postgres minio", installer)


if __name__ == "__main__":
    unittest.main()
