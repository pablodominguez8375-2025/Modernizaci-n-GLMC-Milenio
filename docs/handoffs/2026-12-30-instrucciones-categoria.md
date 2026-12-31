# Categoría en el registro de instrucciones

**Pedido del Sponsor (30-12-2026, 20:57 y 21:03 CLT):** en el registro de instrucciones del Segundo Vigilante, Primer Vigilante e Inmediato Ex Venerable, poner tema y categoría, y permitir crear categorías nuevas. Categorías base definidas por el Sponsor:

1. Simbolismo y Esoterismo
2. Ritualística y Liturgia
3. Filosofía y Moral
4. Historia Masónica
5. Legislación y Administración (Jurisprudencia)

## Qué hace
- «Categoría» obligatoria en «Docencia del Taller» y en Gestión Logial › Docencia. Al elegir una base se muestra su descripción.
- «+ Crear nueva categoría…»: queda en la lista del Taller y la comparten los tres cargos. No se duplica por tildes, mayúsculas o espacios.
- La categoría se ve en el historial del Taller, en «Docencia» (Grandes Oficiales) y en «Mi ficha».

## Cómo está hecho
- Columna nula `core.lodge_instruction_sessions."Category"`, migración aditiva `20261230220000_AddInstructionCategory`. Las instrucciones anteriores quedan sin categoría.
- No hay tabla de categorías: la lista son las base más las usadas por el Taller (`LodgeInstructionCategories`). El servidor la entrega en `categories` del GET de instrucciones.
- Demo con la misma regla: `frontend/src/api/instructionCategories.ts`.
- API y WEB se actualizan juntas: el servidor nuevo exige `category`.

## Corregir una categoría (decisión del Sponsor, 30-12-2026 22:11 CLT)
- Botón «Corregir una categoría» en «Docencia del Taller», visible si el Taller creó alguna. La usa cualquiera de los tres cargos.
- `PUT /api/gestion-logial/talleres/{id}/instrucciones/categorias` {name, newName}: cambia el nombre en todas las instrucciones del Taller, con auditoría `lodge.instruction.category_renamed`. Si el nombre nuevo ya existe, ambas quedan unidas. Las cinco base no se modifican. Sin migración.
