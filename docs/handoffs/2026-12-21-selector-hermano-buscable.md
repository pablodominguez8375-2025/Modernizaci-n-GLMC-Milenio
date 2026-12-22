# Handoff 2026-12-21 — Crear usuario: selector de Hermano con búsqueda y filtro por Taller

Agente: Claude. Pedido del Sponsor (21-dic, captura de «Crear cuenta de acceso»): con ~500 Hermanos, el desplegable simple es inmanejable.

## Cambio
- `UserAccountsPanel.tsx`: antes del selector «Hermano activo / Taller» se agregan «Filtrar por Taller» (lista de Talleres de los candidatos) y «Buscar Hermano por nombre», más un contador («N de M Hermanos»). Si el filtro oculta al Hermano ya elegido, se conserva en la lista para no perder la selección. Al cambiar de tipo de cuenta o crear la cuenta, el filtro se limpia.
- `accountCandidateFilter.ts` (nuevo, puro y probado): sin tildes ni mayúsculas; cada palabra escrita debe estar en el nombre, en cualquier orden; orden alfabético es-CL. Busca SOLO por nombre y Taller (no por RUT ni correo, para no exponer datos).
- Filtrado en el navegador sobre la lista que ya entrega el servidor (`candidatesForCreation`): no cambia el contrato de la API ni los permisos. Para ~500 Hermanos es instantáneo. Si algún día la lista fuera de miles, se pasaría a búsqueda en servidor.
- Centro de ayuda: ficha `crear-usuario-buscar-hermano` (Sistema, `systemAdmin`). Sin `novelty` (mejora de una función existente).
- Mismo componente en demo y sistema real: paridad intacta (sin cambios de menús ni permisos).

## Pruebas
`accountCandidateFilter.test.ts` (5 casos: tildes/mayúsculas, palabras en cualquier orden, Taller, combinado, no busca por correo). tsc OK; vitest 169 archivos / 797 pruebas; lint sin advertencias nuevas.

## Pendiente
Revisión visual del Sponsor en Pages; en QA llega con la próxima actualización manual («Autorizo»).
