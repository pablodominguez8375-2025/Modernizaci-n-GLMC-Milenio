# Servidor real — instalación en Ubuntu limpio (#1155)

Perfil nuevo `infrastructure/real/` con su instalador `scripts/real/instalar.sh`. Deja funcionando en una máquina limpia lo mismo que corre en QA `glmdch` (`centenario-qa-lab2`). **No se usa en `glmdch`.**

## Qué instala

| Pieza | Cómo queda |
|---|---|
| PostgreSQL 17 | BD2: `pmgm_migrator` es dueño y migra; la API usa `pmgm_runtime`; `pmgm_keycloak` y `pmgm_reports` separados |
| Migraciones | Servicio `migrator` (`RunMigrationsAndExit`) + `db-grants`; la API arranca con `ApplyMigrationsOnStartup=false` |
| Datos | `DemoData=false`: solo Gran Logia y Taller 00 (migración `SeedSupportWorkshop00`) |
| Silo | Imagen RELEASE.2026-12-16 por digest, escaneada con Trivy en cada e2e (falla si hay HIGH/CRITICAL con corrección disponible); `minio-init` crea el bucket privado y los usuarios documental y de respaldo (la API nunca usa la raíz). Licencia AGPL-3.0 aceptada por el Sponsor (11-12-2026) |
| ClamAV | Escaneo de archivos |
| Keycloak 26.7.3 | Bajo `/identity`, tema `glmch`, realm `pmgm`, consola de administración bloqueada desde afuera |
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

## Prueba automática

`.github/workflows/real-installer-e2e.yml` instala en un runner Ubuntu 24.04 limpio y verifica: `/health/ready`; issuer OIDC = `Authentication__Issuer`; login sintético; el `iss` del token es el emisor público; la Carga inicial da 403 a un no-Máster y no da 403 al Máster; Silo permite al usuario documental escribir, leer y borrar, pero no crear buckets. Después reinstala sobre lo ya instalado (idempotencia) y empaqueta `Proyecto-Centenario-Servidor-Real-<sha>.tar.gz`, con `INSTALAR.sh` en la raíz.

## Puertas abiertas

- Silo: 11 HIGH de Trivy de la imagen del proveedor (ver `docs/security/PMGM-SEC-470-*`), además de SBOM y procedencia.
- Respaldo y restauración en una VM fresca: siguiente PR.
- Actualizador manual parametrizado para el proyecto `centenario-real`: siguiente PR.
- Paridad fina con `glmdch`: se ajusta con el inventario solo lectura pedido en #1155.
