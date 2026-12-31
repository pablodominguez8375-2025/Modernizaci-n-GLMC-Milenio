# Recarga inesperada y Delegado Regional recién registrado (30-12-2026)

Hallado al revisar, para el Sponsor, cómo asignar el Delegado de Perú. Corrección autorizada a las 23:14 CLT.

- **Recarga:** `staleBundleReload.ts` recargaba la página ante cualquier `vite:preloadError`. Vite emite ese evento también cuando falla lo que sigue a la carga del archivo, así que el primer dato rechazado de la sesión recargaba la página en vez de mostrar el motivo. Ahora recarga solo si falta un archivo de la versión anterior.
- **Delegado Regional:** el panel de Delegaciones relee los Delegados al registrar, editar o cerrar un cargo. Antes había que salir y volver a entrar.
- Sin cambios de servidor ni migraciones.
