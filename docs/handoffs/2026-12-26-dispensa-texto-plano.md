# Dispensa del Art. 3.4 en texto plano — 26-dic-2026

Decisión del Sponsor (26-12): la dispensa es un dato de texto en la solicitud de ceremonia, como en el Formulario oficial (Aumento de Salario letra d; Exaltación letra e): ¿se otorgó dispensa?, requisito dispensado y reducción autorizada, instancia (Cámara del Medio), acta y fecha. El Taller la declara y puede enviar la solicitud; Régimen Interior la revisa y la aprueba u observa.

## Backend (sin migración)
- `POST/DELETE /api/ceremonias/solicitudes/{id}/avance/dispensa/declaracion` (`AdvancementDispensationDeclaration.cs`): declara, corrige (o vuelve a declarar tras un rechazo) y retira mientras la solicitud está en borrador u observada. Se guarda en `AdvancementDispensationCase` sin Tenida/acta/nómina (`MeetingId`/`FullMinuteId` vacíos = dispensa en texto); el texto va en `Foundation` y la instancia/acta/fecha/tipos en `ReductionsJson`. Estado inicial `council_approved` (la confirmación del Venerable de la solicitud ya es obligatoria).
- El envío ya se habilita con un caso `council_approved`/`approved`. `ResolveAsync` (Régimen Interior) no recalcula evidencia en las dispensas en texto. `AdvancementAuthorizationProjection`: una dispensa en texto cuenta solo si Régimen Interior la aprobó; si incluye «Trabajos», también exime las dos clases de planchas.
- El trámite anterior (Tenida, acta, votación, ratificación) sigue existiendo para casos previos; queda por retirar.

## Frontend y demo
- Taller (`AdvancementRequestPanel`, recuadro «Dispensa (art. 3.4 del Reglamento)» en solicitudes en borrador u observadas): declarar, corregir, retirar. Campos: instancia (por defecto Cámara del Medio), acta, fecha, tipo (asistencia a tenidas, instrucciones, planchas, permanencia) y texto «requisito dispensado y reducción».
- Régimen Interior (`CeremoniesPage`, `AdvancementDispensationReview`): ve el texto y aprueba o rechaza con referencia formal.
- API: `getAdvancementDispensation`, `declareAdvancementDispensation`, `withdrawAdvancementDispensation`, `resolveAdvancementDispensation` (demo en `advancementRequestDemo.ts`, misma regla de estados).
- Ficha `declarar-dispensa-ascenso`. Pruebas: `AdvancementDispensationDeclarationTests` (unitarias), caso nuevo en `AdvancementDispensationHttpTests` (integración, CI) y prueba de la demo.

## Pendiente
- Retirar el trámite anterior (Tenida, acta, votación, ratificación del Venerable) cuando el Sponsor lo confirme.
- Una dispensa aprobada por Régimen Interior pone la elegibilidad en modo dispensa (igual que el trámite anterior) sin recalcular los mínimos; Régimen Interior es quien comprueba que el texto corresponde al acta.
