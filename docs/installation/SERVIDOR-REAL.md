# Servidor real — instalación en Ubuntu limpio (#1155)

Perfil nuevo `infrastructure/real/` con su instalador `scripts/real/instalar.sh`. Deja funcionando en una máquina limpia lo mismo que corre en QA `glmdch` (`centenario-qa-lab2`). **No se usa en `glmdch`.**

## Qué instala

| Pieza | Cómo queda |
|---|---|
| PostgreSQL 17 | BD2: `pmgm_migrator` es dueño y migra; la API usa `pmgm_runtime`; `pmgm_keycloak` y `pmgm_reports` separados |
| Migraciones | Servicio `migrator` (`RunMigrationsAndExit`) + `db-grants`; la API arranca con `ApplyMigrationsOnStartup=false` |
| Datos | `DemoData=false`: solo Gran Logia y Taller 00 (migración `SeedSupportWorkshop00`) |
| Silo | Imagen RELEASE.2026-12-16 del proveedor por digest + capa que actualiza solo glibc (CVE-2026-146838), construida por el instalador desde `infrastructure/real/silo/Dockerfile` y escaneada con Trivy en cada e2e (falla si hay HIGH/CRITICAL con corrección disponible); `minio-init` crea el bucket privado y los usuarios documental y de respaldo (la API nunca usa la raíz). Licencia AGPL-3.0 aceptada por el Sponsor (11-12-2026) |
| ClamAV | Escaneo de archivos |
| Keycloak 26.8.4 | Bajo `/identity`, tema `glmch`, realm `pmgm`, consola de administración bloqueada desde afuera |
| Máster | Usuario `admin` con `platform_superadmin` y `pmgm_scope=order`; su `sub` es `InitialLoad__MasterSubject` |
| API | `Authentication__Authority` interna + `Authentication__Issuer` pública (#1135), banderas de Carga inicial y Talleres como en `glmdch` |
| Gateway | Caddy, única puerta publicada (80/443). TLS: `acme`, `internal` (CA local) o `archivo` |

## Uso

Requisitos: Ubuntu Server con `docker.io` y `docker-compose-v2`, al menos 6 GB de RAM, 15 GB libres y salida a internet (descarga imágenes y construye API y web).

```bash
sudo bash scripts/real/instalar.sh --generar-env https://HOST   # crea /etc/pmgm/real.env (root 0600) con secretos aleatorios
sudo bash scripts/real/instalar.sh --verificar                  # solo comprobaciones
sudo bash scripts/real/instalar.sh                              # instala o re-aplica
sudo bash scripts/real/probar-instalacion.sh                    # prueba funcional (solo con usuarios sintéticos)
```

- `/etc/pmgm/real.env`: **RESPALDAR en Bitwarden** apenas se crea. Nunca pegarlo en chat, GitHub ni Drive.
- En VM de ensayo: `PMGM_REAL_SYNTHETIC_USERS=true` agrega los usuarios `qa.*` (sin `platform_superadmin`). En el servidor real se deja en `false`.
- Con `PMGM_REAL_TLS=internal`, el certificado de la CA local queda en `/var/lib/centenario-real/ca-local.crt` para instalarlo en el navegador del PC de prueba.
- Reinstalar es seguro: no borra volúmenes. Keycloak no reimporta un realm que ya existe.

## Respaldo y restauración

```bash
sudo bash scripts/real/respaldar.sh                     # respaldo completo, sin detener servicios
sudo bash scripts/real/respaldar.sh --programar 03:30   # diario con systemd (hora de Santiago)
sudo bash scripts/real/restaurar.sh /var/backups/centenario-real/centenario-real-respaldo-<UTC>.tar.gz
```

- **Contenido:** `pmgm` y `pmgm_keycloak` (`pg_dump -Fc`), los documentos de Silo (copiados con el usuario de respaldo, nunca la raíz), `real.env` y un `MANIFEST.json` con sha256 por archivo, filas por base y cantidad de objetos.
- Queda en `/var/backups/centenario-real` como root 0600. Se conservan los últimos 7 (`PMGM_REAL_BACKUP_KEEP`).
- **Incluye `real.env`**, sin el cual no se restaura (Máster, recibos HMAC, claves de base de datos): **GUARDAR FUERA DEL SERVIDOR** en un destino seguro.
- Con `PMGM_REAL_BACKUP_PASSPHRASE` en `real.env`, el archivo sale cifrado (AES-256, PBKDF2 600.000) como `.tar.gz.enc`. Esa frase se guarda en Bitwarden, aparte del respaldo.
- **Copia externa a Google Drive (cifrada):** una sola vez, `sudo apt-get install -y rclone` y `sudo bash scripts/real/respaldar.sh --conectar-drive ID_DE_CARPETA`. Se usa un **cliente OAuth propio** creado en Google Cloud con la cuenta dueña de la carpeta (API de Google Drive habilitada, pantalla de consentimiento «Interna», cliente de tipo «App de escritorio»). El cliente compartido de rclone puede responder `403 rate_limit_exceeded`. El token sale de `rclone authorize "drive" "CLIENT_ID" "CLIENT_SECRET"`, que se corre en un PC con navegador. El script pide el Client ID, el Client secret y el token, y ni el secret ni el token se ven en pantalla. Queda en `/etc/pmgm/rclone.conf` (root 0600). Desde ahí, cada respaldo cifrado se sube a esa carpeta, se compara su tamaño (`COPIA_EXTERNA_OK`) y se conservan los últimos 30 (`PMGM_REAL_BACKUP_REMOTE_KEEP`). Si el respaldo no está cifrado, no se sube.
- **Administración de cuentas:** el instalador crea en el realm `pmgm` el cliente de servicio `pmgm-account-admin` (confidencial, solo service account, con `view-users`, `manage-users` y `view-realm`) y completa en `real.env` `PMGM_ACCOUNT_CLIENT_SECRET`, `PMGM_ACCOUNT_IDENTITY_URL` y `PMGM_ACCOUNT_ISSUER`. Es idempotente y funciona también con realms ya importados. Sin esto la API no puede crear cuentas ni cambiar correos («No se completó el alta o el envío»). Desde Keycloak 26.8.2 la Admin REST API exige el alcance integrado `kc-admin-api`: el instalador lo asigna como alcance por defecto del cliente (idempotente, imprime `KC_ADMIN_API_SCOPE_OK`) y comprueba que la Admin REST API acepte el token (`ADMIN_API_OK`). Imprime `CUENTAS_OK`.
- **Alerta por correo:** usa el **mismo correo del software**, el de Parámetros del sistema › Correo electrónico: servidor, cuenta remitente y la clave de aplicación guardada cifrada, que se descifra con `PMGM_SMTP_ENCRYPTION_KEY`. No tiene configuración propia. Los destinatarios no se cargan a mano: en cada alerta se leen de las cuentas del sistema, el Máster y los Superusuarios habilitados con correo real; si no hay ninguno, va a la cuenta remitente. `--programar HH:MM` agrega `OnFailure=` a la unidad de systemd, y `sudo bash scripts/real/respaldar.sh --probar-alerta` envía una prueba (instala `python3-cryptography` si falta). Si el respaldo o la copia a Drive fallan, llega un correo con las últimas líneas del registro, que no contienen claves.
- **Restauración:**
  - verifica huella y MANIFEST;
  - instala el `real.env` del respaldo (si ya existe uno distinto, se detiene);
  - instala el stack;
  - restaura cada base en una sola transacción y repone los documentos;
  - comprueba que no se perdió ninguna fila ni objeto, más `/health/ready` y el emisor OIDC.

  Sirve en una VM limpia (desastre) o en el mismo servidor (volver atrás).

## Modo producción

`--generar-env` deja `PMGM_REAL_SYNTHETIC_USERS=false` y la clave del Máster temporal. `sudo bash scripts/real/verificar-produccion.sh` comprueba, solo lectura, que:

- el único usuario del realm es el Máster;
- su clave es temporal, o ya fue cambiada;
- el cliente web no acepta clave directa;
- la consola de administración responde 404 desde afuera.

## Prueba automática

`.github/workflows/real-installer-e2e.yml` instala en un runner Ubuntu 24.04 limpio y verifica: `/health/ready`; issuer OIDC = `Authentication__Issuer`; login sintético; el `iss` del token es el emisor público; la Carga inicial da 403 a un no-Máster y no da 403 al Máster; Silo permite al usuario documental escribir, leer y borrar, pero no crear buckets. Después reinstala sobre lo ya instalado (idempotencia); respalda, simula un desastre (borra contenedores, volúmenes, estado y `real.env`), restaura desde el respaldo y repite las 7 pruebas más un documento testigo de Silo. Un segundo job instala en modo producción, corre `verificar-produccion.sh` y programa el respaldo diario. Finalmente empaqueta `Proyecto-Centenario-Servidor-Real-<sha>.tar.gz`, con `INSTALAR.sh` en la raíz.

## Puertas abiertas

- Silo: queda CVE-2026-39414 (s3select, sin corrección publicada; la aplicación no usa S3 Select). Falta SBOM/procedencia.
- Actualizador manual parametrizado para el proyecto `centenario-real`: siguiente PR.
- Paridad fina con `glmdch`: se ajusta con el inventario solo lectura pedido en #1155.
