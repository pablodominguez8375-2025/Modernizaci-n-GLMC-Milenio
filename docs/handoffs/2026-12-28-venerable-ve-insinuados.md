# Handoff 2026-12-28 — El Venerable y los cargos del Taller ven los insinuados de su Taller

Agente: Claude (`agente:claude`). Rama: `claude/circuito-venerable`.

## Problema
En QA el Venerable Maestro veía «Su cuenta no tiene permiso para acceder a este expediente» en «Circuito de Iniciación» e «Insinuaciones e Iniciación». La cola del Taller, la ficha y la foto solo admitían Administrador/Secretaría del Taller.

## Regla del Sponsor (28-dic-2026)
El Venerable es la mayor autoridad del Taller y puede ver los menús de los demás perfiles del Taller (lectura, solo su Taller).

## Cambio
- `IInstitutionalAccessService.CanReadLodgeCandidates(user, orgId)`: administra la organización, o cargo del Taller (Venerable, Orador, Vigilantes, Inmediato Ex Venerable) con claim de esa organización.
- Lectura admitida en: cola `GET /api/insinuados/taller/solicitudes` y ficha. La foto privada (política ManagementOnly) sigue solo para Administración/Secretaría.
- Escritura sin cambios (sigue solo Administración/Secretaría del Taller). Roles de la Orden sin claim del Taller no ganan lectura.
- Pruebas: `LodgeManagementAuthorizationTests`.

## Pendiente
Corte de QA nuevo (lo ejecuta el chat Actualizador). Sin migraciones.
