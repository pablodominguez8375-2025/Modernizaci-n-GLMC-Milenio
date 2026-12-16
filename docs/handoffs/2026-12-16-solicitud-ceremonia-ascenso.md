# Handoff — Solicitud de autorización de Aumento de Salario y Exaltación (Secretaría del Taller)

Fecha: 2026-12-16 · Agente: Claude · Base: `dev@24b00fc6` · Rama: `claude/solicitud-ceremonia-ascenso`

## Origen
Solicitud del Sponsor (16-dic-2026 14:33 CLT), redactada con ChatGPT: la Secretaría del Taller debe poder pedir autorización de ceremonias de Aumento de Salario y Exaltación, conectada al flujo institucional existente (sin crear un flujo paralelo ni tocar Iniciación, Afiliación o Incorporación).

## Lo que ya existe (verificado en dev)
- Backend: `POST /api/institutional/ceremonias/solicitudes` acepta `wage_increase` y `exaltation` (Secretaría/Admin del Taller, hermano con pertenencia vigente) y deja el expediente en `under_review`. No hay estado borrador/envío, confirmación del Venerable, referencia de acta ni validaciones previas.
- Revisión: `CeremoniesPage` ya maneja constancias de ascenso, elegibilidad en vivo, derecho ceremonial y «Autorizar ceremonia».
- UI de creación: solo existe «Solicitar ceremonia» en el trámite de admisión (iniciación). Para ascensos no hay botón.

## Fases
1. **F1** — Botón «Solicitar autorización de ceremonia» (Secretaría del Taller → Ceremonias), formulario con ficha única del hermano, borrador/envío, validaciones previas, confirmación del Venerable, llegada a la bandeja de Gran Secretaría, auditoría, ficha de ayuda, demo = real.
2. **F2** — Acciones de Gran Secretaría (observar, rechazar, solicitar antecedentes, autorizar) y Plancha de Autorización de Ceremonia, reutilizando lo existente.
3. **F3** — Integración con Tenidas: exigir Plancha vigente y Extracto PDF para cerrar una Tenida de aumento/exaltación (mayor riesgo de regresión; se propone después de UAT salvo decisión del Sponsor).

## Estado
Reclamado. Sin código todavía en este commit.

## Estado F1 (16-dic-2026, tarde) — Claude
- Backend: `POST /api/ceremonias/solicitudes` con `draft=true` + `lodgeAgreementReference`; `…/confirmacion-venerable`; `…/enviar`; `GET /api/ceremonias/talleres/{org}/solicitudes-ascenso` (Secretaría y Venerable). Los borradores no aparecen en la bandeja de Gran Secretaría hasta el envío.
- Capacidad nueva `canConfirmCeremonyAgreement` (Venerable) en `SessionEndpoints.cs`, `demoProfiles.ts` y `demoProfileCapabilities.json` (paridad demo/real).
- Frontend: `AdvancementRequestPanel.tsx` (Secretaría en «Ceremonias»; Venerable en «Gestión Logial»), cliente en `pmgmApi.ts`, demo en `api/advancementRequestDemo.ts` (carga bajo demanda), ficha de ayuda `solicitar-ceremonia-ascenso` (novelty 2026-12-16), presupuesto inicial +0,3 KB.
- Pendiente para ChatGPT (F2/F3): acciones de Gran Secretaría (observar/rechazar/pedir antecedentes), reenvío de observadas con historial, emisión de Plancha de Autorización, selección de la Plancha al registrar la Tenida. Ganchos: estado `draft`, validación `lodge_agreement`.
- Nota: el envío exige Venerable confirmado + requisito `AdvancementEligibility` (asistencia, instrucciones, planchas). Gran Tesorería/Hospitalaria/derecho ceremonial quedan como validaciones institucionales posteriores al envío.

## Protocolo 2026 y formulario (confirmado por el Sponsor, 16-dic) — alcance F1 ajustado y F2
Fuentes (Drive «Proyecto Centenario»): «Formulario de Solicitud de ceremonias 2026» y «Protocolo de trámites ante la Gran Secretaría»; matriz de perfiles (PV-041/044/048/052/061/062).
- F1 (hecho): fecha de aprobación en Cámara del Medio + acta; dispensa art. 3.4 (requisito y reducción; validación `lodge_dispensation` pendiente de resolución, permite enviar aunque falten asistencias); confirmación/firma del Venerable; envío por la Secretaría.
- F2 (ChatGPT): copia/visto bueno obligatorio de Régimen Interior, Gran Tesorería (requisito financiero), Gran Hospitalidad; resolver `lodge_dispensation` (aprobar/observar con reducción ≤ 50 %); anexos del protocolo (Cuadro del Taller, cuota mensual, derecho de la ceremonia con nombre del beneficiario, Fondo de Defunción [Chile], cuota de Hospitalidad [Santiago], certificado de antecedentes y cédula) con lista de faltantes; Gran Secretaría consolida y emite la Plancha solo con visto bueno final de la Gran Maestría.
- F3: la Tenida de aumento/exaltación exige Plancha vigente + Extracto PDF (ya cubierto por `LodgeMeetingClosurePolicy`).
