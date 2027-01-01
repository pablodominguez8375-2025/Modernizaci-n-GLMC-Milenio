FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/PMGM.Api/PMGM.Api.csproj src/PMGM.Api/
RUN dotnet restore src/PMGM.Api/PMGM.Api.csproj

COPY . .
WORKDIR /src/src/PMGM.Api
# Versión visible: la pasa el instalador del servidor real (vX.Y.Z o dev-<sha8>). Vacía = la del .csproj.
ARG PMGM_RELEASE_VERSION=
RUN set -eu; extra=""; \
    if [ -n "$PMGM_RELEASE_VERSION" ]; then \
      case "$PMGM_RELEASE_VERSION" in *[!A-Za-z0-9.+-]*) echo "PMGM_RELEASE_VERSION inválida"; exit 1;; esac; \
      extra="-p:InformationalVersion=$PMGM_RELEASE_VERSION"; \
    fi; \
    dotnet publish PMGM.Api.csproj -c Release -o /app/publish /p:UseAppHost=false $extra

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "PMGM.Api.dll"]
