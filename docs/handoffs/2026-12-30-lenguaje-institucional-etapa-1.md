# Lenguaje institucional en menús y vistas — etapa 1 (30-12-2026)

Instrucción del Sponsor (30-12-2026 10:00 y 10:36): textos de menús, vistas y explicaciones con el lenguaje de las PPT y manuales de la Orden: sin tuteo; «querido hermano» / Q:.H:. (QQ:.HH:., hermanas Q:.Ha:.); «para nuestra Orden», «para nuestro Taller». Regla registrada en `docs/ui/PMGM-UI-001-identidad-visual-responsive.md` (#1327).

## Qué cambia (solo textos, sin lógica)
Paso de «tú» a trato respetuoso («su», «puede», «pulse», «abra», «elija»…) en: Centro de ayuda (`help/helpGuides.ts`, todas las fichas), Mi ficha (`MemberPortalPage`, `MemberOwnHistory`, `MemberWorkPapersPanel`), Inicio (`DashboardPage`, `NewFeaturesCard`), Privacidad (`PrivacyPage`; encabezado «Q:.H:., sus datos son suyos») y pantalla de ingreso (`auth/AccessScreen`). Pruebas con textos exactos actualizadas (`PrivacyPage.test.tsx`, `privacidad.test.ts`, `inicio-admin-sin-pendientes.test.ts`).

## Pendiente (etapas siguientes)
Revisar el resto de pantallas y mensajes del frontend y del backend (errores, correos, avisos) con la misma regla; usar Q:.H: solo en párrafos y explicaciones, no en botones ni columnas. Toda función nueva debe nacer con este lenguaje.

## Verificación
tsc limpio, vitest 881/881, lint sin errores. Sin migraciones ni cambios de permisos; demo = sistema (mismos textos). No requiere corte a QA por sí solo (se incluirá en el próximo).
