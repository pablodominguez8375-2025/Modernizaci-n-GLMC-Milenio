# Anexos obligatorios de afiliación e incorporación (24-dic-2026)

Decisión del Sponsor: los anexos del Protocolo 2026 son obligatorios también para afiliación e incorporación.

- `CeremonyProtocolPolicy.AcceptsAnnexes/RequiredAnnexes`: formulario para iniciación, afiliación e incorporación; Fondo de Defunción (opcional) en iniciación y afiliación; nuevo obligatorio `documentos_legalizados_obediencia` sólo en incorporación.
- `CeremonyInitiationAnnexes` → `CeremonyRequiredAnnexes`; requisito `anexos_iniciacion` → `anexos_solicitud` (Observado/corregible mientras falten). Se aplica en `/elegibilidad`, `/autorizar` y la bandeja.
- UI: `AdmissionsPage` muestra `CeremonyAnnexesSection` con la solicitud vinculada por la decisión `ceremony_request_created`; `App.tsx` pasa `candidateIntakeApi`. Demo con paridad (incorporación suma los documentos legalizados).
- Ficha `documentos-solicitud-afiliacion-incorporacion`. Sin migración.
- Pendiente: Carta de Retiro sigue como evidencia del expediente (no anexo); Fondo de Defunción sólo si menor de 70 (condición manual).
