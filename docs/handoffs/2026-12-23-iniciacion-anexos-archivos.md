# Iniciación: archivos de los anexos del Protocolo 2026 (23-dic-2026)

Petición del Sponsor: en la iniciación se deben poder subir los documentos que pide el PROTOCOLO 2026 (Formulario de Solicitud de Ceremonias, etc.).

- Tabla nueva `core.ceremony_annex_documents` (migración `20261223210000_AddCeremonyAnnexDocuments`, sin tocar datos). Un archivo vigente por solicitud y anexo.
- `POST/GET /api/gran-secretaria/ceremonias/{id}/anexos/{code}/archivo`: la Secretaría del Taller sube (PDF, Word, JPG o PNG ≤ 15 MB, antimalware, firma de contenido); descargan la Secretaría del Taller y Gran Secretaría, Régimen Interior, Tesorería, Hospitalaria y Gran Maestría. Reemplazar borra el archivo anterior.
- `CeremonyProtocolPolicy.AcceptsAnnexes` incluye la iniciación; `Applies` (que condiciona la emisión de la Plancha) NO cambia: la iniciación acepta los archivos pero la Plancha todavía no los exige. Decisión pendiente del Sponsor.
- Lista de anexos de iniciación: agrega «Formulario de Solicitud de Ceremonias 2026» (obligatorio) y «Incorporación al Fondo de Defunción (<70 años)» (condicional, no se exige porque el sistema no calcula la edad).
- `GET .../protocolo` ahora lo puede leer la Secretaría del Taller de la solicitud y devuelve `file` por anexo; un archivo subido cuenta como «presente» al verificar.
- Panel del insinuado (`CeremonyAnnexesSection`) tras el balotaje aprobado; demo con los mismos anexos; ficha `documentos-solicitud-iniciacion`.
- Pendiente: extender a afiliación e incorporación; exigir los anexos en la Plancha de iniciación; vista para los departamentos en la pantalla de Ceremonias.
