# Auto-web producer recipe (#1010). Build stage = frontend/Dockerfile verbatim (drift test:
# tests/test_qa525_autoweb_dockerfile.py). The final stage adds ONE content layer (nginx.conf + dist) and the
# chmod layer, so every layer below them is the pinned nginx base: base_diff_ids_sha256 is reproducible.
FROM node:24-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY . .
ARG VITE_API_BASE_URL=
ARG VITE_USE_MOCKS=false
ARG VITE_OIDC_AUTHORITY=
ARG VITE_OIDC_CLIENT_ID=
ARG VITE_OIDC_SCOPE="openid profile"
ARG VITE_OIDC_ALLOW_HTTP_LOCAL=false
ARG VITE_OIDC_ALLOW_HTTP_QA=false
ENV VITE_OIDC_AUTHORITY=${VITE_OIDC_AUTHORITY}
ENV VITE_OIDC_CLIENT_ID=${VITE_OIDC_CLIENT_ID}
ENV VITE_OIDC_SCOPE=${VITE_OIDC_SCOPE}
ENV VITE_OIDC_ALLOW_HTTP_LOCAL=${VITE_OIDC_ALLOW_HTTP_LOCAL}
ENV VITE_OIDC_ALLOW_HTTP_QA=${VITE_OIDC_ALLOW_HTTP_QA}
ENV VITE_API_BASE_URL=${VITE_API_BASE_URL}
ENV VITE_USE_MOCKS=${VITE_USE_MOCKS}
RUN npm run build
RUN mkdir -p /out/etc/nginx/conf.d /out/usr/share/nginx/html && cp nginx.conf /out/etc/nginx/conf.d/default.conf && cp -a dist/. /out/usr/share/nginx/html/

FROM nginx:stable-alpine AS final
COPY --from=build /out/ /
# Permisos legibles para el worker de nginx (QA 19-10-2026: /brand/* quedó 0600 y devolvía 403, #553).
RUN find /usr/share/nginx/html -type d -exec chmod 755 {} + && find /usr/share/nginx/html -type f -exec chmod 644 {} +

EXPOSE 80
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD wget -qO- http://127.0.0.1/health/web >/dev/null || exit 1
