# Handoff 2026-12-11 — Claude — Carga inicial real: Oriente = ciudad (#1154) y reglas de cierre

## Estado verificable
- `dev` incluye `401217c9` (#1154). Antes: #1144 (revisión parcial 1–2 CSV), #1148 (límite 60 Hermanos por carga), #1150 (motivo técnico en errores de aplicar), #1152 (la instantánea de Talleres ignora `qa_seed` y Taller 00 - Soporte). `main` sin cambios.
- Instalable QA y demo Pages de `401217c9`: instalable en verde; despliegue de Pages en verificación al escribir esto (revisar `qa-current.json` antes de dar el enlace).

## Decisiones del Sponsor
- Cada Taller tiene País (Chile o Perú). El Oriente es la ciudad: Santiago = `santiago`; otra ciudad de Chile = `other_chile` (otro Oriente, con su cuota); Perú = `peru` (cuota por país, ciudad libre).
- `orienteCode` del Talleres.csv es opcional: vacío se calcula con `WorkshopOriente.FromLocation(city,country)`; si se escribe debe ser válido y coincidir (`ORIENTE_NOT_RECOGNIZED`, `ORIENTE_CITY_MISMATCH`); no derivable → `ORIENTE_REQUIRED_FOR_APPLY`. Se corrigió el ejemplo «SCL» de la plantilla.
- Una carga = un Taller (hasta 60 Hermanos); carga por etapas y multi-Taller en pausa.
- Limpieza QA: dejar solo «Gran Logia Mixta» y «Taller 00 - Soporte»; solo en QA, no en la demo Pages. Pendiente su decisión A/B/C (`claude/qa525-limpieza-datos-demo-qa-20261210.md` en el Proyecto Claude).
- Regla general (11-12 00:37 y 00:39): todo cambio cierra con registro de continuidad, instalable y demo en Pages con enlace verificado; vale para cualquier IA.

## Pendiente para el siguiente agente
1. Chat del actualizador: instalar `401217c9`+ en glmdch; ajustar el smoke de `docs/qa/QA525-SYNTHETIC-E2E.md` a `MEMBER_BATCH_LIMIT_60`/61 filas. Claude no toca glmdch desde este chat.
2. «Taller Demostrativo Nº 1» (sin Oriente) bloquea «Aplicar la carga» hasta asignarle Oriente o limpiar datos demo.
3. El Sponsor prueba solo «Revisar archivos»; no aplicar sin su autorización. No copiar RUT/correos reales a docs, GitHub ni Pages.
4. #1143 y el seguimiento front de #1139 son de ChatGPT; no empujar a sus ramas.
5. Cada función nueva lleva su ficha del Centro de ayuda en el mismo PR.
