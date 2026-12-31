# PWA Intranet · corte v1.0.0 — PR #1359

Issue #1155 · Sponsor, 31-12-2026. Rama `feature/pwa-intranet-v100-20261231-chatgpt`. Base inicial `de595404b49c5d66299741208332f281159ad990`, integrada `dev@0dabf5f6851e70741792a4359a9a8c6e56ae6f73` sin revertir Museo/Biblioteca física. No fusionar sin literal del Sponsor. No tocar main ni desplegar.

## Alcance
- Manifiesto GLMCH raíz HTTPS, modo standalone, íconos de 192/512 y maskable 512. Se usa el símbolo del favicon vectorial institucional aprobado (PMGM-UI-001, 03-10-2026), sin deformación. Zona segura maskable comprobada dentro del radio 40%.
- Manifiesto Pages utiliza base del proyecto; sin service worker ni registro en Pages. No cambia paridad de permisos ni contratos (matriz intacta); ayuda general compartida.
- Worker generado después de Vite, identificador SHA-256 del build, lista cerrada de JS/CSS/fuentes con fingerprint e íconos públicos fijos. Descargas, documentos/Silo, navegación, API, identidad y callbacks no entran a CacheStorage. HTML de entrada nunca se almacena; offline genérico solo para entrada sin parámetros. Peticiones estáticas sin credenciales, sin redirects y con MIME/Cache-Control/Vary validados. Solo se purga el prefijo propio. No cambia almacenamiento OIDC. Se avisa al activar nueva versión, sin forzar recarga ni perder trabajo.
- Nginx manifiesto MIME explícito y worker no-cache; Caddy QA/real/piloto ya autoriza worker-src 'self' y default-src 'self'; no se relaja CSP.
- Guía universal Android/Chrome, iOS/Safari y PC/Chrome/Edge, lenguaje institucional. No se agregan dependencias ni se sube el presupuesto gzip.
- No migraciones, datos reales, secretos ni cambios sobre Carga inicial / ascensos.

## Evidencia y gate
- Local: Node 24, `node --test pwa/check-pwa.mjs` (3/3 PASS), sintaxis JS/bash y dimensiones/margen de íconos verificados. El checkout/navegador/Docker funcionales no están disponibles en este entorno; no se presenta como build ni instalación verificada.
- CI existente completo; workflow real se activa para PWA. Smoke de cabeceras HTTPS QA/piloto y servidor real (incl. modo producción); validación base de Pages. En real sintético, Chrome GUI sobre Xvfb + CDP comprueba instalabilidad, instala/lanza el PWA, exige display-mode standalone, realiza ingreso y cierre de sesión OIDC sin guardar datos, y verifica offline. Certificado CA local aislado, usuario de prueba; nunca registrar claves/tokens.
- `DemoProfileParityTests` y presupuesto del bundle permanecen activos sin modificar sus límites.
- Pendientes: CI exact-head verde, revisión Claude «Montaje real», validación presencial Android/iPhone/PC (especialmente Safari iOS), autorización literal de fusión. Tras merge: verificación Pages + downloads/qa-current.json del nuevo SHA y empaquetado QA; no desplegar físicamente sin orden.

### Corrección de prueba E2E (31-12)
Corrida 233: instalación limpia alcanzó PWA_HTTPS_OK y PWA_INSTALABLE_OK, pero DevTools remoto falló al ejecutar el comando privilegiado PWA.install/lanzamiento (no se certificó login). Modo producción y Trivy SUCCESS. Corregida la conexión CDP a pipe local privado (Chromium documenta su necesidad para comandos privilegiados), selección explícita de preferencia de ventana standalone después de instalar, y diagnóstico seguro por etapa/código CDP. Gate de instalación real permanece obligatorio; revalidar CI del nuevo head.

Corrida 234: Chrome 158 confirmó PWA_INSTALABLE_OK; PWA.install y preferencia standalone completados, pero PWA.launch devolvió un destino cuyo CDP no expone Page.enable (-32601). Se corrige el adjunto al destino page de la aplicación instalada (enumeración de Target.getTargets, sin utilizar tab/worker), y como alternativa documentada se abre la página en la PWA ya instalada con PWA.openCurrentPageInApp. Se exige matchMedia(display-mode: standalone) real y SW controlador antes del login; no se sustituye por simulación ni se retira el gate. Modo producción y Trivy SUCCESS.
