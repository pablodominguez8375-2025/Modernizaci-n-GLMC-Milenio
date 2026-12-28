# Handoff 2026-12-28 — Templos y salas por ciudad

Agente: Claude (`agente:claude`). Rama: `claude/templos-por-ciudad`.

## Decisión del Sponsor (28-dic-2026)
Gran Secretaría crea los templos y salas (~7 templos y 6 salas en Santiago, más los templos de regiones). Cada Taller solo ve los de su región/ciudad.

## Cambio
- `institutional_spaces.City` (nullable, migración `20261228170000_AddInstitutionalSpaceCity`). Vacío = visible para todos.
- `SpaceCityPolicy.IsVisibleTo(spaceCity, lodgeCity)`: compara ciudad del espacio con `Organization.City` del Taller, sin tildes ni mayúsculas.
- Se aplica en: disponibilidad del Taller (`/api/secretaria/espacios/disponibilidad`), solicitud de templo o sala y reserva automática de la Tenida.
- Gran Secretaría: campo «Ciudad» al crear el espacio y ciudad visible en el listado.
- Demo: espacios de Santiago y «Templo Valparaíso» (solo lo ve Gran Secretaría).

## Pendiente
Los espacios ya creados quedan sin ciudad (visibles para todos) hasta que Gran Secretaría les asigne ciudad. Cargar el catálogo real de templos y salas en QA lo hace Gran Secretaría desde «Templos y salas».
