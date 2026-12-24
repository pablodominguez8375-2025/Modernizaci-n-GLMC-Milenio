# CI: el puerto 443 del runner lo ocupa un proxy propio (23-dic-2026)

- Causa real del fallo «Instalar y probar en Ubuntu 24.04 limpio» (bind 0.0.0.0:443 address already in use): el runner trae un `outbound-proxy` escuchando en 127.0.0.2:443. No es nginx ni apache; no se puede detener.
- #1262 intentó liberar el puerto deteniendo servicios web y ahora fallaba por el propio proxy: se retira.
- Solución: en el workflow, `PMGM_REAL_BIND_ADDRESS=127.0.0.1` en `/etc/pmgm/real.env` (la variable ya existía en el compose). La prueba usa https://127.0.0.1, así que el gateway publicado solo en loopback no choca con el proxy. El servidor real no cambia (0.0.0.0).
