# Handoff inicial — Acceso con claves simples

Fecha: 2026-12-16  
Agente: ChatGPT/Codex  
Issue: #1215  
PR draft: se abrirá sobre `feature/acceso-claves-simples-20261216-gpt`  
Base: `dev@620c001336fc8dc89448c6f98dbe2ac8d3d52236`

## Alcance aprobado

Facilitar el acceso de los hermanos, especialmente adultos mayores, con claves de mínimo 8 caracteres y sin composición artificial obligatoria, conservando controles de seguridad, recuperación y paridad entre sistema real y demo.

## Estado inicial

- No se ha modificado código de autenticación.
- No se han modificado `main`, QA físico ni el PR #1210.
- La rama se creó directamente desde el HEAD indicado de `dev`.
- El siguiente paso será inspeccionar el flujo vigente de alta, cambio, ingreso y recuperación antes de decidir archivos y pruebas.

## Criterios preliminares

- Mínimo 8 caracteres.
- Permitir frases fáciles de recordar.
- Mostrar/ocultar clave en formularios aplicables.
- Mantener límites de intentos y bloqueo progresivo.
- Revisar recuperación segura.
- Protección reforzada para Máster y perfiles sensibles.
- Demo y sistema real con comportamiento equivalente.
- Sin claves ni datos personales reales en GitHub, demo, Drive o documentación.
