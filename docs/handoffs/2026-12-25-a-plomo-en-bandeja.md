# «A plomo» del graduante en la bandeja de revisión (25-dic-2026)

Cierra el límite anotado en `2026-12-25-graduante-a-plomo.md`: la bandeja de revisión de Gran Secretaría (`CeremonyReviewQueueEndpoints`) ahora calcula `graduate_treasury_standing` para Aumento de Salario y Exaltación con el mismo `GraduateDuesStandingReader` que `/elegibilidad`, `/autorizar` y la matriz de Gran Maestría. La fila de la bandeja ya no difiere de lo que ocurre al autorizar.

- `CeremonyQueueRow` incorpora `MemberId` (graduante).
- Una lectura por solicitud de Aumento/Exaltación de la página (máx. 500 filas, como la lógica de derechos de ceremonia).
- Sin migración, sin cambios de formato de API (solo aparece un requisito más en `eligibility.requirements`). La demo ya lo mostraba.
