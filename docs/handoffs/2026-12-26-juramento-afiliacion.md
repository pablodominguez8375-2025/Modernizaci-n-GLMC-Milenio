# Juramento de afiliación (afiliación e incorporación) — 26-dic-2026

Requisito: PMGM-REQ-001.42. Fuente: documento «Juramento de afiliación 2026» entregado por el Sponsor.

## Qué hace
- `GET /api/admisiones/expedientes/{caseId}/juramento` devuelve un PDF carta de una página (`AdmissionAffiliationOathPdf`, sin dependencias) con Oriente, nombre del Hermano, Taller y número ya completos; fecha y firma quedan en blanco para el acto. No se guarda: se genera al pedirlo y queda en auditoría (`admission.affiliation_oath.generated`).
- Solo para expedientes `affiliation`/`incorporation` en estado `eligible` o `resolved` (aprobado). Lo descarga quien puede leer el Taller o los revisores de ceremonias.
- Cierre (decisión del Sponsor): la Secretaría del Taller lo completa, el Hermano firma en Tenida y se sube al expediente como `signed_affiliation_oath` (visible para el Taller propio y los revisores). **Es requisito para materializar** (`AdmissionMaterialization` → 409 si falta). En pantalla, al subirlo se exige la fecha de la Tenida y se llama a `/materializar` con esa fecha; si el cierre falla (p. ej. Tenida sin cerrar), el juramento queda cargado y se reintenta con «Materializar pertenencia».
- Frontend: botón «Descargar juramento de afiliación» en el expediente (`AdmissionsPage.tsx`), opción nueva en «Adjuntar evidencia», demo con PDF demostrativo. Ficha `juramento-afiliacion`.
- Sin migración.

## Pendiente / decisiones
- Pruebas de integración no corridas localmente (CI): `AdmissionMaterializationHttpTests` ahora siembra el juramento firmado.
- Juramentos de oficiales/vigilantes (REQ-001.43) no se incluyen.
