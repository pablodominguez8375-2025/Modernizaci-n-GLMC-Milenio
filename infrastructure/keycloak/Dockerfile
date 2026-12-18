FROM maven:3.9-eclipse-temurin-21 AS provider-build
WORKDIR /provider
COPY keycloak-provider/pom.xml .
COPY keycloak-provider/src src
RUN mvn -q -DskipTests package

FROM quay.io/keycloak/keycloak:26.7.3
COPY --from=provider-build /provider/target/pmgm-keycloak-password-policy.jar /opt/keycloak/providers/
RUN /opt/keycloak/bin/kc.sh build
