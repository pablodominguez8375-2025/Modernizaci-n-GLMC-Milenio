# Parámetros del sistema: corregir un valor con la misma fecha de vigencia (Issue #1301, 28-12-2026)

Problema (servidor real): un parámetro cargado hoy no se podía corregir hoy; `CreateVersionAsync` respondía 409 «Ya existe una versión del parámetro con esa fecha de vigencia».

Cambio (`SystemConfigurationEndpoints.cs`):
- Una versión nueva con la misma fecha reemplaza a la vigente o programada de ese día: la anterior queda con estado `superseded` (se conserva en el historial, con su valor y fundamento).
- Solo se permite si esa es la última versión del parámetro. Si ya hay una versión posterior, responde 409 con mensaje claro (registrar la corrección con una vigencia posterior).
- Auditoría: nuevo evento `system.setting.version_superseded` con valor anterior, valor nuevo, fundamento y id de la versión que la reemplaza; `version_created` se mantiene.
- Las políticas con reglas propias (publicación de postulantes y contacto de privacidad) conservan sus reglas: no cambian.
- Los lectores de parámetros ya filtran `Status == "active"`, por lo que `superseded` no cuenta como vigente. Sin migraciones (el estado es texto libre).
- Pantalla: el historial rotula `superseded` como «Reemplazado por corrección».
- Prueba: `SystemSettingSameDateCorrectionHttpTests` (agregada al shard b). No se pudo ejecutar localmente (sin PostgreSQL); depende del CI.

Solución temporal en el servidor real mientras no esté en QA/real: cargar la corrección con vigencia 2026-12-27.
