# Handoff inicial — Acceso con claves simples

Fecha: 2026-12-16  
Agente: ChatGPT/Codex  
Issue: #1215  
PR draft: #1217
Rama: `feature/acceso-claves-simples-20261216-gpt-v2`  
Base viva de `dev`: `e8d01c9c0702bcbf4108fdbef0c757a3baaa9142`

## Alcance aprobado

Facilitar el acceso de los hermanos, especialmente adultos mayores, con claves de mínimo 8 caracteres y sin composición artificial obligatoria, conservando controles de seguridad, recuperación y paridad entre sistema real y demo.

## Estado inicial

- No se ha modificado código de autenticación.
- No se han modificado `main`, QA físico ni el PR #1210.
- La rama fue creada directamente desde el HEAD vivo de `dev` antes de programar.
- El siguiente paso será inspeccionar el flujo vigente de alta, cambio, ingreso y recuperación.

## Criterios aprobados

- Hermanos: mínimo 8 caracteres; se permiten frases fáciles de recordar.
- Máster y Superusuarios de soporte: mínimo 14 caracteres, con mayúscula, minúscula, número y símbolo.
- Mostrar/ocultar clave en formularios aplicables.
- Mantener límites de intentos, bloqueo progresivo, historial y recuperación segura.
- Demo y sistema real con comportamiento equivalente.
- Sin claves ni datos personales reales en GitHub, demo, Drive o documentación.
## Implementación realizada

- Los realms `pmgm-realm.json`, `pmgm-pilot-realm.json` y `pmgm-qa-public-realm.json` usan la política base:
  `length(8) and notUsername and notEmail and passwordHistory(5)`;
  el proveedor `pmgm-privileged(14)` añade la exigencia fuerte al Máster y a los Superusuarios.
- Keycloak se construye con el proveedor versionado de `infrastructure/keycloak-provider` en todos los Compose operativos.
- Se conservan `bruteForceProtected`, bloqueo temporal acotado, auditoría de eventos y sesiones limitadas.
- El tema Keycloak `glmch` ya contiene textos `showPassword/hidePassword` y hereda el control visual de mostrar/ocultar de `keycloak.v2`.
- Se actualizó `tests/test_keycloak_realm_hardening.py` para validar los tres realms y el proveedor diferenciado.
- No se incluyeron claves reales, datos personales ni credenciales.

## Pendientes

- Ejecutar CI del PR #1217 y confirmar que el proveedor se compila y las tres configuraciones se validan.
- Ejecutar la prueba real aislada contra Keycloak 26.7.3: un Hermano acepta una clave de 8 caracteres sin composición artificial; Máster y superusuario rechazan esa clave y aceptan una de 14 caracteres con complejidad.
- El proveedor evalúa únicamente los roles asignados directamente al usuario (`platform_superadmin` y `grand_lodge_admin`) y el atributo directo `pmgm_account_kind=superuser`; no reclama ni evalúa roles provenientes de grupos o composites.
- No aplicar este cambio en QA ni en el servidor real antes del go-live del 20-dic. Después del go-live: ensayo en entorno de pruebas y actualización manual por el Actualizador, con autorización literal del Sponsor.
- La autenticación multifactor para perfiles sensibles queda como mejora separada; esta entrega conserva controles existentes y no inventa una política de MFA no configurada.

## Actualización Sponsor — 22 de diciembre de 2026

- Se integró `dev` mediante merge commit real, sin rebase ni force-push. Head publicado: `cdc8ec03fd972398fdf7c746ac5a6e858a2f7528`.
- En `infrastructure/real/docker-compose.real.yml` se conservaron simultáneamente el build propio de Keycloak 26.7.3 y la imagen Silo `centenario-real-silo:glibc-corregido` construida desde `./silo`.
- En `scripts/real/instalar.sh` el instalador construye explícitamente `keycloak migrator web minio`; el contrato del instalador fue actualizado para cubrirlo.
- Se incorporaron desde `dev` los scripts reales faltantes y la corrección Silo de #1250.
- Validación local: instalador real 7 OK, contratos Silo 18 OK, política Keycloak 41 OK, sintaxis Bash y `git diff --check` OK.
- La nueva prueba runtime contra Keycloak 26.7.3 sigue siendo obligatoria en el CI exact-head. No se fusiona sin `fusiona #1217` literal del Sponsor.
- No aplicar este cambio en `main`, QA glmdch ni producción; el servidor real debe salir primero con `dev`, según la decisión del Sponsor.
