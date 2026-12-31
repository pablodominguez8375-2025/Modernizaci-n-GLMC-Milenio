# Museo: las personas destacadas se ubican por su intervención (31-dic-2026)
Pedido del Sponsor: la persona no cae en la Línea de tiempo por su nacimiento sino por la fecha de su intervención (p. ej. Serenísimo 1980–1982; presidió el primer consejo en 1975). Nacimiento y fallecimiento quedan solo como texto.
- Nuevas columnas (migración `20261231100000_AddMuseumPersonIntervention`, solo agrega 2 columnas nulas): `EventYearEnd`, `EventNote` (≤200). `EventYear` ahora también lo usa la persona (año de inicio).
- Línea de tiempo: persona sin año de intervención → «Sin año», al final; etiqueta «1980 – 1982». `timelineYear` ya no usa nacimiento/fallecimiento.
- Formulario de persona: inicio, término (opcional) e «Intervención».
- Limitación: una intervención por persona. Si una persona tuvo varias (p. ej. 1975 y 1980–1982), falta modelarlas; pendiente de decisión del Sponsor.
- Corte QA: lleva migración `20261231100000` (además de la `20261230220000` pendiente).
