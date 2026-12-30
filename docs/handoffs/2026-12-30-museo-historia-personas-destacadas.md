# Museo: Personas destacadas dentro de la Línea de tiempo e Historia del Museo (2026-12-30)

Pedido del Sponsor: los personajes históricos pasan al interior de la historia de la Logia, junto con la línea de tiempo; «personajes» se renombra «Personas destacadas»; se agrega «Historia del Museo».

## Qué cambia
- Pestañas del Museo: Novedades | Línea de tiempo | Historia del Museo | Galerías | Administrar.
- «Línea de tiempo» (nombre original) muestra los hitos y, a continuación, las «Personas destacadas».
- «Historia del Museo»: una sola página de texto con fotos. Nuevo tipo `museum_history`; solo puede existir una (índice único parcial `UX_museum_entries_history`, migración `20261230190000_AddMuseumHistoryUniqueIndex`; el servidor responde 400 si ya existe). La crea y edita Administración de Museo desde «Administrar».
- Los códigos de datos `person` y `milestone` no cambian; solo los textos.
- Demo: misma estructura, con una Historia del Museo de ejemplo y regla de página única.
- Ayuda: fichas `museo-leer` y `museo-administrar` actualizadas.

## Pruebas
tsc limpio, vitest 910 OK, pruebas de Museo del servidor 25 OK, revisión visual a 1280 y 360 px.

## Para el corte de QA
Incluye una migración nueva. Los avisos por grado usan «una persona destacada» y «la historia del Museo».
