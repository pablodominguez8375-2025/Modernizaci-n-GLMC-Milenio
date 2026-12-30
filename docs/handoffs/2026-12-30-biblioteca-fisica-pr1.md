# Biblioteca física (#1323) — parte 1 de 2 (30-12-2026)

Agente: Claude. Rama `claude/biblioteca-fisica-1`. Diseño aprobado por el Sponsor el 30-12-2026 a las 09:19 CLT.

## Decisiones del Sponsor
- Menú propio «Biblioteca física», distinto de «Biblioteca Virtual», que no cambia.
- Cada libro indica en qué biblioteca física está (ejemplo: Valparaíso).
- Grado acumulativo, igual que Biblioteca Virtual: el Maestro ve todo; el Aprendiz solo lo de Aprendiz.
- Reportes para el Bibliotecario: inventario, libros nuevos, bajas y dónde está cada libro; más préstamos vigentes y últimos préstamos (parte 2).

## Qué entrega
- **Hermano:** catálogo con búsqueda por título o autor, ubicación y grado; detalle con biblioteca, estante y número. El filtro por grado se aplica en el servidor: los libros ocultos no aparecen ni se cuentan. Sin ficha vinculada no se ve ningún libro.
- **Bibliotecario** (`IsLibrarianProfile`, sin herencia de Gran Logia Admin ni Máster): ubicaciones, alta con varios ejemplares, edición, traslado, baja lógica con motivo, carga por planilla (pegar desde Excel o CSV; todo o nada, hasta 1.000 filas) y etiquetas Code 128 con el número fijo `LIB-000001`.
- **Reportes de libros:** inventario, libros nuevos y dados de baja, por ubicación y período; imprimir y descargar CSV para Excel.
- Donante, proveedor y respaldo solo se entregan en los reportes del Bibliotecario. Todas las escrituras quedan auditadas (`biblioteca_fisica.*`).

## Técnica
- `Modules/PhysicalLibrary/*`, API `/api/biblioteca-fisica` (vista dinámica `library`), capacidad `CanManagePhysicalLibrary`.
- Migración aditiva `20261230130000_AddPhysicalLibrary`: tablas `physical_library_places`, `physical_books`, `physical_book_copies` y secuencia `physical_book_number_seq`. No toca datos existentes.
- El número lo asigna la secuencia: no se reutiliza y puede tener saltos si una operación se cancela.
- Frontend bajo demanda: `PhysicalLibraryPage`, `PhysicalLibraryManage`, `PhysicalLibraryReports`, `api/physicalLibrary`, `api/physicalLibraryDemo`, `code128`. La demo lee como Maestro.
- Ayuda: `biblioteca-fisica-buscar`, `biblioteca-fisica-administrar`, `biblioteca-fisica-reportes`.

## Para el corte a QA
Una migración nueva (aditiva). Sin Keycloak ni cargas. Después de instalar, el Bibliotecario crea primero las ubicaciones.

## Parte 2 (pendiente)
Préstamo, devolución, renovación, «Pedir este libro», «Mis libros» bajo Mi ficha, «Mesa de préstamos», avisos y los reportes de préstamos. Al implementarla: impedir la baja de un ejemplar prestado y avisar en retiros. Por decidir: plazos, cantidad de libros, conservación del historial (Ley 21.719) y envío de correo (hoy el canal `email` solo queda en cola).
