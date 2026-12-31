# Menú «Comunicaciones»: Revista Corporativa, Boletines y Novedades

Pedido del Sponsor (31-12-2026): separar de la Biblioteca Virtual lo que gestiona Comunicaciones. Novedades = noticias escritas en pantalla, copiando lo hecho para el Museo (editar, foto, vista previa).

## Qué cambia
- **Un solo menú «Comunicaciones»** (en «Biblioteca y documentos»), con categorías adentro como la Biblioteca: Novedades (primera y la que se abre), Revista Corporativa y Boletines. Encabezado editable (`comunicaciones` en `ModuleBannerKeys`; lo edita el perfil Comunicaciones). Regla del Sponsor (31-12-2026): la columna lateral ya está muy larga; una función con varias partes va como un solo menú con categorías, no como grupo de menús.
- La Biblioteca Virtual ya no muestra ni cuenta revistas y boletines. Parámetro `seccion` = `biblioteca` | `revista` | `boletin` en `/api/biblioteca/buscar` y `/facetas` (incluye subcategorías y alias históricos). Sin el parámetro responde como antes. Es orden de pantalla, no un permiso.
- Las herramientas de revista y boletín (subir, publicar, retirar, reemplazar, portadas, colaboradores) pasan a sus categorías.
- Novedades: mismo motor y editor del Museo. `PublicationArea` decide por la ruta registrada el tipo (`order_news`), el permiso (`CanManageCommunications`) y el prefijo de auditoría (`comunicaciones.novedades.*`). Rutas `/api/comunicaciones/novedades`. El Museo no ve ni toca novedades, ni al revés (404).
- Evento presencial opcional en una novedad: lugar y fecha (opcional). Con fecha, al publicar entra en la Agenda institucional (`CalendarSourceProjectionInterceptor` y reconciliación; origen `communications/order-news`) para el mismo grado; al corregirla se actualiza y al retirarla o quitar la fecha se cancela. Sin fecha: «Fecha por confirmar».
- El hermano recibe el aviso con fecha y lugar, abre la novedad desde el aviso (`/novedades/{id}`) y usa «Agregar a mi calendario» (Google, Outlook, .ics). Desde la Agenda puede volver a la novedad. El aviso se envía una sola vez por novedad.
- «Publicar ahora» en el mismo editor, con casilla para avisar.
- La tarjeta «Novedades» del Inicio (funciones nuevas de la plataforma) se llama ahora «Funciones nuevas».

## Permisos (Sponsor, 31-12-2026)
- Comunicaciones lo gestiona **solo** el perfil Comunicaciones: revista, boletín, novedades y encabezado, incluido lo que antes publicó el Bibliotecario. El Bibliotecario administra sus bibliotecas y aquí es lector; tampoco cambia las categorías Revista y Boletín ni sus portadas.
- Comunicaciones nombra a sus colaboradores en la categoría «Colaboradores» (solo ella la ve): Novedades (`order_news`), Revista o Boletines, con acciones y vigencia. El colaborador prepara borradores hasta su propio grado; no publica, no toca lo publicado ni da acceso a otros.
- La Biblioteca ya no puede delegar revista ni boletín; las delegaciones antiguas de ese tipo dejan de tener efecto.

## Fallas anteriores corregidas
1. **Colaboradores perdían sus menús**: nombrar colaborador inscribía a la persona en un perfil restrictivo y le cerraba ficha, Agenda y todo lo demás. Ahora la colaboración suma (`DynamicAccessCatalog.Collaborations`, separadas al evaluar); un perfil restrictivo de verdad sigue restringiendo.
2. **Un hermano sin cargo de la Orden no podía usar su permiso** de colaborador. Ahora basta su Taller vigente.
3. **Comunicaciones no podía subir revista ni boletín en el sistema real**: la pantalla pedía las colecciones de Gestión Documental (403). Ahora el servidor usa la colección de la Orden.
4. Aviso del Museo:
Publicar «con aviso» en el Museo devolvía 500 con PostgreSQL real: la consulta de destinatarios comparaba el grado (texto) con un número. Ahora se interpreta con `InstitutionalDegree`, la misma regla de la sesión, y usa el grado de la ficha si no hay evento. Afecta a la versión instalada en QA hasta que se actualice.

## Migraciones (aditivas)
`20261231130000_AddOrderNewsPublishedNotification` (NotificationDbContext): una plantilla de aviso. `20261231131000_AddOrderNewsMeeting` (PmgmDbContext): tres columnas nulas en `museum_entries`. API y WEB deben actualizarse juntas.

## Pruebas
De punta a punta con hermano colaborador en `OrderNewsHttpTests`; reglas en `LibraryMagazineMetadataAuthorizationTests`. `OrderNewsHttpTests` (permisos, separación de áreas, borradores, foto falsa, grado y destinatarios del aviso, también del Museo), `LibraryCatalogHttpTests` (secciones), `OrderNewsPage.test.tsx`, `LibraryEditorialProfiles.test.tsx`. Recorrido visual a 320, 390, 820 y 1440 px.
