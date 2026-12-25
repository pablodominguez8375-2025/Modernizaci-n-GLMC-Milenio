# Dispensa (Art. 3.4): acuerdo a mano alzada, ratificación del Venerable y resolución de Régimen Interior (25-dic-2026)

Regla del Sponsor (25-dic-2026): la dispensa la comunica la Secretaria, la ratifica el Venerable Maestro y es un acuerdo a mano alzada de la Cámara del Medio (no hay balotaje). Régimen Interior sigue resolviéndola después (decisión del Sponsor vía AskUserQuestion).

- `POST /solicitudes/{id}/avance/dispensa` (Secretaría): ya no recibe `ballotId`; recibe `presentMasters`, `votesInFavor`, `votesAgainst`. Exige unanimidad de los Maestros asistentes (Art. 3.4): `presentMasters` = tamaño de la nómina, todos a favor, ninguno en contra; si no, 409 `dispensation_not_unanimous`. Queda en estado `awaiting_venerable`.
- `POST .../avance/dispensa/ratificar` (nuevo; Venerable del Taller): pasa a `council_approved`. No puede ratificar quien la comunicó. Audita `ceremony.advancement.dispensation.ratified`.
- `POST .../avance/dispensa/resolver` (Régimen Interior): sin cambios; solo resuelve en `council_approved`.
- Una dispensa pendiente de ratificación NO habilita enviar la solicitud (solo `council_approved`/`approved`).
- Evidencia: `BallotId` vacío = acuerdo a mano alzada (conteos del propio expediente); los expedientes anteriores con votación cerrada siguen validándose como antes.
- Migración `20261225190000_AddDispensationVenerableRatification` (2 columnas nulas). No hay pantalla de dispensa aún (backend solamente).
- Pendiente de decisión del Sponsor: que la dispensa pueda ser también por «trabajos» (el Art. 3.4 solo cubre las letras d y e del 3.2: tenidas, cámaras y antigüedad) y dejar escrito qué se dispensa.
