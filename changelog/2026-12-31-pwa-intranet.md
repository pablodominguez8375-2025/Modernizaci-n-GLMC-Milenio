# Intranet instalable (PWA) · 31-12-2026
Corte v1.0.0 — #1155 / PR #1359.
- La intranet puede instalarse desde navegadores compatibles con el ícono institucional y ventana propia.
- Manifiesto, actualización automática del worker con aviso, página sin conexión sin datos de miembros y caché limitada a recursos estáticos del build.
- Centro de ayuda «Instalar la intranet en su celular» disponible para todos los perfiles, con instrucciones Android, iPhone/iPad y computador.
- Pages: manifiesto con alcance del repositorio, sin service worker. No cambia identidad, permisos, persistencia de datos ni tamaño presupuestado del bundle.
- Verificación de seguridad y PWA instalada en los gates CI; dispositivos reales requieren UAT.
