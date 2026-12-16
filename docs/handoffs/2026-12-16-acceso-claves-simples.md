# Handoff inicial — Acceso con claves simples

Fecha: 2026-12-16  
Agente: ChatGPT/Codex  
Issue: #1215  
PR draft: pendiente de apertura  
Rama: `feature/acceso-claves-simples-20261216-gpt-v2`  
Base viva de `dev`: `e8d01c9c0702bcbf4108fdbef0c757a3baaa9142`

## Alcance aprobado

Facilitar el acceso de los hermanos, especialmente adultos mayores, con claves de mínimo 8 caracteres y sin composición artificial obligatoria, conservando controles de seguridad, recuperación y paridad entre sistema real y demo.

## Estado inicial

- No se ha modificado código de autenticación.
- No se han modificado `main`, QA físico ni el PR #1210.
- La rama fue creada directamente desde el HEAD vivo de `dev` antes de programar.
- El siguiente paso será inspeccionar el flujo vigente de alta, cambio, ingreso y recuperación.

## Criterios preliminares

- Mínimo 8 caracteres.
- Permitir frases fáciles de recordar.
- Mostrar/ocultar clave en formularios aplicables.
- Mantener límites de intentos y bloqueo progresivo.
- Revisar recuperación segura.
- Protección reforzada para Máster y perfiles sensibles.
- Demo y sistema real con comportamiento equivalente.
- Sin claves ni datos personales reales en GitHub, demo, Drive o documentación.
