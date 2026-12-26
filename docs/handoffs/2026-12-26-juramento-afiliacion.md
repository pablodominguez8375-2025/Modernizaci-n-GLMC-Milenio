# Juramento de afiliación (afiliación e incorporación) — 26-dic-2026

Requisito: PMGM-REQ-001.42. Decisión del Sponsor: **el sistema no genera el formato**; se usa tal cual el documento oficial «JURAMENTO-DE-AFILIACIÓN-2026.docx» (Drive «Documentos Oficiales de la Orden», con formato y logos oficiales). El sistema no descarga ni genera formularios.

## Qué hace
- La Secretaría del Taller completa el documento oficial, el Hermano firma en Tenida y se sube al expediente como evidencia `signed_affiliation_oath` («Juramento de afiliación firmado»), visible para el Taller propio y los revisores.
- **Cierre:** es requisito para materializar (`AdmissionMaterialization` → 409 si falta). En pantalla, al subirlo se exige la fecha de la Tenida y se llama a `/materializar` con esa fecha: se crea la pertenencia activa y el Hermano queda activo. Si el cierre falla (p. ej. Tenida sin cerrar), el juramento queda cargado y se reintenta con «Materializar pertenencia».
- Ficha `juramento-afiliacion`. Sin migración. `AdmissionMaterializationHttpTests` siembra el juramento firmado.

## Fuera de alcance
- Generación de PDF (descartada por el Sponsor). Juramentos de oficiales/vigilantes (REQ-001.43).
