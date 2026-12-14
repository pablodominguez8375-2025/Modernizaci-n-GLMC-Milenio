# Handoff Claude — 2026-12-14 — Cargos de la Orden, paridad demo = sistema, menús por cargo

Agente: claude (chat «Desarrollo»). Base: dev `fa2ab969`. Sin tocar `glmdch`, Keycloak ni `main`.

## Qué quedó en dev
- #1184 protección de pantallas (ViewErrorBoundary + recarga única por `vite:preloadError`).
- #1185 capacidades de Taller = demo + **cargo vigente → rol** (`Modules/Authorization/OfficeRoleConferral.cs`, middleware tras `DynamicRoleConferralMiddleware`).
- #1186 27 cargos de la Orden en el catálogo (`BootstrapCodes.OrderOffices`, migración `20261214020000_SeedOrderOfficeDefinitions`), cargo de la Orden → rol con alcance Orden solo si la organización es `grand_lodge`, perfil Gran Orador (`grand_orator`), 10 desviaciones demo↔sistema cerradas en ambos sentidos, presupuesto de carga inicial 180_400 B.
- #1188 `safeDate`: una fecha vacía o con hora ya no rompe «Fichas de miembros» (Invalid time value).

## Reglas vigentes
- **Demo = sistema** (Sponsor 13-12 23:56): `DemoProfileParityTests` + `frontend/src/demoProfileCapabilities.json`; `KnownDeviations` vacío. Régimen Interior edita la ficha de cualquier Taller (decisión 14-12 07:38; sustituye #694/#714).
- Quién registra cargos de la Orden: Máster, Gran Secretaría y Régimen Interior (flujo aún NO construido; hoy «Asignar perfil»).
- Memoria Anual e Inventario del Taller (Maestro de Ceremonias): después de la salida; ver registro en el proyecto de Claude («requerimiento-memoria-anual…»).

## Coordinación con #1189 (códigos de cargo en español, ChatGPT)
Sponsor 14-12 09:47: ChatGPT trabaja en paralelo; si queda listo antes del 20-dic sale con el servidor real, si no justo después; es parte del paquete final. ChatGPT edita los archivos de códigos (incluidos `OfficeRoleConferral.cs`, `BootstrapCodes.cs`, `OfficeCatalogEndpoints.cs`, sus pruebas y `officeLabels`/`MemberDirectoryPage`/`initialLoadSpanish`); Claude solo revisa. No editar la migración `20261214020000`. Prueba obligatoria: código inglés y español dan el mismo rol y Organización.

### Códigos vigentes a traducir (44)
Taller (17): worshipful_master, immediate_past_master, first_warden, second_warden, orator, secretary, hospitalaria, treasurer, first_deacon, second_deacon, master_of_ceremonies, inner_guard, outer_guard, master_of_harmony, treasurer_deputy, secretary_deputy, hospitalaria_deputy. (Existe además `venerable_master` como sinónimo de `worshipful_master` en datos cargados.)

Orden (27): grand_master, immediate_past_grand_master, grand_first_warden, grand_second_warden, grand_orator, grand_secretary, grand_secretary_deputy, grand_treasurer, grand_treasurer_deputy, grand_hospitalaria, grand_hospitalaria_deputy, grand_archivist, grand_master_of_ceremonies, grand_master_of_ceremonies_deputy, grand_first_deacon, grand_second_deacon, grand_inner_guard, grand_outer_guard, grand_master_of_harmony, internal_affairs, instruction_department_head, action_department_head, publications_department_head, grand_chancellor, public_relations_department_head, legal_department_head, regional_delegate.

## Pendiente de instalación en QA (chat Actualizador)
`124f810b`/`a313ce47` instalado 14-12 ~09:10; #1188 (`fa2ab969`) en solicitud (#1190).
