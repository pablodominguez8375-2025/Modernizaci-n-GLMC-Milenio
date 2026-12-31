# Delegado Regional · Etapa 3 — «Talleres a mi cargo» (30-dic-2026)

Decisión del Sponsor: el Delegado Regional tiene su Taller propio y es el jefe de los Talleres a su cargo; vela por su buena gestión (fichas de hermanos, cargos, resúmenes de asistencia, docencia).

## Qué se hizo (solo lectura)
- Servidor: `Modules/RegionalDelegates/RegionalDelegateWorkshopEndpoints.cs`. Grupo `/api/delegado-regional/talleres/{organizationId}` con `resumen`, `hermanos`, `cargos`, `asistencia`, `docencia`.
  Autoriza por rol `regional_delegate`, cargo vigente de Delegado Regional y ciudad del Taller dentro de sus Delegaciones; si no, 403. Cada consulta queda auditada.
  Hermanos sin RUT ni contacto; asistencia solo en cantidades.
- Sesión: capacidad `canViewDelegatedWorkshops` (rol `regional_delegate`). Perfil «Ver como» `delegado-regional`.
- Demo = sistema: perfil `regionalDelegate` (`demoProfiles.ts`, `demoProfileCapabilities.json`, matriz, selector).
- Pantalla `DelegatedWorkshopsPage.tsx` (menú «Delegación» → «Talleres a mi cargo»): selector de Taller, pestañas Resumen/Hermanos/Cargos/Asistencia/Docencia y «Para su atención» (`attentionPoints`).
- Ayuda: ficha `talleres-a-mi-cargo` (clave `regionalDelegate`).
- Pruebas: `RegionalDelegateWorkshopsHttpTests` (integración, shard b), `delegatedWorkshops.test.tsx`, paridad demo/servidor.

## NO incluido a propósito
Actas, votaciones, tesorería y cualquier escritura en Talleres ajenos. Su propio Taller se rige por los permisos normales de su cargo allí.

## Sin migraciones.
