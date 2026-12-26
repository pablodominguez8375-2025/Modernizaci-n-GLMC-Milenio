# Handoff · Retiro del trámite antiguo de dispensa (26-12-2026)

Agente: claude. Confirmado por el Sponsor («retiro el trámite antiguo de dispensa … Si ambas»).

## Qué se retiró
- `POST /api/ceremonias/solicitudes/{id}/avance/dispensa` (presentar con Tenida, acta, nómina, votos y reducciones) y `POST …/dispensa/ratificar` (ratificación del Venerable). El frontend ya no los usaba desde #1290.
- El tipo `DispensationSubmission`.

## Qué se conserva
- La dispensa en texto plano (#1290): el Taller la declara y Régimen Interior la resuelve.
- Lectura (`GET …/dispensa`) y resolución (`POST …/dispensa/resolver`) de los casos del trámite antiguo que ya existieran; Régimen Interior ahora puede resolverlos también desde «pendiente de ratificación», porque ya no hay cómo ratificar. Al aprobar un caso antiguo se sigue recalculando su evidencia.
- Tablas y columnas (sin migración), políticas de reducción y servicio de evidencia (los usa la resolución de casos antiguos).

## Pruebas
`AdvancementDispensationHttpTests`: el caso antiguo ahora comprueba que presentar y ratificar ya no existen y que Régimen Interior resuelve una sola vez (CI).
