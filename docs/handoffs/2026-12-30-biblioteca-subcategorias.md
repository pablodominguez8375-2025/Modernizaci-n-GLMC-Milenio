# Biblioteca Virtual: subcategorías de un nivel (30-12-2026) — PR 1 de 2

Pedido del Sponsor (29-12-2026): ubicar los manuales de la plataforma en la Biblioteca Virtual dentro de una categoría con subcategorías (una por cargo). Decisiones: subcategorías reales, solo un nivel; los manuales los sube el Bibliotecario (sin precarga). **PR 2 (pendiente):** audiencia por cargo (los manuales por cargo los ve solo quien tiene ese cargo; todos ven el manual «Hermano»; el Bibliotecario ve todo; el Venerable lee los manuales de los cargos de su Taller; el grado sigue aplicando).

## Cambios de este PR
- Migración aditiva `20261230010000_AddLibrarySubcategories`: columna `ParentCode` (nula) e índice en `core.library_categories`.
- `LibraryCategoryEndpoints`: `POST` acepta `parent` (el padre debe existir, estar activo y ser de primer nivel); el nombre es único dentro de su categoría; `GET` devuelve `parent`; no se desactiva una categoría con subcategorías activas; no se activa una subcategoría cuyo padre está inactivo; tope 100 categorías.
- `LibraryCatalogEndpoints`: filtrar por una categoría incluye las publicaciones de sus subcategorías (publicar en una subcategoría usa su propio código, sin cambios en documentos existentes).
- Frontend: `libraryCategoryTree.ts` (árbol puro, con pruebas), fila de subcategorías en la Biblioteca (conteo incluye hijas), «Nueva subcategoría» y orden entre hermanas en «Administrar categorías», selector «Categoría › Subcategoría» al subir; demo = sistema (reglas en `DocumentApiClient` mock); ficha de ayuda `biblioteca-subcategorias`.

## Verificación
tsc, vitest, lint, backend compila; la prueba de integración `LibraryCategoryHttpTests` (Postgres, solo en CI) cubre subcategorías, duplicados, profundidad y activación; auditoría móvil de la demo.

## Para el corte a QA
Una migración nueva (aditiva). Sin cambios de Keycloak ni cargas de datos.
