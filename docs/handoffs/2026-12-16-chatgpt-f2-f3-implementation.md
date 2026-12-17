# Handoff — Fases 2 y 3 de autorización ceremonial

Fecha: 2026-12-16
Agente: ChatGPT/Codex
Issue: #1224
PR borrador: #1226
PR fase 1 de Claude: #1225
Rama: chatgpt/f2-f3-ceremony-authorization-tenidas
Base observada: dev@24b00fc63cb83d8634308fd3d7e5361b79b6fa0b
HEAD del PR: b5b053df82a5470fdfa80b725b5bfaa444c9312f

## Implementado

### Fase 2

- Nuevo módulo de decisiones de Gran Secretaría para Aumento de Salario y Exaltación.
- Acciones backend: observe, request_antecedents y reject.
- Validación exclusiva de los dos tipos de ceremonia; no altera Iniciación, Afiliación ni Incorporación.
- Estados resultantes: observed o rejected.
- Historial consultable por expediente mediante audit events, incluyendo observación, solicitud de antecedentes, rechazo y reenvío.
- Se exige motivo de hasta 2.000 caracteres.
- Se conserva la emisión existente de Plancha de Autorización de Ceremonia como PlanchaKind.CeremonyAuthorization, separada de Decreto.
- Se agregaron métodos de cliente para que la bandeja de Gran Secretaría consuma las decisiones y el historial.

### Fase 3

- La lista de Plancha de Autorización del Taller ahora incluye el hermano asociado al expediente.
- El selector de Secretaría del Taller muestra código, hermano, tipo y fecha.
- El backend mantiene la comprobación de autorización emitida, Taller, tipo y fecha compatible.
- Se conserva la exigencia de Extracto PDF y Plancha para cerrar Tenidas ceremoniales.
- Se mantiene privada la plancha de trabajo y el acta completa; el envío a Gran Secretaría conserva solo datos básicos y Extracto PDF.
- Demo mock ampliada con un caso de Aumento de Salario y su Plancha compatible.

## Restricciones respetadas

- No se modificaron CeremonyEndpoints.cs ni CeremoniesPage.tsx.
- No se agregaron migraciones.
- No se creó un flujo paralelo de autorización.
- No se fusionó el PR.

## Verificación

- Frontend: 2 archivos de prueba, 19 tests SUCCESS.
- Frontend build: SUCCESS.
- Backend tests: no ejecutables en este entorno porque el SDK .NET no está instalado (dotnet: command not found); CI debe verificar el commit exacto.
- Demo: cambios mock y Centro de ayuda incluidos en el mismo PR.
- QA/srv01: pendiente; no se desplegó.