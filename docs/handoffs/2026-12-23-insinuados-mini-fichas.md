# Insinuados: mini fichas (23-dic-2026)

Petición del Sponsor: la vista de insinuados en publicación se muestra como mini fichas, sin información confidencial ni descarga; solo nombre completo, comuna de residencia, logia y procedencia de la postulación (más foto y fecha de publicación).

- `GET /api/candidate-publications/active`: `CandidatePublicationPublicDto` suma `Commune` (campo `City` del expediente de insinuación) y `OriginKind` (`CeremonyRequest.CandidateOriginKind`). Sin RUT, fecha de nacimiento, teléfono, correo ni dirección; la prueba de proyección fija el conjunto exacto de campos.
- Pantalla «Insinuados en período de publicación»: `CandidateCard` pasa a ficha con foto, nombre, comuna, logia, procedencia (Web, Referido, Redes sociales, Otro), fecha de publicación y avance del plazo. No hay botón de descarga. El buscador incluye la comuna.
- El campo «Ciudad» del formulario de insinuación se rotula «Comuna de residencia» (formulario, ficha y hoja de impresión); el dato guardado es el mismo.
- Demo con los mismos campos. Sin migración.
- La ficha muestra los días de publicación (transcurridos de los requeridos) y desaparece del portal cuando la solicitud de iniciación queda autorizada, realizada o rechazada (`/api/candidate-publications/active` y `/api/ceremonias/portal-insinuados`).
