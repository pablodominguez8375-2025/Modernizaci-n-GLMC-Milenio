# El Venerable Maestro edita la ficha del Taller y su logo (30-12-2026)

Pedido del Sponsor: «Los venerables pueden editar la ficha de taller, cómo elegir el logo y subirlo» y, al probar: «No me abre editar ficha del taller».

- Antes solo editaban la ficha/logo la Secretaría del Taller y Gran Secretaría/Régimen Interior (prueba `WorkshopProfileMetadata_IsEditableOnlyByTwoSecretariats…`). Ahora también el **Venerable Maestro de su propio Taller** (`CanManageWorkshopProfile` y `CanEditAnyWorkshopProfile` aceptan `TallerVenerable` con su claim de Taller). No cambia nada para otros cargos (Tesorería, Orador, etc.).
- Aplica a `PUT /api/institutional/organizations/{id}/profile` (datos), `…/profile/logo` (subir/quitar), la vista «Ficha del Taller» en Gestión Logial y la capacidad de sesión `canManageAnyWorkshopProfile`.
- Demo = sistema: perfil Venerable con `canManageAnyWorkshopProfile` (`demoProfiles.ts` y `demoProfileCapabilities.json`).
- Ayuda: ficha `ficha-taller-editar-logo` (clave nueva `workshopProfile`); reemplaza la propuesta del PR #1348.
- Pruebas: reglas de acceso (Venerable propio sí / otro Taller no), ficha visible solo con la clave, paridad demo.
