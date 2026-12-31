# Menú «Comunicaciones»: Revista Corporativa, Boletines y Novedades

Pedido del Sponsor (31-12-2026): separar de la Biblioteca Virtual lo que gestiona Comunicaciones. Novedades = noticias escritas en pantalla, copiando lo hecho para el Museo (editar, foto, vista previa).

## Qué cambia
- Grupo nuevo «Comunicaciones» en el menú, para todo quien entra a la Biblioteca: «Revista Corporativa», «Boletines» y «Novedades».
- La Biblioteca Virtual ya no muestra ni cuenta revistas y boletines. Parámetro `seccion` = `biblioteca` | `revista` | `boletin` en `/api/biblioteca/buscar` y `/facetas` (incluye subcategorías y alias históricos). Sin el parámetro responde como antes. Es orden de pantalla, no un permiso.
- Las herramientas de revista y boletín (subir, publicar, retirar, reemplazar, portadas, colaboradores) pasan a sus pantallas. Los permisos no cambian: el Bibliotecario conserva los suyos.
- Novedades: mismo motor y editor del Museo. `PublicationArea` decide por la ruta registrada el tipo (`order_news`), el permiso (`CanManageCommunications`) y el prefijo de auditoría (`comunicaciones.novedades.*`). Rutas `/api/comunicaciones/novedades`. El Museo no ve ni toca novedades, ni al revés (404).
- La tarjeta «Novedades» del Inicio (funciones nuevas de la plataforma) se llama ahora «Funciones nuevas».

## Falla anterior corregida
Publicar «con aviso» en el Museo devolvía 500 con PostgreSQL real: la consulta de destinatarios comparaba el grado (texto) con un número. Ahora se interpreta con `InstitutionalDegree`, la misma regla de la sesión, y usa el grado de la ficha si no hay evento. Afecta a la versión instalada en QA hasta que se actualice.

## Migración
`20261231130000_AddOrderNewsPublishedNotification` (NotificationDbContext): agrega una plantilla de aviso. Sin tablas ni columnas nuevas. API y WEB deben actualizarse juntas.

## Pruebas
`OrderNewsHttpTests` (permisos, separación de áreas, borradores, foto falsa, grado y destinatarios del aviso, también del Museo), `LibraryCatalogHttpTests` (secciones), `OrderNewsPage.test.tsx`, `LibraryEditorialProfiles.test.tsx`. Recorrido visual a 320, 390, 820 y 1440 px.
