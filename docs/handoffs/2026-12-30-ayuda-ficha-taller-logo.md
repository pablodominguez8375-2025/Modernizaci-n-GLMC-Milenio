# Ayuda: editar la ficha del Taller y elegir/subir el logo (30-12-2026)

Pedido del Sponsor: «Los venerables pueden editar la ficha de taller, cómo elegir el logo y subirlo».
La función ya existía (`LodgeProfilePage`, `PUT/DELETE /api/institutional/organizations/{id}/profile/logo`, PNG/JPEG hasta 2 MiB, análisis antimalware, auditoría) pero no tenía ficha de ayuda. Se agrega `ficha-taller-editar-logo` (Centro de ayuda, `needs: lodgeSecretariat`, destino Gestión Logial). Sin cambios de código funcional.
