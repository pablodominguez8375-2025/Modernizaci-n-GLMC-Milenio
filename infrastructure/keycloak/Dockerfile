FROM maven:3.9-eclipse-temurin-21 AS provider-build
WORKDIR /provider
COPY keycloak-provider/pom.xml .
COPY keycloak-provider/src src
RUN mvn -q -DskipTests package

# #1155 / CVE-2026-136270 (glibc, OUTPUT_CHARSET, HIGH): la imagen oficial de Keycloak (26.7.3 en su momento) trae el glibc de UBI 9
# anterior a RHSA-2026:110819 (corregido en 2.34-290.el9_9.2). Se actualizan SOLO los paquetes glibc* ya instalados,
# desde los repositorios UBI oficiales, sobre una copia del rootfs del proveedor (misma técnica que el Silo del
# servidor real). Después se copian a la imagen solo los archivos de esos paquetes y la base rpm, así la imagen
# conserva usuario, variables y entrypoint de Keycloak. La versión final queda en /etc/pmgm-keycloak-glibc.txt.
# Cuando Keycloak publique una imagen con glibc corregido (o se suba de versión), se puede borrar esta etapa.
FROM quay.io/keycloak/keycloak:26.8.4 AS keycloak-vendor
FROM registry.access.redhat.com/ubi9/ubi:latest@sha256:206b65b8ee0f04b992818c9a51b29081b14974630d4850bc358097d0c44ea156 AS glibc-patched
COPY --from=keycloak-vendor / /rootfs/
# Límite de descriptores bajo para que el scriptlet de glibc no tarde horas con Docker 29 (ver infrastructure/real/silo/Dockerfile).
RUN set -eu; ulimit -n 1024; \
    command -v tar >/dev/null || dnf -y install tar; \
    pkgs="$(rpm --root /rootfs -qa --qf '%{NAME}\n' 'glibc*' | sort -u | tr '\n' ' ')"; \
    [ -n "$pkgs" ] || { echo "KEYCLOAK_SIN_GLIBC_RPM"; exit 1; }; \
    dnf -y --installroot=/rootfs --releasever=9 --setopt=reposdir=/etc/yum.repos.d \
        --setopt=install_weak_deps=False upgrade $pkgs; \
    rpm --root /rootfs -q $pkgs | tee /rootfs/etc/pmgm-keycloak-glibc.txt; \
    { rpm --root /rootfs -ql $pkgs; echo /etc/pmgm-keycloak-glibc.txt; } | sed 's|^/||' | sort -u > /tmp/archivos; \
    mkdir -p /out; cd /rootfs; \
    while IFS= read -r p; do if [ -e "$p" ] || [ -L "$p" ]; then { [ -d "$p" ] && [ ! -L "$p" ]; } || echo "$p"; fi; done < /tmp/archivos > /tmp/copiar; \
    tar -cf - --no-recursion -T /tmp/copiar | tar -C /out -xf -; \
    for db in var/lib/rpm usr/lib/sysimage/rpm; do if [ -d "$db" ] && [ ! -L "$db" ]; then mkdir -p "/out/$(dirname "$db")"; cp -a "$db" "/out/$db"; fi; done; \
    echo "ARCHIVOS_GLIBC=$(wc -l < /tmp/copiar)"

FROM quay.io/keycloak/keycloak:26.8.4
COPY --from=glibc-patched /out/ /
COPY --from=provider-build /provider/target/pmgm-keycloak-password-policy.jar /opt/keycloak/providers/
# SCIM (26.8, «scim-api») no se usa: se deja fuera de la imagen además de venir apagado por realm.
RUN /opt/keycloak/bin/kc.sh build --features-disabled=scim-api
