# Handoff — Mi cuenta de plataforma (Issue #1306)

Fecha: 2026-12-28 · Agente: Claude (chat «Desarrollo»)

## Qué cambia
- Nueva vista **«Mi cuenta de plataforma»** (grupo Sistema), solo Máster y Superusuarios de soporte. No es una ficha de Hermano.
  - Tipo de cuenta y usuario de ingreso (solo lectura).
  - Nombre y celular editables (tabla nueva `core.platform_account_profiles`, auditado, celular enmascarado en auditoría). El nombre se muestra en la barra superior.
  - Correo: el Máster cambia su correo sin tocar su usuario `admin` ni su id/sub de Keycloak (rol `platform_superadmin` intacto). Efecto inmediato, sin enlace de confirmación, sin clave, auditado (anterior y nuevo enmascarados). Cierra sus sesiones.
- Correo duplicado (otra cuenta en Keycloak): 409 «Ese correo ya está en uso…».
- `POST /api/session/my-email` ahora acepta Máster (antes solo Superusuario); `CanChangeOwnEmail` = operador de plataforma.
- `GET/PUT /api/session/platform-account`.
- El formulario de correo salió de «Privacidad y mis datos».
- Demo: misma página para los perfiles systemAdmin y supportUser (sin guardar). Ficha del Centro de ayuda `cambiar-mi-correo-soporte` actualizada (novedad 2026-12-28).

## Migración
`20261228210000_AddPlatformAccountProfiles` (tabla nueva, sin cambios en datos existentes). Sin cambios de Keycloak/realm/tema.

## Pruebas
- Unitarias del proveedor Keycloak (`MasterEmailChangeProviderTests`): mantiene usuario e id, igual → sin cambio, duplicado → conflicto, no-Máster → rechazo.
- Integración (`UserAccountWorkflowTests`): Máster cambia correo, auditoría enmascarada, 400/409/403, GET/PUT del perfil (solo en CI con PostgreSQL).
- Frontend: `PlatformAccountPage.test.tsx`.

## Para «Montaje real» / Actualizador
Aplicar la migración al instalar; el Máster `admin` (correo marcador `admin@pmgm.invalid`) pone su correo real desde la página; las alertas de respaldo (#1304) lo leen de Keycloak.
