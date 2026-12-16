# Handoff — Cargos de la Orden completo (continúa #1208)

Fecha: 2026-12-16 · Autor: Claude (Sponsor: «Puedes tomarlo tú», 15-dic) · Rama: `claude/cargos-orden-completo` (parte del último commit de #1208, `65162169`).

## Qué hace
- **Quién registra:** solo Máster, Régimen Interior y Gran Secretaría (`CanEditOrderOffices`). Se quitó al Gran Maestro (el backend lo permitía; la demo ya no lo muestra).
- **Backend `/api/orden/cargos`:** listado, `GET /hermanos?q=` (buscador por nombre, sin RUT ni contacto), registrar, editar, cerrar. Reglas: respaldo obligatorio, un solo titular por cargo en un período (409, también por alias inglés), `delegado_regional` admite varios (no el mismo Hermano dos veces), no se puede asignar a uno mismo, cierre validado (no cerrado antes, término ≥ inicio). Auditoría `orden.cargo.registrado/editado/cerrado`.
- **Catálogo:** se agregan `bibliotecario` («Bibliotecario/a») y `comunicaciones` («Comunicaciones») como cargos de la Orden (migración `20261216010000`), con roles `Librarian` y `Communications`. Docencia y Gran Archivero ya eran cargos de la Orden. **Los nombres exactos son provisorios** (no se encontró el título constitucional); se corrigen en `BootstrapCodes.cs` + la migración.
- **Taller:** Tesorería y Hospitalaria (no sus adjuntos) ahora **confieren su rol** al registrarse como cargo. Un Hermano suma los roles de todos sus cargos (Taller + Orden); cada rol de Taller sigue valiendo solo en su Taller.
- **Historia del Hermano:** el GET de historia incluye `orderOffices` (sin respaldo).
- **Pantalla + demo:** `OrderOfficePage.tsx` con buscador, editar y cerrar; la demo (`orderOfficeDemo.ts`, carga bajo demanda) persiste en memoria y aplica las mismas reglas y mensajes. Ficha del Centro de ayuda actualizada.

## Pendiente / ojo
- Mostrar `orderOffices` en el panel de historia del Hermano (front) — el dato ya viene en la API.
- Confirmar nombres de Bibliotecario/Comunicaciones con el Sponsor.
- Quitar duplicado de asignación por perfil técnico para estos cargos solo cuando haya titulares reales en QA.
- No tocar `glmdch`: la actualización de QA la hace el chat «Actualizador automático».
