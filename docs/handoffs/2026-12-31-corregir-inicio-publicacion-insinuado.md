# Corregir el inicio de la publicación del insinuado (31-dic-2026)
Pedido del Sponsor: «Cambiar la fecha de inicio de expediente para que se cumplan los plazos de publicación». Respuestas: se cambia el **inicio de la publicación** (desde ahí se cuentan los días mínimos), pueden hacerlo **el Máster y la Gran Secretaría**, con **motivo obligatorio** y auditoría con fecha anterior y nueva.
## Hecho (servidor)
`PUT /api/insinuados/solicitudes/{requestId}/publicacion/inicio` con `{ newStartDate, reason }` (`CandidatePublicationStartCorrectionEndpoints.cs`).
- Solo Máster o Gran Secretaría. Motivo 10–500 caracteres. Fecha no futura ni anterior a 365 días; anterior al término de la publicación. Expediente cerrado → 409.
- Corrige la publicación vigente (publicada/completada) más reciente; evento de auditoría `candidate.publication.start_corrected` con fechas anterior y nueva y motivo.
- Prueba de integración `CandidatePublicationStartCorrectionHttpTests` (shard b).
## Pendiente (pantalla)
Falta el botón/diálogo «Corregir inicio de la publicación» en la revisión del insinuado (Gran Secretaría y Máster). Va junto al camino en pantalla del Máster (PR #1353).
