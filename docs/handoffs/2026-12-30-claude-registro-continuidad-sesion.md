# Registro de continuidad de la sesión de desarrollo (Claude) — 29/30-12-2026

Documento para que **cualquier IA o desarrollador continúe el Proyecto Centenario sin perder contexto**. No reemplaza `AGENTS.md`, `START-HERE.md` ni los `PMGM-GOV-*`: los resume y los apunta. Ante duda manda siempre el HEAD vivo de `dev`.

## 1. Estado al cierre (verificado)
- Repo: `pablodominguez8375-2025/Modernizacion-GLMC-Centenario`. Rama de trabajo `dev` = `58bd85d6` (58bd85d654a73828a5080d11fcb2bf25667248af). `main` estable en `6dfb9546`; **no se promueve**. PR #1 `dev→main` es DRAFT «NO PROMOVER».
- QA glmdch actualizado a `dev@58bd85d6` el 30-12-2026 09:48 CLT: PASS (Issue #1010, comentario 8221393837). QA = c18d7eba (PR de solicitud #1325), api 625f59ed, web 485b6ba8, respaldo previo 566ccef8. Migraciones 9/9. Reglas de ascenso activas: 5. Keycloak no reiniciado. Web, api y OIDC en 200.
- Demo GitHub Pages: https://pablodominguez8375-2025.github.io/Modernizacion-GLMC-Centenario/ . Se verifica con `downloads/qa-current.json` (`shortSha`); redepliega ~15–25 min tras cada push a dev.
- El próximo corte a QA parte de `dev@58bd85d6`.
- Otros PR DRAFT abiertos son de otros agentes (#1092, #1091, #1090, #1080, #1066, #1052, #1041, #1031, #805, #804, #479): no tocarlos ni fusionarlos.

## 2. Qué se hizo en este período (todo fusionado con «fusiona #N» literal del Sponsor)
| PR | Merge | Resumen |
|---|---|---|
| #1318 | 4233953f | RUT «Ver completo» (Gran Secretaría, Gran Maestría, Régimen Interior, Gran Tesorería, Gran Hospitalaria; en el Taller: Tesorería, Secretaría, Venerable y Hospitalaria, solo su Taller). Motivo obligatorio + auditoría. Mi ficha: «¿Quién ha visto mi RUT?» (`GET /api/member-self/rut/accesos`). Ficha de ayuda `quien-vio-mi-rut`. |
| #1319 | 7e8a5db7 | «Cargos de la Orden» solo lectura para esos mismos roles (`CanReadOrderOffices`). Edita Régimen Interior, Gran Secretaría, Gran Maestría y Máster. Ficha `cargos-de-la-orden-consulta`. |
| #1320 | 14047b64 | Presupuesto del bundle inicial 188_400 → 189_000 (`initial-load-budget.test.ts`). |
| #1322 | bf4946d5 | Biblioteca Virtual 1/2: subcategorías de un nivel (`LibraryCategory.ParentCode`, migración `AddLibrarySubcategories`). Ficha `biblioteca-subcategorias`. |
| #1324 | 58bd85d6 | Biblioteca Virtual 2/2: audiencia por cargo (`AudienceRoles`, migración `AddLibraryCategoryAudience`), «Quién la ve». Ficha `biblioteca-audiencia-cargo`. Presupuesto 189_500. |

Detalle técnico de la Biblioteca: `2026-12-30-biblioteca-subcategorias.md` y `2026-12-30-biblioteca-audiencia-cargo.md`.

## 3. Decisiones vinculantes del Sponsor (Pablo)
- La demo (Pages) **es el sistema real** en funciones, menús, vistas y permisos (`DemoProfileParityTests` + `demoProfileCapabilities.json`).
- Cargos de la Orden los asigna Máster / Régimen Interior / Gran Secretaría / Gran Maestría. Cargos del Taller duran 2 años. Museo sin videos ni comentarios.
- Informes: formato corporativo en pantalla; lo impreso sale igual.
- RUT: roles que ven completo según §2, con motivo obligatorio y auditoría; el hermano puede ver quién vio su RUT.
- Biblioteca: subcategorías reales de **un solo nivel**; los manuales los sube el Bibliotecario (**sin precarga**); se ven **por cargo** (el Venerable lee los de los cargos del Taller; el Bibliotecario ve todo; el manual «Hermano» lo ven todos; el grado mínimo de cada publicación se sigue aplicando). Estructura prevista: «Manuales de la plataforma» → una subcategoría por cargo.
- Toda función nueva trae su ficha del Centro de ayuda (`novelty` solo para funciones nuevas).
- Fuente oficial sobre la Orden: carpeta Drive «Documentos Oficiales de la Orden» (id `1WrOOKz_dRPkG3AHAnca3qV0nJssyu-O6`); la normativa vigente prevalece sobre cualquier conversación.

## 4. Reglas de desarrollo que NO se pueden saltar
1. Leer `AGENTS.md`, `START-HERE.md`, `docs/PMGM-GOV-003-coordinacion-multi-ia.md` y el HEAD vivo de `dev` antes de tocar nada. No reconstruir desde resúmenes de chat.
2. Rama nueva desde `origin/dev`; PR hacia `dev` con etiqueta `agente:claude` (u otra del agente); handoff en `docs/handoffs/AAAA-MM-DD-<tema>.md`. Un handoff ajeno no se edita.
3. **Merge solo tras el «fusiona #N» literal del Sponsor**, verificando justo antes: head exacto, `mergeable_state` clean y todos los checks en success/skipped. Una respuesta a una pregunta, un «sigue» o una notificación **nunca** es aprobación. Squash con `sha=<head>`.
4. Triple salida por incremento: código real + demo Pages funcional (datos sintéticos) + instalable QA del mismo SHA. No declarar «operacional» algo que solo está en dev o en Pages.
5. No regresión: leer la implementación y pruebas existentes antes de cambiar; nunca reemplazar código real por mocks.
6. Este chat/desarrollo **no toca el servidor glmdch ni Keycloak**: el corte a QA lo hace el chat «Actualizador automático» con un texto de corte preparado por desarrollo (SHA, migraciones, qué no incluye). Cargas de datos («Aplicar/Cerrar la carga») y borrados de QA solo con autorización explícita del Sponsor.
7. Promover a `main`/`v1.0.0` solo con autorización explícita.
8. Datos: nunca RUT, correos, nombres ni IDs reales en chats, GitHub, Pages, Drive compartido o docs (usar sintéticos, p. ej. `@example.invalid`). Nunca pedir ni guardar claves, llaves privadas ni tokens.
9. Migraciones: escritas a mano (`[DbContext(typeof(PmgmDbContext))] [Migration("<id>_<Nombre>")]`), aditivas, con argumentos nombrados en FK (la puerta de migraciones lo exige).
10. Comentarios en PR solo si el Sponsor lo pide. No empujar a ramas ajenas.

## 5. Imagen institucional (obligatoria; fuente `docs/ui/PMGM-UI-001-identidad-visual-responsive.md`)
- Paleta de la *Guía de uso del logotipo de la GLMCh* (18-09-2026): azul oficial `#06148E` (navegación, títulos), azul complementario `#004AD4` (acciones primarias y enlaces), azul claro `#B4D0F4` (fondos/bordes secundarios), dorados `#F3C609` / `#FBAE17` (acentos, selección, acceso activo del menú). Sobre fondos azul sólido los íconos son dorados; sobre fondos dorados, texto e íconos azul oscuro. Verde/rojo solo para estados semánticos.
- Logotipo: usar el archivo oficial **sin modificar** (no recomponer, recolorear ni deformar; respetar proporción y área de protección). Cabecera: versión reducida V2 azul sobre placa blanca.
- Tipografía: Cambria con alternativas serif; alineación izquierda, sin justificar; sin fuentes remotas ni decorativas. Tamaños en `rem` (nada de `px` en font-size) y nunca por debajo de 12 px (lo exige `accessibility.test.ts`).
- Iconografía: SVG lineales consistentes (`InstitutionalIcon`); sin emojis como íconos de producto.
- Navegación: lateral azul oscuro en escritorio; barra inferior y hoja de menú en ≤ 980 px; ningún módulo inaccesible por arrastre horizontal; controles táctiles ≥ ~44 px.
- Validar al menos en 360×800, 390×844 y 768×1024 (auditoría móvil local de la demo, 27 perfiles / 843 estados, 0 errores de consola).
- Lenguaje de menús y vistas (Sponsor, 30-12-2026): sin tuteo; «querido hermano» / Q:.H:. (plural QQ:.HH:., hermanas Q:.Ha:.); «para nuestra Orden», «para nuestro Taller», en párrafos y explicaciones. Detalle en PMGM-UI-001.
- Terminología: «Cuadro del Taller», «Cuadro General de la Orden», «Padrón de la Gran Asamblea» (solo para electores de la Gran Asamblea; no usar «padrón» como sinónimo de miembros o asistencia).

## 6. Recetas operativas (aprendidas)
- GitHub desde Claude Code: GraphQL bloqueado → `gh api` (REST). Crear PR: `gh api -X POST repos/$R/pulls --input pr.json`. Etiqueta: `gh api -X POST repos/$R/issues/N/labels -f 'labels[]=agente:claude'`. Merge: `gh api -X PUT repos/$R/pulls/N/merge -f merge_method=squash -f sha=<head>`. Checks: `gh api repos/$R/commits/<sha>/check-runs`.
- Tras cada push el CI reinicia; una alerta roja de un head antiguo no es real (comparar con el head actual del PR). `mergeable_state` puede salir `unknown` justo tras mover dev: reconsultar. Los comentarios del bot Graphify («review cap») son solo avisos de facturación.
- Presupuesto del bundle inicial (`frontend/src/initial-load-budget.test.ts`, hoy 189_500; el CI mide ~70+ bytes más que local): código nuevo en módulos lazy o con `import()` dinámico (el mock de audiencia de la Biblioteca se carga así).
- Auditoría local de la demo antes de agregar menús/vistas: build con `VITE_USE_MOCKS=true VITE_BASE_PATH=/Modernizacion-GLMC-Centenario/ ...`, servidor estático y `.github/scripts/capture-showcase-views.mjs` (~12 min). No añadir vistas nuevas a `viewCodes` de `App.tsx`.
- Pruebas backend de integración no corren sin `PMGM_TEST_POSTGRES` (corren en CI). .NET en `/var/tmp/dotnet`.
- Cada vez que se publique una versión funcional nueva en Pages: **dar el link al Sponsor** cuando `qa-current.json` muestre el SHA fusionado.

## 7. Pendientes
- Pruebas del Sponsor en QA real: RUT «Ver completo» y «¿Quién ha visto mi RUT?», «Cargos de la Orden» solo lectura y Biblioteca (crear «Manuales de la plataforma» con una subcategoría por cargo, marcar «Quién la ve», subir un manual de prueba). Los manuales reales los sube el Bibliotecario.
- Actualizar el Estado Maestro de Drive (V4 es anterior a #1320–#1324; solo se pudo editar su descripción) → ver «Estado Maestro Operativo V5».
- Frente nuevo en cola: Biblioteca física (préstamo de libros, Issue #1323), con su propio registro.
- Opcionales no pedidos: ordenar fotos del Museo; acceso del Tesorero al reporte de Reposiciones; miniaturas WebP.

## 8. Dónde está el registro (para retomar)
- GitHub: este archivo, `docs/PROJECT-CONTINUITY-MASTER.md`, `docs/PMGM-BASE-001-estado-maestro.md`, `docs/handoffs/`.
- Drive (carpeta Proyecto Centenario): «Estado Maestro Operativo V5 — 2026-12-30».
- Project docs de Claude: `claude/registro-continuidad-20261230.md` y `claude/estado-demo-instalable-20261229-noche.md`.
