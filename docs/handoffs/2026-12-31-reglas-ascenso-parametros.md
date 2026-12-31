# Reglas de ascenso en «Parámetros del sistema» (31-12-2026)

Registro: Issue #1155. Pedido del Sponsor antes del corte v1.0.0.

## Decisión del Sponsor
Las reglas de ascenso son solo parámetros. El Máster las ve y las carga desde «Parámetros del sistema», sin pasos en el servidor ni cargas directas a la base de datos.

## Qué se hizo
- **Pantalla:** pestaña «Reglas de ascenso» en Sistema › Parámetros del sistema (grupo «Ceremonias · Reglas de ascenso»). Tarjetas de Aumento de Salario (Art. 3.2 b, c, d), Exaltación (Art. 3.2 b, c, e) y Dispensa (Art. 3.4), con valores simples, vigencia, fuente, estado («Vigente», «Sin cargar», «Programada», «Revisar») e historial de versiones. Sin códigos técnicos a la vista.
- **API:** `GET /api/ceremonias/reglas/avance/parametros` (las cinco reglas con su historial) y rutas de guardado bajo `/parametros/minimos`, `/parametros/antiguedad` y `/parametros/dispensa`. Los dos primeros reutilizan los manejadores existentes de `/reglas/avance` y `/reglas/avance/antiguedad` (mismas validaciones, formato, vigencia hacia adelante, versionado y auditoría). `DynamicViewAccess` autoriza `/reglas/avance/parametros*` con la vista «Sistema».
- **Permiso:** `AdvancementRuleAccess.CanManage` = Máster (`IsPlatformSuperAdmin`) o administración de Gran Logia con ámbito de toda la Orden. Nadie más (el Superusuario técnico, los cargos de Taller y otros reciben 403). También aplica a las rutas antiguas `/reglas/avance` y `/reglas/avance/antiguedad`. Capacidad de sesión nueva `canManageAdvancementRules`.
- **Validación nueva:** topes de cordura: cada mínimo entre 0 y 1000; antigüedad entre 1 y 600 meses.
- **Dispensa:** conserva su validación (decisión unánime, Cámara de Maestros, máximo 50 %); solo se registra una nueva vigencia y su fuente. El valor no es editable.
- **Ayuda:** ficha `reglas-de-ascenso` (novedad 2026-12-31), en el lenguaje de la Orden.
- **Demo / paridad:** `demoProfileCapabilities.json` (`canManageAdvancementRules`, falso en los 25 perfiles institucionales), `demoProfiles.ts` (verdadero en «Administrador del Sistema», falso en el superusuario) y `DemoProfileParityTests`. La demo trae los valores de referencia del 25-12 (30/10/2 y 10/10/2; 24 meses; dispensa 50 %), estado en memoria.
- **Sin migraciones.** Los valores siguen en `core.institutional_rule_settings`; los cargados directo en QA el 25-12 se muestran y versionan igual.

## Pruebas
- Backend `AdvancementRuleSettingsHttpTests` (shard b): Máster y Gran Logia cargan y editan; cargo de Taller, superusuario y sin rol reciben 403; valores fuera de rango rechazados; dispensa mantiene 50 %; las políticas que evalúan las solicitudes de Aumento y Exaltación resuelven los valores cargados; auditoría. Pruebas existentes de reglas, ceremonias, sesión y paridad en verde.
- Frontend `advancementRules.test.tsx` (valores de la demo, rangos, versionado, «Sin cargar», lenguaje «usted»). 942 pruebas en verde.
- Revisión visual en 360×800, 390×844, 768×1024 y 1280: sin desborde horizontal.

## Para el corte v1.0.0
Valores de referencia que el Máster debe verificar/cargar al abrir el sistema real, según el Sponsor (25-12): Aumento 30/10/2 y 24 meses; Exaltación 10/10/2 y 24 meses; dispensa unánime, Cámara de Maestros, 50 %. Fuente sugerida: Constitución y Reglamento General 2018, Art. 3.2 y 3.4. No se pueden probar con el perfil Máster en la demo (no es un perfil de demo): probar en QA.
