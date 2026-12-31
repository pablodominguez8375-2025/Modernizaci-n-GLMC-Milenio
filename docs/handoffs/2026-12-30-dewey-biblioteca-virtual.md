# Dewey en la Biblioteca Virtual (30-12-2026)

Pedido del Sponsor: «Sistema Dewey de clasificación para biblioteca» — ambas bibliotecas; clase de las diez principales + número Dewey libre.

## Qué hace
- Solo **libros** de la Biblioteca Virtual llevan `DeweyNumber` (opcional, varchar(20), `core.institutional_documents`).
- Alta de publicación gestionada y edición de metadatos aceptan el número; se valida con `DeweyClassification` (misma regla de la Biblioteca física). Otros tipos lo ignoran (null).
- Catálogo: filtro `?clase=000..900` (prefijo del primer dígito) y `DeweyNumber` en el DTO.
- Pantallas: campo «Número Dewey (opcional)» en alta y metadatos; filtro «Clase Dewey» y «Clasificación Dewey» en la ficha del libro. Demo equivalente (filtro y datos).
- Ficha de ayuda `biblioteca-virtual-dewey`.
- Migración `20261230220000_AddDeweyNumberToLibraryDocuments` (pendiente de aplicar en QA, junto con 190000, 200000 y 210000).
- Presupuesto de carga inicial subido a 190_000.

## Pendiente
- Columna Dewey en la planilla de importación de la Biblioteca física (sin decidir).
