# Continuidad — Cargos de la Orden como registro institucional

Fecha: 2026-12-15 (CLT)
Rama: `feature/cargos-orden-registro`
Base: `dev` vigente en `b8fa974f`
Estado: implementación preparada para revisión; no fusionada.

## Requerimiento del Sponsor

Los cargos de la Orden se registran igual que los cargos de Taller, sobre `core.office_assignments` y la organización `grand_lodge`. El cargo vigente confiere sus menús y rol institucional. Solo Máster, Régimen Interior y Gran Secretaría pueden registrar, editar o cerrar. Superusuarios, soporte y demás roles reciben 403. No se permite asignarse a sí mismo.

## Implementado

- `CanEditOrderOffices` y `SessionCapabilitiesDto.CanEditOrderOffices`.
- Columnas opcionales `Reason`, `SupportType`, `SupportReference`, `SupportDate` y `SupportAuthority`, con límites de longitud.
- `POST`/`GET`/`PUT` `/api/orden/cargos` y cierre `/api/orden/cargos/{id}/cerrar`.
- Canonicalización mediante `OfficeCodeCatalog`; se aceptan alias históricos y se persiste el código español.
- Validación de respaldo obligatorio, duplicados vigentes por `AcceptedCodes`, organización Gran Logia activa y prohibición de autoasignación.
- Auditoría: `orden.cargo.registrado`, `orden.cargo.editado`, `orden.cargo.cerrado`.
- Gran Tesorero confiere `GranTesoreria`; Gran Hospitalario confiere `GranHospitalaria`; un cargo de Orden registrado en Taller no confiere rol de Orden.
- Vista «Cargos de la Orden» restringida a la capacidad indicada, métodos de demo equivalentes y guía de ayuda con novedad `2026-12-15`.
- Pruebas de política y registro en `.github/backend-integration-shards.json`.

## Verificación pendiente antes del PR final

1. Ejecutar build y pruebas en CI/entorno con .NET y Node instalados.
2. Revisar el diff completo de frontend y probar selector, respaldo, edición y cierre.
3. Confirmar paridad QA/demo y presupuesto de carga inicial.
4. Abrir PR hacia `dev`; no tocar `main`.
5. No fusionar sin la orden literal del Sponsor: `fusiona #N`.

## Decisiones y límites

- Los perfiles técnicos de #1207 permanecen separados; este flujo es el único camino para cargos del catálogo.
- No hay datos reales en código, demo ni documentación.
- La migración es aditiva y no modifica filas existentes.
