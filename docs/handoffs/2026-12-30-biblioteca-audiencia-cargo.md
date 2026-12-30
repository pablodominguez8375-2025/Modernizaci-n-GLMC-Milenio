# Biblioteca Virtual: audiencia por cargo (30-12-2026) — PR 2 de 2

Continúa `2026-12-30-biblioteca-subcategorias.md` (#1322). Decisión del Sponsor (30-12-2026): los manuales de la plataforma se ven **por cargo** (más privado).

## Regla
- Cada categoría o subcategoría tiene `AudienceRoles` (cargos separados por coma; vacío = la ven todos los Hermanos con acceso). Una subcategoría sin audiencia propia hereda la de su categoría.
- La ven: quienes tienen alguno de los cargos (quien tiene varios ve la suma), el Bibliotecario (ve todo) y el Venerable respecto de los cargos del Taller. El grado mínimo de cada publicación se sigue aplicando aparte.
- El manual «Hermano» (sin cargo) se deja sin audiencia: lo ven todos.

## Cambios
- Migración aditiva `20261230020000_AddLibraryCategoryAudience` (columna `AudienceRoles`, nula).
- `LibraryAudience` (servidor): validación de cargos asignables, audiencia efectiva, `CanSee`, códigos ocultos.
- Aplicada en el servidor en todos los caminos de lectura: listado de categorías (no se listan las ocultas), buscador y facetas (no cuentan), `GET /api/biblioteca/{id}/contenido` (404) y portada (404).
- API de categorías: `POST`/`PUT` aceptan `audience` (lista vacía = todos); `GET` la devuelve solo al Bibliotecario.
- Pantalla: «Quién la ve» (casillas por cargo) en cada categoría de «Administrar categorías»; «Quién la ve» al crear una subcategoría; demo = sistema (perfil de la demostración → cargos en `DEMO_PROFILE_ROLES`). Ficha de ayuda `biblioteca-audiencia-cargo`. Presupuesto del bundle inicial 189_500.

## Verificación
Pruebas `LibraryAudienceTests` (8), `LibraryCategoryHttpTests` ampliada (Postgres, solo CI), vitest del árbol, audiencia y demo, tsc, lint y auditoría móvil de la demo.

## Para el corte a QA
Dos migraciones aditivas desde dev@14047b64: `AddLibrarySubcategories` (#1322) y `AddLibraryCategoryAudience`. Sin Keycloak ni cargas. Los manuales (Word/PDF) los sube el Bibliotecario: crear «Manuales de la plataforma» con una subcategoría por cargo y marcar su audiencia.
