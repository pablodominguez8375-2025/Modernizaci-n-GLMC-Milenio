# Espacio a reservar obligatorio en la solicitud de templo o sala (28-12-2026)

Pedido del Sponsor: en «Solicitar templo o sala» el espacio debe llamarse «Espacio a reservar», ser obligatorio y mostrar solo lo libre en el horario indicado.

- Frontend (`SpaceRequestPanels.tsx`): el campo está siempre visible; deshabilitado hasta indicar inicio y término; lista solo espacios del tipo elegido con `isAvailable`; mensajes de ayuda y de «sin espacios libres»; no se envía sin espacio.
- Backend (`SpaceRequestEndpoints.cs`): `PreferredSpaceId` es obligatorio (400) y si el espacio tiene una reserva vigente que se cruza con el horario responde 409. Se mantiene la validación de tipo, estado y ciudad del Taller.
- Demo (`api/spaceRequests.ts`): mismo comportamiento en el mock (paridad demo = sistema).
- Pruebas: `SpaceRequestPolicyTests` (sin espacio → rechazo) y `spaceRequestsRequired.test.ts`.
- Sin migraciones. Las solicitudes antiguas sin espacio siguen pudiendo aprobarse: Gran Secretaría elige el espacio al aprobar.
