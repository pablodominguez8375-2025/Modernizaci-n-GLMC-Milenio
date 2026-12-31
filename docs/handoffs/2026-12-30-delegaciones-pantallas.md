# Delegaciones — etapa 2: pantallas de administración (2026-12-30)

Continúa `2026-12-30-delegado-regional-servidor.md` (servidor ya fusionado, #1339).

## Qué hace
- Panel «Delegaciones y Delegados Regionales» al final de «Cargos de la Orden» (`DelegationsPanel.tsx`): lista de Delegaciones con sus ciudades, crear, editar, dar de baja, y asignar Delegaciones a cada Delegado Regional con cargo vigente. Quien solo consulta cargos de la Orden lo ve en lectura.
- Ciudades: se eligen entre las de los Talleres registrados (con la Delegación a la que ya pertenecen, bloqueadas) y se pueden agregar otras por nombre. Una ciudad solo en una Delegación.
- Cliente `api/delegations.ts` (`DelegationsClient` + `DelegationsDemo`): la demo parte con las seis Delegaciones actuales sin ciudades y aplica las mismas reglas y mensajes del servidor.
- Ficha de ayuda `delegaciones-delegados-regionales`.

## Pendiente (etapa 3)
Vista «Talleres a mi cargo» para el propio Delegado Regional (`GET /api/delegado-regional/talleres`): requiere un perfil demo «Delegado Regional» con su menú (`demoProfiles.ts`, `demoProfileCapabilities.json` y `DemoProfileParityTests`), la entrada de menú y la decisión del Sponsor sobre si ve más datos que la ficha del Taller.
