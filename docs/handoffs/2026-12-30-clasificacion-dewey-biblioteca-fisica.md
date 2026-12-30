# Clasificación Dewey — etapa 1: Biblioteca física (2026-12-30)

Pedido del Sponsor: «Sistema Dewey de clasificación para biblioteca», en **ambas bibliotecas**; clase de las diez principales y número Dewey libre.

## Qué hace esta etapa (Biblioteca física)
- Campo opcional `DeweyNumber` por libro (migración `20261230210000_AddDeweyNumberToPhysicalBooks`, columna nula de 20 caracteres).
- `DeweyClassification` (servidor) y `api/dewey.ts` (frontend): diez clases 000 a 900, número de tres dígitos con decimales opcionales (297 o 297.4; la coma se acepta), clase deducida del primer dígito.
- Alta y edición de libro: campo «Número Dewey (opcional)» con la clase a la vista. Catálogo: filtro «Clase Dewey» (`?clase=200`) y el número se muestra junto al libro.
- Demo con la misma estructura y algunos libros de ejemplo clasificados. Ficha de ayuda `biblioteca-fisica-dewey`.

## Pendiente (etapa 2)
Biblioteca Virtual (contexto DocumentManagement, categorías propias): campo Dewey en las publicaciones, filtro por clase, demo y ayuda. Falta decidir si la planilla de carga de libros físicos lleva una columna Dewey.
