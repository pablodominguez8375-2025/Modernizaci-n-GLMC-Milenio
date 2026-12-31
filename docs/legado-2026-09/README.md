# Legado de `main` (septiembre de 2026)

Este directorio guarda los 19 archivos que se agregaron **directamente en `main`** el 17-09-2026,
antes de la regla de trabajar siempre por `dev` y PR. `main` y `dev` se habían separado el 04-09-2026
(commit común `b77de59e`, «PMGM: consolidar README maestro v0.1»).

En la reconciliación del corte `v1.0.0` (31-12-2026, Issue #1155) se trajo a `dev` la historia
completa de `main` (sus 21 commits quedan en el historial) y estos archivos se movieron aquí, con sus
rutas originales, para que no se mezclen con la documentación vigente:

- `AGENTS.md` y `README.md` de `main` **no** se copiaron: rige la versión de `dev`.
- `backend/Centenario.Authorization*` es un prototipo de RBAC de Taller de septiembre. Es **solo
  referencia**: no forma parte de la aplicación ni se compila (el CI compila proyectos explícitos de
  `backend/src` y `backend/tests`). El RBAC vigente está en `backend/src/PMGM.Api`.
- La línea base y las reglas de continuidad vigentes son las de `docs/`, `AGENTS.md` y la Línea Base
  Maestra en Drive; estos documentos se conservan como historia y pueden estar superados.

Después de este merge, `main` queda contenida en `dev` y la promoción `dev → main` del corte es un
avance directo, sin reescribir historia.
