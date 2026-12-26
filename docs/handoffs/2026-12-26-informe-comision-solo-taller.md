# Informe de la comisión de tres Maestros: solo favorable o no (26-dic-2026)

Reglamento Art. 2.5. Decisión del Sponsor (26-dic), igual que en la iniciación: el informe de la comisión queda **solo en el Taller**; al registro de la Orden solo llega si fue **favorable o no**. Un informe **desfavorable es solo informativo**: no bloquea la solicitud y la Cámara de Tercer Grado igual decide por 2/3.

## Cambios
- `POST /api/admisiones/expedientes/{id}/comision-informacion/conclusion`: cuerpo `{ favorable, asOfDate, sourceReference? }` (antes `completed`, `sourceReference` obligatoria y `notes`). Ya no se guarda texto del informe (`Notes` siempre nulo) y la referencia es opcional (por defecto «Informe en poder del Taller»). Status: `approved` = favorable, `rejected` = desfavorable. Auditoría: `favorable`.
- `AdmissionCaseEligibilityProjector`: el requisito `information_commission` exige nombramiento + conclusión registrada en orden cronológico y antes de la decisión de 3.er grado, **sin** exigir que sea favorable.
- Panel de admisión: en «Registrar conclusión de comisión» el resultado es «Informe favorable / desfavorable», el acta es opcional y no hay observaciones. Mock de la demo igual. Ficha `comision-informe-admision`.
- Sin migración. Los registros antiguos con `Notes` no se borran ni se muestran en la nueva pantalla.
- Prueba: escenario `unfavorable_commission` en `AdmissionResidualEligibilityTests`.

## Pendiente conocido
- Art. 2.2 (reintegro tras Retiro Forzoso): el sistema solo reintegra desde retiro voluntario y no guarda la causa del retiro forzoso.
