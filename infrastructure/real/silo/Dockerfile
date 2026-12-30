# Silo del servidor real = imagen del proveedor (por digest) + glibc corregido.
# #1155 / CVE-2026-146838 (glibc < 2.34-290.el9_9.3, HIGH): el proveedor aún no publica una imagen con la
# corrección, así que se actualizan SOLO glibc, glibc-common y glibc-minimal-langpack desde los repositorios UBI
# oficiales sobre el rootfs del proveedor (misma técnica que infrastructure/silo/Dockerfile.qa-rebuild, que ya
# se valida en CI). El binario silo y mcli del proveedor no se tocan.
# Los repositorios cambian con el tiempo: la versión final de glibc queda registrada en /licenses/real-runtime-glibc.txt
# y el e2e escanea esta imagen con Trivy (falla si queda algún HIGH/CRITICAL con corrección).
# Cuando el proveedor publique una imagen con glibc corregido, se puede volver a usar directamente (cambiar el digest
# en docker-compose.real.yml y borrar este Dockerfile).
FROM docker.io/pgsty/silo@sha256:e4c99e238f95c277084ff4ea3d1767cda5cd53739d1405d86f5bb6cfa5022d8f AS vendor
FROM registry.access.redhat.com/ubi9/ubi:latest@sha256:206b65b8ee0f04b992818c9a51b29081b14974630d4850bc358097d0c44ea156 AS patched
COPY --from=vendor / /rootfs/
# rpm cierra uno por uno todos los descriptores posibles antes de cada scriptlet. Con el límite casi infinito que
# Docker 29 en Ubuntu 26.04 da a los contenedores (2147483584), el scriptlet de glibc tarda horas (visto en
# glmdch-intranet el 27-12-2026). Se baja el límite solo para este RUN.
RUN ulimit -n 1024 && dnf -y --installroot=/rootfs --releasever=9 \
      --setopt=reposdir=/etc/yum.repos.d --setopt=install_weak_deps=False \
      upgrade glibc glibc-common glibc-minimal-langpack && \
    rpm --root /rootfs -q glibc glibc-common glibc-minimal-langpack > /rootfs/licenses/real-runtime-glibc.txt && \
    cat /rootfs/licenses/real-runtime-glibc.txt && \
    rm -rf /rootfs/var/cache/dnf /rootfs/var/log/dnf* /rootfs/var/log/hawkey*

# Un único copiado final del rootfs; la configuración es la de la imagen del proveedor RELEASE.2026-12-16.
FROM scratch
COPY --from=patched /rootfs/ /
LABEL org.opencontainers.image.title="Silo del servidor real con glibc corregido" \
      org.opencontainers.image.licenses="AGPL-3.0-or-later" \
      org.opencontainers.image.source="https://github.com/pablodominguez8375-2025/Modernizacion-GLMC-Centenario" \
      org.pmgm.real.vendor-image="sha256:e4c99e238f95c277084ff4ea3d1767cda5cd53739d1405d86f5bb6cfa5022d8f"
ENV PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin \
    MINIO_ACCESS_KEY_FILE=access_key MINIO_SECRET_KEY_FILE=secret_key \
    MINIO_ROOT_USER_FILE=access_key MINIO_ROOT_PASSWORD_FILE=secret_key \
    MINIO_KMS_SECRET_KEY_FILE=kms_master_key MINIO_CONFIG_ENV_FILE=config.env \
    HOME=/tmp MC_CONFIG_DIR=/tmp/.mc
EXPOSE 9000
VOLUME ["/data"]
ENTRYPOINT ["/usr/bin/docker-entrypoint.sh"]
CMD ["silo"]
