# Handoff · Reintegro tras Carta de Retiro Forzoso, Art. 2.2 (26-12-2026)

Agente: claude. Diseño aceptado por el Sponsor («Acepto tu propuesta»). Texto base: Reglamento oficial (Drive «Documentos Oficiales de la Orden»), Art. 2.2.

## Regla
No se tramita en Logia el reintegro de un masón con Carta de Retiro Forzoso mientras no se cumpla, según la causa:
- a) Inasistencia injustificada: un año desde la carta.
- b) Falta de pago: cuotas adeudadas canceladas (Art. 4.4).
- c) Falta de espíritu masónico: resolución favorable de la Cámara del Medio que emitió la carta.
Pasados dos años desde la carta, si el Taller que la emitió no está en actividad, basta la autorización del Gran Maestro.

## Implementación (sin migración)
- Backend: `ForcedWithdrawalReinstatementPolicy` (puro, con pruebas), `POST /api/admisiones/expedientes/{id}/revision-articulo-2-2` (Régimen Interior; con `grandMasterAuthorization` exige permiso de Gran Maestría), decisión `article_2_2_review` en el libro de decisiones (causa y condiciones en `Notes`), y requisito `article_2_2_review` en la proyección de elegibilidad cuando existe esa revisión (la última manda; una rechazada bloquea hasta registrar otra que cumpla).
- Frontend: acción «Reintegro tras Retiro Forzoso (art. 2.2)» en «Tramitación y decisiones», con vista previa del resultado; evaluador espejo `forcedWithdrawalReinstatement.ts`; la demo guarda el mismo resultado; ficha `reintegro-retiro-forzoso`; presupuesto de carga inicial +300 bytes.

## Pendiente / límites
- El requisito solo se exige si Régimen Interior registra la revisión; el sistema aún no sabe por sí solo que la persona tiene una carta forzosa.
- La causa y fecha viven en la decisión; no hay campo en la ficha del hermano.
