# Handoff · Declarar la Carta de Retiro Forzoso en el expediente (26-12-2026)

Agente: claude. Pedido del Sponsor («Si ambas»): que el Art. 2.2 se exija solo.

## Cambio (sin migración)
- La Secretaría del Taller declara en el expediente si la persona tiene Carta de Retiro Forzoso: `POST /api/admisiones/expedientes/{id}/declaracion-retiro-forzoso` (decisión `forced_withdrawal_declared`; causa y fecha en `Notes`; la última declaración manda y se puede desmarcar).
- Si la última declaración indica carta, la elegibilidad exige `article_2_2_review`: Régimen Interior debe haber aprobado la revisión DESPUÉS de la declaración. Sin revisión queda «pendiente» y el expediente no avanza a la solicitud de ceremonia.
- Sin declaración, la revisión del art. 2.2 sigue valiendo si Régimen Interior la registra por su cuenta (#1292).
- Frontend: acción «Declarar Carta de Retiro Forzoso (art. 2.2)» y precarga de causa y fecha en la revisión de Régimen Interior; la demo se comporta igual; ficha `declarar-retiro-forzoso`.

## Pruebas
5 casos nuevos en `AdmissionResidualEligibilityTests` (sin revisar, revisada, rechazada, revisión anterior a la declaración, declaración retirada) y prueba de la demo.
