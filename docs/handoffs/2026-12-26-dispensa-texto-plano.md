# Dispensa del Art. 3.4 en texto plano — 26-dic-2026 (en curso)

Decisión del Sponsor (26-12): la dispensa es un dato de texto en la solicitud de ceremonia, como en el Formulario oficial (Aumento de Salario letra d; Exaltación letra e): ¿se otorgó dispensa?, requisito dispensado y reducción autorizada, instancia (Cámara del Medio), acta y fecha. El Taller la declara y puede enviar la solicitud; Régimen Interior la revisa y la aprueba u observa.

## Backend (sin migración)
- `POST/DELETE /api/ceremonias/solicitudes/{id}/avance/dispensa/declaracion` (`AdvancementDispensationDeclaration.cs`): declara, corrige (o vuelve a declarar tras un rechazo) y retira mientras la solicitud está en borrador u observada. Se guarda en `AdvancementDispensationCase` sin Tenida/acta/nómina (`MeetingId`/`FullMinuteId` vacíos = dispensa en texto); el texto va en `Foundation` y la instancia/acta/fecha/tipos en `ReductionsJson`. Estado inicial `council_approved` (la confirmación del Venerable de la solicitud ya es obligatoria).
- El envío ya se habilita con un caso `council_approved`/`approved`. `ResolveAsync` (Régimen Interior) no recalcula evidencia en las dispensas en texto. `AdvancementAuthorizationProjection`: una dispensa en texto cuenta solo si Régimen Interior la aprobó; si incluye «Trabajos», también exime las dos clases de planchas.
- El trámite anterior (Tenida, acta, votación, ratificación) sigue existiendo para casos previos; queda por retirar.
